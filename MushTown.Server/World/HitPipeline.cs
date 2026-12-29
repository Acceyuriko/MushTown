using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Server;

// The one damage pipeline of the mob world. A basic swing, a skill hit and a DoT tick all go through
// Resolve; nobody orders the steps for himself. The user's rule: a skill puts its bad status on the mob FIRST and the damage is
// calculated after, so the first hit already carries the status. The five steps, in order, for all the targets of one attack:
//   1. Collect the statuses of each target, the ones this attack is about to add included: the status rolls (Elemental Weakness mark,
//      Empirical Knowledge stack, the stun) are drawn here, a DoT is checked against the mob's element immunity. A tick of a DoT counts as a mob that has the DoT
//      (a tick rolls nothing and adds nothing, but reads the statuses already there, the marks of its source included).
//   2. Collect the bonuses: the damage % (additive bucket: Weakness, Element Amplification, the mark's damage, the Inner Ability's Abnormal Status damage on a mob with a status) and the final damage (own
//      zone: Elemental Drain and Burning Magic multiply), the DEF ignored by the mark, and the Arcane Power map multiplier (the map's
//      barrierArc against the build's ARC). The numbers of the build (panel and skill) are in the Build itself; DamageChain.Prepare joins
//      them with what is collected here into one result (DamageChain.HitBase). It is
//      worked out ONCE for one target and one attack (Step2Count counts them), whatever the number of segments.
//   3. Calculate the damage of each segment: only the two dice multiply that result (DamageChain.Roll), nothing is worked out again.
//   4. Calculate the total of the segments.
//   5. Decide what the mob loses: MP Eater, HP, death (a kill buries the mob and its statuses go with it), and only on a mob that lives
//      the new statuses land (the mark, the DoT). A mob the attack did not reach (not a target) or is immune to the DoT's element gets no status.
// DamageChain keeps the formulas; this class only decides the order and what goes into which term.
public sealed class HitPipeline
{
    // What one attack is. The caller fills it once for all its targets.
    public sealed class Attack
    {
        public Build Build;
        public Random Rng = null!;
        public int Attacker;
        public int Skill; // the tag of the hits (0 = basic swing)
        public int Pct = 100; // the skill percent of each segment
        public AttackElement Element = AttackElement.Physical;
        public int Segments = 1;
        public bool Magic; // a magic skill: Elemental Weakness and Element Amplification add damage %, MP Eater may absorb MP
        public bool OnItsOwn; // the damage comes from something that hits on its own after it was placed (a summoned unit, the timed explosions of a poison, the pulses of a switched-on skill): it is not a hit of the player's own cast (see Struck)
        public Dot? Dot; // the DoT this attack puts on each target (a copy for each mob), built by the caster
        public int StunProp; // the chance, in percent, that each target is stunned for StunMs (0 = this attack stuns nobody); the stun carries Skill as its head icon
        public int StunMs;
        public int BindProp; // the chance, in percent, that each target is bound for BindMs (0 = this attack binds nobody); the bind carries Skill as its head icon
        public int BindMs;
        public int NormalPct; // damage % against a mob that is not a boss (Creeping Toxin's WZ nbdR), in the same sum as the other damage %
        public int IedPct; // enemy DEF ignored by this skill (WZ ignoreMobpdpR), one more source beside the build's own and the mark's (each source is its own factor: DamageChain.CombineIedPct)
        public IReadOnlyList<int> SkillList = Array.Empty<int>(); // WZ skillList of the skill: the toggle skills that give it final damage while they are on (Mana Overload: SkillBoost.ToggleFinal, made by SkillDef.JudgeNumbers at the cast); a hit with no skill list gets none
        public Func<Mob, double>? FinalPctOf; // final damage % this attack has against one mob (Creeping Toxin's blast on a mob a blast hit a moment ago: negative); null: none
        public bool Tick; // a DoT tick: it takes every bonus a hit takes (the user's rule: a tick is no special case) except these four: it never crits, rolls no status (no Weakness or mark roll),
        // takes no MP Eater, and adds no new status; the hit is flagged Dot. A direct tick (see Direct) does crit.
        public bool Direct; // a tick that is a direct hit (Dot.Direct: Ignite's wall): it crits, and the boost node's final damage is the number of a hit, not of a tick; the rest of a tick stays
        public int Map; // where the caster stands (Elemental Drain counts around him; a tick reads the place where its DoT was cast)
        public float CasterX;
        public float CasterY;
    }

    // What the first two steps found for one target.
    private sealed class Frame
    {
        public Mob M = null!;
        public bool Weaken; // the mark rolled: Elemental Weakness lands (on a mob that lives)
        public bool MarkProc; // the stack rolled: Empirical Knowledge adds one (on a mob that lives)
        public bool DotLands;
        public bool StunLands; // the stun rolled: it lands (on a mob that lives)
        public bool BindLands; // the bind rolled: it lands (on a mob that lives)
        public bool CountsDot; // the DoT skill of this attack is on the mob after step 1 (it lands now, or a tick's own DoT): one layer for Elemental Drain
        public bool Burning; // a status Burning Magic counts is on the mob, or lands now
        public double WeaknessPct; // the damage % of Elemental Weakness this hit has (the mark on the mob, or the one rolled now)
        public double MarkDmg; // the damage % and DEF ignored of this attacker's stacks after this hit
        public double MarkIed;
    }

    // A swing or a skill cast of a player hit this mob (the mob, the attacker): not a DoT tick, not a hit of something that hits on its own (Attack.OnItsOwn).
    public Action<Mob, int> Struck { get; init; } = (_, _) => { };

    // How many step-2 results were worked out (one for each target of an attack, not one for each segment): the tests read it.
    public int Step2Count { get; private set; }

    // The world's final damage multiplier (--final-ratio, 1 = off): a test knob that multiplies the output of every hit.
    public double FinalRatio { get; set; } = 1;

    // Optional hook for Pierre red/blue hat rules (CraData.PierreHatOfMob / BossRules.PierreHatDamageFactor).
    public Func<int, int>? PierreHatOf { get; init; }

    private const int DrainRangePx = 800; // Elemental Drain: the WZ range, the radius of the circle around the caster whose DoTs count

    private readonly Func<int, WzSkillData> _wz;
    private readonly IEnumerable<Mob> _lives;
    private readonly Action<Mob, Random, int, Build> _kill; // the mob left the world: remove it, its grave and its drops
    private readonly Action<Mob> _flushMarks; // the mark changes of the mob go to their owners
    private readonly Func<int, int> _barrierArc; // a map's Arcane Power requirement (MapInfo.BarrierArc; 0 = no force)

    private double _weakPct; // Elemental Weakness: the damage % it adds (WZ x) and its time (WZ time), read by Prepare
    private int _weakMs;
    private bool _markLoaded; // the Empirical Knowledge numbers, read once from skill/wz/80002762.json
    private int _markMaxStacks;
    private int _markTimeMs;
    private double _markDamagePct; // the damage %, per stack (WZ common y)
    private double _markIedPct; // the DEF-ignored %, per stack (WZ common w)

    public HitPipeline(Func<int, WzSkillData> wz, IEnumerable<Mob> lives, Action<Mob, Random, int, Build> kill, Action<Mob> flushMarks,
        Func<int, int> barrierArc)
    {
        _wz = wz;
        _lives = lives;
        _kill = kill;
        _flushMarks = flushMarks;
        _barrierArc = barrierArc;
    }

    // The numbers the statuses of this build need, read from the WZ files now, in the cast: the tick loop that lands a ball must not read
    // files (a missing file would throw there and end the loop for everyone). Empirical Knowledge: stack cap (WZ x), time (WZ time, seconds),
    // damage % per stack (WZ y), DEF-ignored % per stack (WZ w).
    public void Prepare(Build build)
    {
        if (build.Passive(ElementalWeakness.Prop) > 0)
        {
            var weak = _wz(WzSkillData.ElementalWeakness);
            _weakPct = weak.Value("x", weak.MaxLevel);
            _weakMs = (int)weak.Value("time", weak.MaxLevel) * 1000;
        }
        if (build.Passive(EmpiricalKnowledge.Prop) > 0 && !_markLoaded)
        {
            var mark = _wz(WzSkillData.EmpiricalKnowledge);
            _markMaxStacks = (int)mark.Value("x", mark.MaxLevel);
            _markTimeMs = (int)(mark.Value("time", mark.MaxLevel) * 1000);
            _markDamagePct = mark.Value("y", mark.MaxLevel);
            _markIedPct = mark.Value("w", mark.MaxLevel);
            _markLoaded = true;
        }
    }

    // Elemental Drain: how many layers count near one point. It walks the live mobs of the map and sums the DoT skills of this caster
    // (MobStatuses.DotCount: one per skill; WZ says "your" DoTs, so the DoTs of other players do not count), inside the WZ range circle
    // around the caster's feet, then caps the sum at max (the skill's max, ElementalDrain.Max; 0 when not learned). The server also calls it once a tick, to tell each caster the layers it displays.
    // Known gap: a mob this very hit kills still counts the layer of this attack's DoT in step 2 (up to +3% on that hit).
    public int DrainLayers(int map, float x, float y, int max, int attacker) => DrainLayers(map, x, y, max, attacker, null, 0);

    // The same with the DoT this attack is about to put on its targets counted too (a skill the mob does not carry yet is one more layer).
    private int DrainLayers(int map, float x, float y, int max, int attacker, List<Frame>? frames, int dotSkill)
    {
        if (max <= 0) return 0;
        int layers = 0;
        foreach (var m in _lives)
        {
            if (m.Map != map) continue;
            float dx = m.X - x, dy = m.Y - y;
            if (dx * dx + dy * dy > DrainRangePx * DrainRangePx) continue;
            layers += m.Statuses.DotCount(attacker);
            if (frames != null && frames.Any(f => f.M == m && f.CountsDot && !m.Statuses.HasDot(attacker, dotSkill))) layers++;
        }
        return Math.Min(layers, max);
    }

    // Final damage sources multiply (Elemental Drain, Burning Magic): the percent of their product.
    private static double FinalBonus(double a, double b) => ((1 + a / 100) * (1 + b / 100) - 1) * 100;

    // One attack on its targets: the five steps above. Returns the hits, targets in order, each with its segments.
    public List<MobWorld.Hit> Resolve(IReadOnlyList<Mob> targets, Attack a)
    {
        var build = a.Build;
        // 1. statuses (the ones to add too)
        var frames = targets.Select(m => Collect(m, a)).ToList();
        // 2. bonuses: Elemental Drain is one number for the whole attack, read around the caster after the statuses of step 1 (the DoT it adds counts).
        // Fervent Drain replaces it: once learned, each layer is worth FerventDrain.Pct (5%), not ElementalDrain.Pct + FerventDrain.Pct.
        int drainPerLayer = build.Passive(FerventDrain.Pct) > 0 ? build.Passive(FerventDrain.Pct) : build.Passive(ElementalDrain.Pct);
        double drain = drainPerLayer <= 0 ? 0
            : drainPerLayer * DrainLayers(a.Map, a.CasterX, a.CasterY, build.Passive(ElementalDrain.Max), a.Attacker, frames, a.Tick ? a.Skill : a.Dot?.Skill ?? 0);
        var hits = new List<MobWorld.Hit>();
        double toggled = a.SkillList.Aggregate(0.0, (sum, toggle) => FinalBonus(sum, SkillBoost.GetNode(build, toggle, SkillBoost.ToggleFinal))); // a toggle skill that is on: its final damage, a factor of its own (a tick takes it too)
        foreach (var f in frames)
        {
            var m = f.M;
            if (m.Hp == 0 || m.Invincible) continue; // stale target reference or WZ info/invincible
            // WZ info/fixedDamage (e.g. Gollux reward heart 9601461): each direct hit deals exactly FixedDamage, ignoring defense/crit/HardSkin.
            var rolls = new List<(long damage, bool crit)>();
            if (m.FixedDamage > 0)
            {
                for (int i = 0; i < a.Segments; i++) rolls.Add((m.FixedDamage, false));
            }
            else
            {
                // The hyper passives of the skill (SkillBoost): damR joins the damage % (a tick too: the DoT is the skill's damage) and ignoreMobpdpR the DEF ignored by this skill.
                double extraDmg = (a.Magic ? f.WeaknessPct + build.MagicDmgPct : 0) + f.MarkDmg + (m.Boss ? 0 : a.NormalPct) + (f.Burning ? build.Passive(StatusDamage.Pct) : 0) + SkillBoost.Get(build, a.Skill, SkillBoost.DamR);
                // The boost nodes of the skill (SkillBoost.Node: made from the node levels by BoostSkill.Expand at the cast): final damage is its own factor with the other final damage sources (a tick takes the DoT number, a direct
                // tick (Ignite's wall) the hit's), DEF ignored is one more factor with the skill's own (CombineIedPct: every source multiplies), crit rate points join the build's (a direct tick crits).
                double extraFinal = FinalBonus(FinalBonus(FinalBonus(FinalBonus(drain, f.Burning ? build.DotFinalPct : 0), a.FinalPctOf?.Invoke(m) ?? 0), SkillBoost.GetNode(build, a.Skill, a.Tick && !a.Direct ? SkillBoost.DamRFinalDot : SkillBoost.DamRFinal)), toggled);
                if (FinalRatio != 1) extraFinal = FinalBonus(extraFinal, (FinalRatio - 1) * 100); // --final-ratio: one more final damage factor, off when 1
                var step2 = DamageChain.Prepare(build, m.Def, m.Level, m.ElemAttr, a.Element, a.Pct, m.Boss, extraDmg, extraFinal,
                    DamageChain.CombineIedPct(f.MarkIed, a.IedPct, SkillBoost.Get(build, a.Skill, SkillBoost.IgnoreMobpdpR), SkillBoost.GetNode(build, a.Skill, SkillBoost.IgnoreMobpdpR)), SkillBoost.GetNode(build, a.Skill, SkillBoost.Cr),
                    barrierArc: _barrierArc(a.Map), playerArc: build.Arc);
                Step2Count++;
                // 3. each segment: the dice only (a tick has no crit roll, 1.0 never crits, unless it is a direct tick)
                for (int i = 0; i < a.Segments; i++)
                {
                    double roll = a.Rng.NextDouble();
                    double crit = a.Tick && !a.Direct ? 1.0 : a.Rng.NextDouble();
                    var result = DamageChain.Roll(step2, roll, crit);
                    bool isCrit = result.CritMultiplier > 1.0;
                    long dmg = result.TotalDamage;
                    // Gollux P3 142/8 HARDSKIN (未核实倍率): reduce non-critical hits while active.
                    if (!isCrit && m.Statuses.Has(MobStatusKind.HardSkin))
                        dmg = Math.Max(1L, (long)(dmg * GolluxData.HardSkinNonCritFactor));
                    rolls.Add((dmg, isCrit));
                }
            }
            // 4. the total (apply Pierre red/blue hat rules: same color heals boss 100% [未核实], opposite color deals 200%).
            long total = rolls.Sum(r => r.damage);
            int bossHat = m.FixedDamage > 0 ? BossRules.HatNone : CraData.PierreHatOfMob(m.MobId);
            if (bossHat != BossRules.HatNone && PierreHatOf != null)
            {
                int playerHat = PierreHatOf(a.Attacker);
                double hatFactor = BossRules.PierreHatDamageFactor(playerHat, bossHat);
                if (hatFactor == 0.0)
                {
                    long heal = BossRules.PierreHatHealAmount(total, playerHat, bossHat);
                    if (heal > 0)
                    {
                        long added = Math.Min(Math.Max(0, m.MaxHp - m.Hp), heal);
                        m.Hp += added;
                    }
                    if (!a.Tick && !a.OnItsOwn) Struck(m, a.Attacker);
                    // Plan A (user 2026-12-27): single settle Hit carrying negative heal amount (even at full HP, never 0).
                    hits.Add(new MobWorld.Hit(m.Uid, m.Map, -heal, m.Hp, m.Exp, a.Skill, m.MobId, false,
                        Settle: true, MpGain: 0, Dot: a.Tick));
                    continue;
                }
                if (hatFactor != 1.0)
                {
                    for (int i = 0; i < rolls.Count; i++)
                        rolls[i] = ((long)(rolls[i].damage * hatFactor), rolls[i].crit);
                    total = rolls.Sum(r => r.damage);
                }
            }
            // 5. what the mob loses. MP Eater: one roll for each mob a magic hit reaches (0 = not learned, no random number is spent). A proc absorbs
            // ceil(maxMP x pct%) of the mob's current MP (at least 1 when it has any; Boss uses the boss share), never more than it holds.
            int mpGain = 0;
            int mpEaterProp = build.Passive(MpEater.Prop);
            if (a.Magic && !a.Tick && mpEaterProp > 0 && a.Rng.NextDouble() * 100 < mpEaterProp && m.MaxMp > 0 && m.Mp > 0)
            {
                int sharePct = m.Boss ? build.Passive(MpEater.BossPct) : build.Passive(MpEater.Pct);
                long amount = Math.Min((long)Math.Ceiling(m.MaxMp * sharePct / 100.0), m.Mp);
                m.Mp -= amount;
                mpGain = (int)amount;
            }
            m.Hp = Math.Max(0, m.Hp - total);
            if (m.Hp <= m.SelfDestructHp) m.Hp = 0; // WZ selfDestruction: at that HP it dies by itself
            if (!a.Tick && !a.OnItsOwn) Struck(m, a.Attacker);
            if (m.Hp == 0) _kill(m, a.Rng, a.Attacker, build);
            else if (!a.Tick)
            {
                Land(f, a);
                m.Pose?.Flinch(); // the views flinch at every hit that is not a DoT tick
            }
            long hpLeft = m.SilentDeath ? 1 : m.Hp; // only the client needs a nonlethal hit before MobTake
            for (int i = 0; i < a.Segments; i++)
                hits.Add(new MobWorld.Hit(m.Uid, m.Map, rolls[i].damage, hpLeft, m.Exp, a.Skill, m.MobId, rolls[i].crit,
                    Settle: i == 0, MpGain: i == 0 ? mpGain : 0, Dot: a.Tick));
        }
        return hits;
    }

    // Step 1 for one mob. The Elemental Weakness chance (the build's prop, in percent; 0 means not learned and no random number is spent) and the
    // Empirical Knowledge chance are rolled once per mob, before its damage. The mark's stacks counted are the ones after this hit (a proc adds one up to
    // the cap; a hit with no proc keeps them), so the first hit already has them. A mob immune to the skill's element does not get its DoT.
    private Frame Collect(Mob m, Attack a)
    {
        var f = new Frame { M = m, WeaknessPct = m.Statuses.MagicExtraDamagePct };
        var build = a.Build;
        int weaknessProp = build.Passive(ElementalWeakness.Prop);
        if (!a.Tick && weaknessProp > 0 && a.Rng.NextDouble() * 100 < weaknessProp)
        {
            f.Weaken = true;
            f.WeaknessPct = _weakPct;
        }
        int markProp = build.Passive(EmpiricalKnowledge.Prop);
        if (markProp > 0)
        {
            f.MarkProc = !a.Tick && a.Rng.NextDouble() * 100 < markProp; // a tick rolls nothing: it counts the stacks as they are
            int stacks = m.Statuses.StacksAfterHit(a.Attacker, _markMaxStacks, f.MarkProc);
            f.MarkDmg = stacks * _markDamagePct;
            f.MarkIed = stacks * _markIedPct;
        }
        if (a.Tick)
        {
            f.Burning = true; // the DoT it comes from is the status (the last tick comes after the DoT left the mob's list)
            f.CountsDot = true;
            return f;
        }
        f.StunLands = a.StunProp > 0 && a.Rng.NextDouble() * 100 < a.StunProp; // no random number is spent when the attack stuns nobody
        f.BindLands = a.BindProp > 0 && a.Rng.NextDouble() * 100 < a.BindProp; // no random number is spent when the attack binds nobody
        f.DotLands = a.Dot != null && MobElemAttr.Multiplier(m.ElemAttr, a.Element) > 0;
        f.CountsDot = f.DotLands;
        f.Burning = f.DotLands || f.StunLands || m.Statuses.HasBurningTarget; // a stun that lands now counts for Burning Magic like one already there; a bind does not (WZ text has no bind)
        return f;
    }

    // Step 5, the statuses land on a mob that lives: the Weakness mark (it refreshes), the mark stacks (a proc adds, any hit refreshes the time;
    // the owner's client is told), the stun (a stun again restarts its time), the bind (a bind again restarts its time) and the DoT (the same source's same skill refreshes).
    private void Land(Frame f, Attack a)
    {
        var m = f.M;
        if (f.Weaken) m.Statuses.Add(MobStatusKind.ElementalWeakness, _weakPct, _weakMs);
        if (a.Build.Passive(EmpiricalKnowledge.Prop) > 0)
        {
            m.Statuses.HitMark(a.Attacker, _markMaxStacks, _markTimeMs, f.MarkProc);
            _flushMarks(m);
        }
        if (f.StunLands) m.Statuses.Add(MobStatusKind.Stun, a.Skill, a.StunMs);
        if (f.BindLands) m.Statuses.Add(MobStatusKind.Bind, a.Skill, a.BindMs);
        if (f.DotLands) m.Statuses.AddDot(a.Dot!.Clone());
    }
}
