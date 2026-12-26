namespace MushTown.Shared;

// What a status does to a mob. One entry per kind: the next kinds (stun, slow) add
// their own name here and read their own number from the list.
public enum MobStatusKind
{
    ElementalWeakness, // value = the extra magic damage taken, in percent
    Dot, // damage over time: kept in the DoT list (Dot, AddDot), never in the kind list; here so Has(Dot) answers like the others
    Stun, // value = the skill that stunned the mob (its head icon): the mob stands still and does not touch (Mob.Step, Mob.TryTouch)
    Bind, // Erda Nova's bind: its own status, not a stun. value = the skill (its head icon); the mob cannot move or touch, the client locks
    // its hit1 frame 0 and draws the skill's mob art at its feet. Burning Magic does NOT count it (see BurningKinds).
    Slow, // value = the percent the mob's move speed is cut by, taken at the cast: the mob walks at (100 - value)% of its speed (Mob.Walk)
    Freeze, // no skill puts these three on a mob yet: the names are here so Burning Magic already counts them (WZ: freeze, darkness, paralysis)
    Darkness,
    Paralysis,
    Reflect, // Gollux P2 145/26 Damage Reflect (PCOUNTER)
    HardSkin, // Gollux P3 142/8 Non-Critical Attack x (HARDSKIN)
}

// One damage-over-time effect (DoT) on a mob: the numbers are taken from the caster at the cast (the Build snapshot, the
// damage % of one tick, the element), so the ticks do not change when the caster later changes gear or buffs.
// The statuses own the clock (MsLeft, NextMs); the server reads the ticks and does the damage.
// A DoT belongs to its source (Attacker): the kill is credited to that source, and when the source disconnects or leaves the map
// the server removes its DoTs (MobWorld.CancelDoTs).
public sealed class Dot
{
    public int Skill;
    public int Attacker;
    public Build Build;
    public int Pct; // the damage % of one tick (WZ dot)
    public int NormalPct; // the damage % this DoT adds against a mob that is not a boss (WZ nbdR of Creeping Toxin; 0 for the others)
    public int Segments = 1; // how many separate hits one tick makes (Ignite's wall: WZ attackCount 3; the other DoTs hit once)
    public int Source; // which of one attacker's DoTs of the skill this is: 0 for the skills whose casts share one DoT on a mob (Poison Mist, Creeping Toxin), the zone's uid for a wall of Ignite (each wall has its own clock)
    public IReadOnlyList<int> SkillList = Array.Empty<int>(); // WZ skillList of the skill (HitPipeline.Attack.SkillList): the toggle skills that give its ticks final damage
    public bool Direct; // the tick is a direct hit, not a DoT tick (Ignite's wall, the user's rule 2026-12-04): it can crit and takes the boost node's numbers of a hit
    public AttackElement Element;
    public Random Rng = null!;
    public int IntervalMs;
    public int MsLeft; // the time left (WZ dotTime at the cast)
    public int NextMs; // ms to the next tick
    public int Map; // where the caster stood at the cast: the ticks read Elemental Drain around this place (a smaller choice than reading the caster's place every tick)
    public float CasterX;
    public float CasterY;

    public Dot Clone() => (Dot)MemberwiseClone(); // one cast's numbers for each mob it hits (the clock is the mob's own)
}

// The statuses on one mob: a kind, its number and the time left. Adding a kind that is already on the
// mob replaces its number and restarts its time (it refreshes, it does not stack). The mob steps it
// on every AI tick; a dead mob is gone with its list.
// The DoTs are kept apart by ATTACKER, SKILL AND Dot.Source: the same attacker's same skill from the same source again only refreshes its time (and takes the new
// cast's numbers); another attacker, another skill, or another Source (one wall of Ignite: the user's rule 2026-12-04, each wall on its own clock) is another independent effect. DotCount is the number of
// DoT skills of one attacker, for Elemental Drain (WZ: "your" damage-over-time effects: one layer per skill of the caster, the DoTs of others do not count). A tick that came due while stepping
// waits in TakeDue until the server does its damage.
// The Empirical Knowledge marks are kept apart by SOURCE only: each attacker has its own stacks and its own clock on this mob,
// and only that attacker's client shows them (the server tells only the owner). A hit adds a stack (up to the skill's max) and
// restarts the time; a hit with no proc only refreshes the time of the stacks already there; the time running out drops them all.
public sealed class MobStatuses
{
    private readonly Dictionary<MobStatusKind, (double value, int msLeft)> _list = new();

    private readonly Dictionary<(int Attacker, int Skill, int Source), Dot> _dots = new(); // (attacker, skill, Dot.Source) -> its DoT

    private readonly List<Dot> _due = new();

    private readonly Dictionary<int, (int stacks, int msLeft)> _marks = new(); // source -> its Empirical Knowledge stacks + time left

    private readonly List<(int attacker, int stacks)> _markChanges = new(); // stack changes to report to the owner

    private readonly List<(int skill, bool on)> _dotChanges = new(); // DoT skills that came on the mob or left it entirely, to report to everyone

    // A stun or a bind takes the skill id as its value and shows that skill's head icon (IconOn, like a DoT skill); the others keep their number.
    private static bool IsHeadIcon(MobStatusKind kind) => kind == MobStatusKind.Stun || kind == MobStatusKind.Bind;

    public void Add(MobStatusKind kind, double value, int ms)
    {
        if (!IsHeadIcon(kind))
        {
            _list[kind] = (value, ms);
            return;
        }
        int skill = (int)value;
        bool shown = IconOn(skill);
        int old = (int)Value(kind); // 0 when this kind is not on the mob
        _list[kind] = (value, ms);
        if (old != 0 && old != skill && !IconOn(old)) _dotChanges.Add((old, false)); // another skill's stun/bind of the same kind takes over the head icon
        if (!shown) _dotChanges.Add((skill, true));
    }

    // The first tick comes one interval after the cast. A refresh (the same source's same skill is on the mob already) takes the new
    // numbers and time but keeps the beat of the next tick: a skill cast more often than its interval must not push the tick away for ever.
    public void AddDot(Dot dot)
    {
        var key = (dot.Attacker, dot.Skill, dot.Source);
        if (_dots.TryGetValue(key, out var old))
        {
            dot.NextMs = old.NextMs; // a refresh: the skill is on the mob already, nothing to tell
            _dots[key] = dot;
            return;
        }
        dot.NextMs = dot.IntervalMs;
        if (!IconOn(dot.Skill)) _dotChanges.Add((dot.Skill, true));
        _dots[key] = dot;
    }

    // Starts the time of an existing DoT again (the zone does this every tick for a mob it already poisoned: no new copy of the numbers, only the time).
    public void RefreshDot(int attacker, int skill, int source, int ms) => _dots[(attacker, skill, source)].MsLeft = ms;

    // Whether the skill shows its head icon on the mob: any source has a DoT of this skill on it, or this skill's stun or bind is on it (the icon is shown once, whoever the sources are).
    private bool IconOn(int skill) =>
        _dots.Keys.Any(k => k.Skill == skill)
        || (_list.TryGetValue(MobStatusKind.Stun, out var stun) && (int)stun.value == skill)
        || (_list.TryGetValue(MobStatusKind.Bind, out var bind) && (int)bind.value == skill);

    // The skills that show a head icon on the mob now, one entry each: the DoT skills, then the stun and bind skills if they are new (what a map entry tells a newcomer).
    public IReadOnlyList<int> DotSkills()
    {
        if (_dots.Count == 0 && !_list.ContainsKey(MobStatusKind.Stun) && !_list.ContainsKey(MobStatusKind.Bind)) return Array.Empty<int>(); // most mobs have none: no allocation per drawn frame
        var skills = _dots.Keys.Select(k => k.Skill).Distinct().ToList();
        foreach (var kind in new[] { MobStatusKind.Stun, MobStatusKind.Bind })
            if (_list.TryGetValue(kind, out var s) && !skills.Contains((int)s.value)) skills.Add((int)s.value);
        return skills;
    }

    // The head icon skills (DoT skills and the stun skill) that came on the mob (true) or left it (false) since the last call, to tell every client (it draws one head icon per skill).
    public IReadOnlyList<(int skill, bool on)> TakeDotChanges()
    {
        if (_dotChanges.Count == 0) return Array.Empty<(int, bool)>(); // most steps change no DoT
        var changes = new List<(int, bool)>(_dotChanges);
        _dotChanges.Clear();
        return changes;
    }

    // Takes a DoT off the list; when it was the last thing that showed its skill's icon, the skill leaves the mob.
    private void RemoveDot((int Attacker, int Skill, int Source) key)
    {
        _dots.Remove(key);
        if (!IconOn(key.Skill)) _dotChanges.Add((key.Skill, false));
    }

    // How many DoT skills of this attacker are on the mob (one per skill, however many sources the skill has on it), for Elemental Drain.
    public int DotCount(int attacker) => _dots.Keys.Where(k => k.Attacker == attacker).Select(k => k.Skill).Distinct().Count();

    // Whether this attacker has a DoT of this skill on the mob, from any source (for the layer count of a DoT that is about to land).
    public bool HasDot(int attacker, int skill) => _dots.Keys.Any(k => k.Attacker == attacker && k.Skill == skill);

    // Whether this exact DoT (attacker, skill and source) is on the mob: a zone refreshes its own.
    public bool HasDot(int attacker, int skill, int source) => _dots.ContainsKey((attacker, skill, source));

    // The stacks this attacker will have after one more hit: a proc adds one up to the cap, a hit with no proc keeps them (HitMark does the same).
    public int StacksAfterHit(int attacker, int maxStacks, bool proc) =>
        proc ? Math.Min(MarkStacks(attacker) + 1, maxStacks) : MarkStacks(attacker);

    // Whether the mob cannot walk or touch now: a stun or a bind (Mob.Step, Mob.TryTouch).
    public bool Immobilized => _list.ContainsKey(MobStatusKind.Stun) || _list.ContainsKey(MobStatusKind.Bind);

    // Whether the mob has this status now. A DoT is any DoT, from any source: it lives in the DoT list (AddDot), so never Add(Dot, ...).
    public bool Has(MobStatusKind kind) => kind == MobStatusKind.Dot ? _dots.Count > 0 : _list.ContainsKey(kind);

    // The statuses Burning Magic counts (WZ: damage over time, stun, freeze, darkness, paralysis).
    private static readonly MobStatusKind[] BurningKinds =
        { MobStatusKind.Dot, MobStatusKind.Stun, MobStatusKind.Freeze, MobStatusKind.Darkness, MobStatusKind.Paralysis };

    // The one place that says whether a hit on this mob gets Burning Magic's final damage: the mob has any of those statuses.
    public bool HasBurningTarget
    {
        get
        {
            foreach (var kind in BurningKinds)
                if (Has(kind)) return true;
            return false;
        }
    }

    // The DoTs of one source leave with it (its disconnect, map change or cash-shop entry): no tick of a source
    // that is no longer here. Nothing else changes.
    public void RemoveDotsOf(int attacker)
    {
        if (_dots.Count == 0) return;
        foreach (var key in _dots.Keys.Where(k => k.Attacker == attacker).ToList())
            RemoveDot(key);
    }

    // The ticks that came due in the steps since the last call, oldest first (a dot that ran out in the same step still gives its last tick).
    public IReadOnlyList<Dot> TakeDue()
    {
        if (_due.Count == 0) return Array.Empty<Dot>(); // most mobs have no DoT: no allocation on their AI steps
        var due = new List<Dot>(_due);
        _due.Clear();
        return due;
    }

    // The Empirical Knowledge stacks this attacker has on the mob (0 = none).
    public int MarkStacks(int attacker) => _marks.TryGetValue(attacker, out var m) ? m.stacks : 0;

    // One hit of the attacker on this mob: a proc adds a stack (capped at maxStacks) and restarts the time; a hit with no proc
    // only refreshes the time of the stacks already there (the ticket: hitting again refreshes). A stack change is reported to the
    // owner (see TakeMarkChanges).
    public void HitMark(int attacker, int maxStacks, int ms, bool proc)
    {
        if (proc)
        {
            if (_marks.TryGetValue(attacker, out var m))
            {
                int stacks = Math.Min(m.stacks + 1, maxStacks);
                _marks[attacker] = (stacks, ms);
                if (stacks != m.stacks) _markChanges.Add((attacker, stacks));
            }
            else
            {
                _marks[attacker] = (1, ms);
                _markChanges.Add((attacker, 1));
            }
        }
        else if (_marks.TryGetValue(attacker, out var have))
            _marks[attacker] = (have.stacks, ms);
    }

    // Set the stacks outright (shot staging and tests that want a fixed stack): 0 removes.
    public void SetMark(int attacker, int stacks, int ms)
    {
        if (stacks <= 0)
        {
            if (_marks.Remove(attacker)) _markChanges.Add((attacker, 0));
            return;
        }
        _marks[attacker] = (stacks, ms);
        _markChanges.Add((attacker, stacks));
    }

    // The marks of one source leave with it (its disconnect, map change or cash-shop entry), like its DoTs.
    public void RemoveMarksOf(int attacker)
    {
        if (_marks.Remove(attacker)) _markChanges.Add((attacker, 0));
    }

    // The stack changes since the last call, to send to the owner's own client (nobody else sees these marks).
    public IReadOnlyList<(int attacker, int stacks)> TakeMarkChanges()
    {
        if (_markChanges.Count == 0) return Array.Empty<(int, int)>(); // most steps change no mark
        var changes = new List<(int, int)>(_markChanges);
        _markChanges.Clear();
        return changes;
    }

    // The number of the kind, 0 when the mob does not have it.
    public double Value(MobStatusKind kind) => _list.TryGetValue(kind, out var s) ? s.value : 0;

    // The damage % a magic hit gets from this mob's statuses (0 = none).
    public double MagicExtraDamagePct => Value(MobStatusKind.ElementalWeakness);

    public void Step(int ms)
    {
        if (_dots.Count > 0)
        {
            foreach (var (key, dot) in _dots.ToList())
            {
                int run = Math.Min(ms, dot.MsLeft);
                dot.MsLeft -= run;
                dot.NextMs -= run;
                for (; dot.NextMs <= 0; dot.NextMs += dot.IntervalMs) _due.Add(dot);
                if (dot.MsLeft == 0) RemoveDot(key);
            }
        }
        if (_marks.Count > 0)
        {
            foreach (int attacker in _marks.Keys.ToList())
            {
                var m = _marks[attacker];
                int left = m.msLeft - ms;
                if (left <= 0) { _marks.Remove(attacker); _markChanges.Add((attacker, 0)); }
                else _marks[attacker] = (m.stacks, left);
            }
        }
        if (_list.Count == 0) return;
        foreach (var kind in _list.Keys.ToList())
        {
            int left = _list[kind].msLeft - ms;
            if (left > 0)
            {
                _list[kind] = (_list[kind].value, left);
                continue;
            }
            int skill = (int)_list[kind].value;
            _list.Remove(kind);
            if (IsHeadIcon(kind) && !IconOn(skill)) _dotChanges.Add((skill, false)); // the stun or bind ran out: its icon goes unless something else still shows it
        }
    }
}
