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
//   when the poison lands and one more after each explosion, up to WZ z (5) (video, 未核实: the numbers grow with the explosions and stop at the fifth layer). Only the mob that explodes is hit (WZ child-103 mobCount 1; the spread to others is A4b).
//   The hits are tagged with the child's id (its own hit art, no spark of the parent's); the pipeline treats them like any other WZ hit (crit, Elemental Drain by the other DoTs on the mob, hit listeners).
//   Caps: one mob explodes at most WZ w (9) times; the cast explodes at most WZ u (17) times over all its mobs. When the 17th has exploded the explosions are used up: every mob that still lives takes one more explosion (not counted: WZ
//   "all poison is removed, followed by an additional explosion", the bigger art; WZ does not say who it hits, 未核实: every poisoned mob), and all the poison is gone at once (WZ: "wear off from every enemy simultaneously").
//   The video (未核实) shows the two mobs of one cast exploding about 0.2 s apart (606.4 and 606.6 s, then every 1.8 s); here both explode in the same tick: not done.
//   A mob that reaches its own 9 explosions only stops exploding: its poison stays until its 20 s end (the video).
//   A mob that dies loses its poison at once. WZ says it spreads to nearby enemies, or becomes a crystal: that is A4b. The place to do it is Leave (the dead mob still has its last X and Y: the search is round THAT mob, not the caster).
//   A caster that leaves the map or the game takes the poison away (MobWorld.CancelBalls), like his orbs.
//   The next ticket (A4b) asks Poison(mob) for a mob it found round a poisoned mob (ChainPoison.Poison is the one door a mob gets poisoned by; the cast and the spread both use it), so the numbers, the budget and the events are the same.
[ServerSkill(WzSkillData.PoisonChain)]
internal sealed class PoisonChainServer : SkillBehavior
{
    public override void AfterJudge(HitContext h)
    {
        var alive = h.Targets.Where(m => m.Hp > 0).ToList(); // the 4 hits may have killed one
        if (alive.Count == 0) return;
        var chain = h.World.Tree.Casts.Add(new ChainPoison(h));
        foreach (var m in alive) chain.Poison(m);
    }
}

// One mob that carries the poison of a cast.
internal sealed class Poisoned
{
    public Mob Mob = null!;
    public int AgeMs; // since the landing: -TickMs when it landed (the world steps the cast in the tick that made it, so this is 0 at the end of that tick)
    public int Done; // the explosions this mob has made; the next is due at AgeMs = ChainPoison._first + Done * _beat
}

// The poison of one Poison Chain cast. It steps in the world's Casts container (before the mobs move, like the balls that land), and its hits go to the tick's strikes.
internal sealed class ChainPoison : SimComponent
{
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
    private int _done; // the explosions of the whole cast
    private readonly List<Poisoned> _mobs = new();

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
    }

    // The damage % of one explosion of a mob that has made `done` explosions: the base and one bonus for each layer after the first (a mob has 1 layer at first, one more after each explosion, at most z).
    public static int Pct(int pct, int perLayer, int maxLayers, int done) => pct + perLayer * (Math.Min(1 + done, maxLayers) - 1);

    // The one door a mob gets poisoned by (the cast uses it; the spread of A4b will, with a mob it found round a poisoned mob).
    public void Poison(Mob m)
    {
        _mobs.Add(new Poisoned { Mob = m, AgeMs = -MobWorld.TickMs });
        _world.Events.Raise(new ChainPoisonEvent(m.Uid, 1, 0));
    }

    public override void Step(int ms)
    {
        foreach (var p in _mobs.ToList())
        {
            if (p.Mob.Hp <= 0) { Leave(p); continue; } // it died: its poison goes (A4b: it spreads from where it stood)
            p.AgeMs += ms;
            while (p.Done < _perMob && _done < _total && p.Mob.Hp > 0 && p.AgeMs >= _first + p.Done * _beat) Explode(p, 1);
            if (_done >= _total)
            {
                Finish();
                return;
            }
            if (p.Mob.Hp <= 0 || p.AgeMs >= _life) Leave(p);
        }
        if (_mobs.Count == 0) Owner.Dead = true;
    }

    // The explosions are used up: every mob that lives takes the additional explosion, and all the poison goes.
    private void Finish()
    {
        foreach (var p in _mobs.ToList())
        {
            if (p.Mob.Hp > 0) Explode(p, 2);
            Leave(p);
        }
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
        foreach (var hit in _world.ResolveWz(new List<Mob> { p.Mob }, p.Mob.Map, _rng, _build, _blast, _element, _segments, pct, Attacker, null, _casterX, _casterY))
            _world.Strikes.Add((hit, Attacker));
        _world.Events.Raise(new ChainPoisonEvent(p.Mob.Uid, Math.Min(1 + p.Done, _maxLayers), kind));
    }

    private void Leave(Poisoned p)
    {
        _mobs.Remove(p);
        _world.Events.Raise(new ChainPoisonEvent(p.Mob.Uid, 0, 0));
    }

    // The caster left (CancelBalls): the poison goes with no explosion.
    public void Cancel()
    {
        foreach (var p in _mobs.ToList()) Leave(p);
        _world.Tree.Casts.Remove(this);
    }
}
