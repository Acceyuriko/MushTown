using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Poison Chain (40002.img 400021101, a V skill), the server side. The skill's main class, its export, its shot notes and the SecondAtom explanation are in MushTown.Shared/Skills/FirePoison/PoisonChain.cs.
// Every number is read at the level of the caster's V node (WzSkillData.LevelIn); the numbers of the two children (400021102 the poison, 400021103 one explosion) are read at the level of the PARENT's node (they are not in the Build).
// Rules (the code below is where each one lives):
//   Cast: the generic box judges it at the body action's attack frame (WZ lt/rb round the CASTER, mobCount 2 nearest, attackCount 4 hits of damage 250+10*x %, poison element). AfterJudge then puts the poison on the mobs that live.
//   One cast is one ChainPoison (a SimComponent of the world's Casts container): the poisoned mobs of the cast, the explosions the cast has made, and the one place where the budget is counted.
//   Poison: lasts WZ y (20) s from the tick it landed; Poisoned.AgeMs counts it. It is no DoT of the mob's status list, so it is no layer of Elemental Drain (WZ: "Doesn't activate Elemental Drain").
//   Explosions: every mob explodes on its own beat: the first one WZ child-102 y (1800 ms) after the CAST began (so 1800 - 500 = 1300 ms after the poison landed; the video, 未核实: WZ gives only the 1800 ms between two explosions), then
//   every y (1800 ms) after that. Each is attackCount (5) hits of the child-103 damage % (q = 150+6*x) PLUS the child-103 u (s = 30+x) for each layer after the first. A mob has 1 layer
//   when the poison lands and one more after each explosion, up to WZ z (5) (video, 未核实: the numbers grow with the explosions and stop at the fifth layer). Only the mob that explodes is hit (WZ child-103 mobCount 1); the spread is poison, not damage: the others get the poison, never the hits.
//   The hits are tagged with the child's id (its own hit art, no spark of the parent's); the pipeline treats them like any other WZ hit (crit, Elemental Drain by the other DoTs on the mob, hit listeners).
//   A mob with no box when an explosion is due (Mob.Untouchable: the Zakum body under ground or in the air; Mob.Boxless: a frame without a box, such as an arm's slam) is not blown up: an explosion is one whole hit, not damage over time (T-20261222220534). That beat is lost, it counts in no cap and
//   adds no layer, and nothing spreads from it; the next comes a beat later. The additional explosion leaves such a mob out too.
//   Caps: one mob explodes at most WZ w (9) times; the cast explodes at most WZ u (17) times over all its mobs. When the 17th has exploded the explosions are used up: every mob that still lives takes one more explosion (not counted: WZ
//   "all poison is removed, followed by an additional explosion", the bigger art; WZ does not say who it hits, 未核实: every poisoned mob), and all the poison is gone at once (WZ: "wear off from every enemy simultaneously").
//   The video (未核实) shows the two mobs of one cast exploding about 0.2 s apart (606.4 and 606.6 s, then every 1.8 s); here both explode in the same tick: not done.
//   A mob that reaches its own 9 explosions only stops exploding: its poison stays until its 20 s end (the video).
//   A caster that leaves the map or the game takes the poison away (MobWorld.CancelBalls), like his orbs.
//   Spread (A4b, T-20261201161937; WZ text, and the user's calls of 2026-12-03 where the text leaves it open; the video shows no spread and no crystal: every rule here is 未核实 but the numbers): the search is round the POISONED mob (the user's call), never round the caster; it finds the
//   mobs of the map that live and are not poisoned by this cast within WZ child-102 range (330 px, from the middle of the body to the middle of the body), the nearest first.
//     - After each explosion of a mob that still lives (WZ h: "Explosions from poisoned enemies attack 5 times with 330% damage periodically, and spread to 3 enemies nearby that aren't poisoned."): the poison goes to the nearest x (child 102, 3)
//       of them (one layer each, the spread burst art).
//     - When a poisoned mob dies (WZ Desc: "If an enemy dies or disappears before an explosion, the poison spreads to nearby enemies immediately"): the same spread from where it stood (its last X and Y). A mob its own explosion killed spreads
//       once: the hits are on its HP at once, so it is found dead right after the explosion and the "after the explosion" spread does not run for it (Chain_AMobTheExplosionKilled_SpreadsOnce_AndLeavesOneCrystal: at most 3 mobs, and one crystal when nobody
//       is near). The cast's own 4 hits that kill every target they hit: nothing is poisoned, so no spread and no crystal (a known edge: WZ and the user did not say).
//     - The crystal comes up whenever a spread wants to go and finds nobody (WZ h: "If there are no enemies nearby, this skill creates a poison crystal for 5 sec. The poison crystal either spreads to 1 enemy nearby and disappears or naturally
//       disappears, without spreading, when the duration ends."; the user decided on 2026-12-03 that this line is all three cases): (1) after an explosion the spread finds nobody: a crystal at the middle of the body of the mob that exploded
//       (the mob lives on; one crystal each time); (2) a poisoned mob dies and the spread finds nobody: a crystal at the middle of its body; (3) the cast hits no mob: a crystal at the middle of the caster's body (the user's decision of 2026-12-04, so it
//       does not sink into the platform; the box origin is his feet and the server has no body height for a player, so ChainPoison.CasterBodyH, 75 px, is the developer's measure of the default avatar: 未核实). A crystal stands s2 (5) s (SecondAtom 38's expire is 5000 as well). A spread that finds somebody (even fewer than x) makes no crystal. How many crystals: at most one for each explosion (the cast has at most u, 17), one for each poisoned mob that dies, and one for a cast that hit nothing;
//       they stand together when many mobs die, and the end of the cast (17 explosions used up) or the caster leaving takes them all.
//     - A crystal (WZ: "spreads to 1 enemy nearby and disappears or naturally disappears, without spreading, when the duration ends"): each tick it looks round itself for the same kind of mob, bulletCount (child 102, 1) of them: the nearest
//       one is poisoned and the crystal is gone; at the end of its time it is gone with no spread.
//     - A mob poisoned by the spread has the same numbers as one the cast poisoned (20 s, 1 layer, 9 explosions); its first explosion comes one beat (1800 ms) after it was poisoned (the cast's own first explosion comes 1300 ms after the
//       landing because the beat counts from the cast; the video has no spread to measure). Its explosions count in the cast's 17, and when the 17th has exploded the additional explosion and the end take the mobs and the crystals of the cast
//       (all the poison is removed).
//     - Not read: the other fields of child 102 (w 5, z 480, q 90, v 43, v2 350, w2 3, subTime 540) and SecondAtom 38's type 20, forward 0, overlay 2: what they do is not in the WZ text.
//   ChainPoison.Add is the one door a mob gets poisoned by (the cast, the spread and the crystal all go through it), so the numbers, the budget and the events are the same; Poison(mob) is the cast's call of it.
//   A mob whose poison has run out (its 20 s: Leave) can be poisoned again by the spread or a crystal: it has 1 layer and 9 explosions again, and the cast's 17 still cap them all (Chain_APoisonThatRanOut_CanBePoisonedAgain). A lone mob can
//   so keep a cast going through its own crystals (explosion, crystal, poison given back when it ran out) until the 17 are used up.
[ServerSkill(WzSkillData.PoisonChain)]
internal sealed class PoisonChainServer : SkillBehavior
{
    public override void AfterJudge(HitContext h)
    {
        var alive = h.Targets.Where(m => m.Hp > 0).ToList(); // the 4 hits may have killed one
        if (alive.Count == 0 && h.Targets.Count > 0) return; // the hits killed them all: no poison, no crystal
        var chain = h.World.Tree.Casts.Add(new ChainPoison(h));
        foreach (var m in alive) chain.Poison(m);
        if (alive.Count == 0) chain.Stand(h.Map, h.OriginX, h.OriginY - ChainPoison.CasterBodyH / 2f, -MobWorld.TickMs); // the cast hit no mob: the crystal stands at the middle of the caster's body (the origin is his feet; the age: see Poison)
    }
}

// One mob that carries the poison of a cast.
internal sealed class Poisoned
{
    public Mob Mob = null!;
    public int AgeMs; // since the landing: -TickMs when it landed (the world steps the cast in the tick that made it, so this is 0 at the end of that tick)
    public int Done; // the explosions this mob has made; the next is due at AgeMs = First + Done * _beat
    public int First; // ms from the landing to the first explosion
}

// A poison crystal (the spread found nobody: after an explosion, when a poisoned mob died, or when the cast hit no mob).
internal sealed class Crystal
{
    public int Uid;
    public int Map;
    public float X; // where it stands: the middle of the body of the mob it came from (a cast that hit nothing: the middle of the caster's body)
    public float Y;
    public int AgeMs;
}

// The poison of one Poison Chain cast. It steps in the world's Casts container (before the mobs move, like the balls that land), and its hits go to the tick's strikes.
internal sealed class ChainPoison : SimComponent
{
    public const float CasterBodyH = 75; // the body height of the default avatar in px (measured on its stand frame; the server has none for a player: 未核实)

    private readonly MobWorld _world;
    private readonly WzSkillData _blast; // the child 400021103: the explosion
    private readonly Random _rng;
    private readonly Build _build;
    private readonly AttackElement _element;
    private readonly float _casterX;
    private readonly float _casterY;
    private readonly int _life; // ms
    private readonly int _beat; // ms between two explosions of one mob
    private readonly int _first; // ms from the landing to a mob's first explosion: the beat counted from the cast began, so the landing's own delay (the attack frame, as the generic cast waits for it) is taken off. A4b's spread asks for its own
    private readonly int _perMob;
    private readonly int _total;
    private readonly int _maxLayers;
    private readonly int _segments;
    private readonly int _pct;
    private readonly int _perLayer;
    private readonly int _spread; // mobs one spread poisons (child 102 x)
    private readonly int _range; // px from the middle of a body (child 102 range)
    private readonly int _crystalSpread; // mobs a crystal poisons (child 102 bulletCount)
    private readonly int _crystalMs; // s2 s: the crystal's time (SecondAtom 38's expire 5000 says the same)
    private int _done; // the explosions of the whole cast
    private readonly List<Poisoned> _mobs = new();
    private readonly List<Crystal> _crystals = new();

    public int Attacker { get; }

    public ChainPoison(HitContext h)
    {
        var wz = h.Wz;
        int level = wz.LevelIn(h.Build); // the children read the node's level, not their own max
        var mark = wz.Children.Single(k => k.SkillId == WzSkillData.PoisonChainMark);
        _blast = wz.Children.Single(k => k.SkillId == WzSkillData.PoisonChainBlast);
        _world = h.World;
        _rng = h.Rng;
        _build = h.Build;
        _element = h.Element;
        _casterX = h.CasterX;
        _casterY = h.CasterY;
        Attacker = h.Attacker;
        _life = (int)(wz.Value("y", level) * 1000);
        _beat = (int)mark.Value("y", level);
        int landing = (wz.AttackDelayMs + 2 * MobWorld.TickMs - 1) / MobWorld.TickMs * MobWorld.TickMs; // the tick the cast lands in, as ms since the cast: the generic cast waits AttackDelayMs + one tick
        _first = _beat - landing;
        _perMob = (int)wz.Value("w", level);
        _total = (int)wz.Value("u", level);
        _maxLayers = (int)wz.Value("z", level);
        _segments = (int)_blast.Value("attackCount", level);
        _pct = (int)_blast.Value("damage", level);
        _perLayer = (int)_blast.Value("u", level);
        _spread = (int)mark.Value("x", level);
        _range = (int)mark.Value("range", level);
        _crystalSpread = (int)mark.Value("bulletCount", level);
        _crystalMs = (int)(wz.Value("s2", level) * 1000);
    }

    // The damage % of one explosion of a mob that has made `done` explosions: the base and one bonus for each layer after the first (a mob has 1 layer at first, one more after each explosion, at most z).
    public static int Pct(int pct, int perLayer, int maxLayers, int done) => pct + perLayer * (Math.Min(1 + done, maxLayers) - 1);

    // The one door a mob gets poisoned by. The cast (this, in AfterJudge: the world steps the cast in the tick that made it, so the age is -TickMs and 0 at the end of that tick; the first explosion is the beat counted
    // from the cast) and the spread (Spread: made inside Step, which does not step it again in that tick: the age is 0, and the first explosion is one beat after).
    public void Poison(Mob m) => Add(m, _first, -MobWorld.TickMs, 0);

    private void Add(Mob m, int first, int ageMs, int kind)
    {
        _mobs.Add(new Poisoned { Mob = m, AgeMs = ageMs, First = first });
        _world.Events.Raise(new ChainPoisonEvent(m.Uid, 1, kind, Attacker));
    }

    // The mobs of the map that live, are not poisoned by this cast and are within the range of a point (Mob.DistanceTo), the nearest first.
    private List<Mob> Near(int map, float x, float y, int count)
    {
        return _world.Lives.Where(m => m.Map == map && m.Hp > 0 && _mobs.All(p => p.Mob != m) && m.DistanceTo(x, y) <= _range).OrderBy(m => m.DistanceTo(x, y)).Take(count).ToList();
    }

    // The spread round a mob: the poison goes to the nearest `count` mobs that can take it (kind 3: the spread burst plays on them); with none to take it a crystal stands at the middle of this mob's body.
    private void Spread(Mob from, int count)
    {
        var found = Near(from.Map, from.Aim.X, from.Aim.Y, count);
        foreach (var m in found) Add(m, _beat, 0, 3);
        if (found.Count == 0) Stand(from.Map, from.Aim.X, from.Aim.Y, 0);
    }

    // A crystal comes up (the poison found nobody to go to): it looks round itself every tick until its time is over.
    public void Stand(int map, float x, float y, int ageMs)
    {
        var c = new Crystal { Uid = _world.Tree.Uids.NextCrystal(), Map = map, X = x, Y = y, AgeMs = ageMs };
        _crystals.Add(c);
        _world.Events.Raise(new ChainCrystalEvent(c.Uid, c.Map, c.X, c.Y, 1, Attacker));
    }

    public override void Step(int ms)
    {
        var poisoned = _mobs.ToList(); // the mobs this tick's spread poisons are not in it: they are stepped from the next tick
        foreach (var c in _crystals.ToList())
        {
            c.AgeMs += ms;
            if (Near(c.Map, c.X, c.Y, _crystalSpread) is { Count: > 0 } found)
            {
                foreach (var m in found) Add(m, _beat, 0, 3);
                EndCrystal(c, 2);
            }
            else if (c.AgeMs >= _crystalMs) EndCrystal(c, 0);
        }
        foreach (var p in poisoned)
        {
            if (p.Mob.Hp <= 0) { Die(p); continue; }
            p.AgeMs += ms;
            while (p.Done < _perMob && _done < _total && p.Mob.Hp > 0 && p.AgeMs >= p.First + p.Done * _beat)
            {
                if (p.Mob.Untouchable || p.Mob.Boxless) // no box, no hit (the Zakum body under ground or in the air, a frame without a box): this beat is lost and counts nothing
                {
                    p.First += _beat;
                    continue;
                }
                Explode(p, 1);
                if (p.Mob.Hp > 0 && _done < _total) Spread(p.Mob, _spread);
            }
            if (_done >= _total)
            {
                Finish();
                return;
            }
            if (p.Mob.Hp <= 0) Die(p);
            else if (p.AgeMs >= _life) Leave(p);
        }
        if (_mobs.Count == 0 && _crystals.Count == 0) Owner.Dead = true;
    }

    // The explosions are used up: every mob that lives takes the additional explosion, and all the poison and the crystals go.
    private void Finish()
    {
        foreach (var p in _mobs.ToList())
        {
            if (p.Mob.Hp > 0 && !p.Mob.Untouchable && !p.Mob.Boxless) Explode(p, 2);
            Leave(p);
        }
        foreach (var c in _crystals.ToList()) EndCrystal(c, 0);
        Owner.Dead = true;
    }

    // One explosion of one mob: attackCount hits of its own damage %; kind 1 counts for the caps, kind 2 (the additional one) does not.
    private void Explode(Poisoned p, int kind)
    {
        int pct = Pct(_pct, _perLayer, _maxLayers, p.Done);
        if (kind == 1)
        {
            p.Done++;
            _done++;
        }
        foreach (var hit in _world.ResolveWz(new List<Mob> { p.Mob }, p.Mob.Map, _rng, _build, _blast, _element, _segments, pct, Attacker, null, _casterX, _casterY, onItsOwn: true)) // the poison on the mob blows up by itself
            _world.Strikes.Add((hit, Attacker));
        _world.Events.Raise(new ChainPoisonEvent(p.Mob.Uid, Math.Min(1 + p.Done, _maxLayers), kind, Attacker));
    }

    private void Leave(Poisoned p)
    {
        _mobs.Remove(p);
        _world.Events.Raise(new ChainPoisonEvent(p.Mob.Uid, 0, 0));
    }

    // A poisoned mob died: its poison goes and spreads from where it stood (a crystal when there is nobody to take it). A mob its own explosion killed is found dead right after the explosion (the hits are on its HP at once, so the
    // spread after the explosion does not run for it): it spreads once, here (Chain_AMobTheExplosionKilled_SpreadsOnce_AndLeavesOneCrystal).
    private void Die(Poisoned p)
    {
        Leave(p);
        Spread(p.Mob, _spread);
    }

    // A crystal goes: state 2 when it spread to a mob, 0 when its time was over or the poison was wiped.
    private void EndCrystal(Crystal c, int state)
    {
        _crystals.Remove(c);
        _world.Events.Raise(new ChainCrystalEvent(c.Uid, c.Map, c.X, c.Y, state, Attacker));
    }

    // The caster left (CancelBalls): the poison and the crystals go with no explosion and no spread.
    public void Cancel()
    {
        foreach (var p in _mobs.ToList()) Leave(p);
        foreach (var c in _crystals.ToList()) EndCrystal(c, 0);
        _world.Tree.Casts.Remove(this);
    }
}
