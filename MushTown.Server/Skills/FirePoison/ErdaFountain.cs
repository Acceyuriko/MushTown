using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Erda Fountain (400001064), the server side. The skill's main class, its export and its shot notes are in
// MushTown.Shared/Skills/FirePoison/ErdaFountain.cs.
// Rules (the code below is where each one lives):
//   Cast: the old fountain of this caster goes and a new one stands on the floor ToxinFrontPx in front of him (no create delay, WZ has none).
//   It lives WZ time 60 s and does not take the summon duration % (WZ notIncBuffDuration=1: the ticket's call). Its numbers are read at
//   the level of the Erda Shower node: the fountain has no node of its own, so the Build is copied with Erda Fountain's LevelKey set to it.
//   Brain (FountainBrain, a component of the summon's object): every WZ attackDelay 2900 ms it plays attack1, holds still for that art and
//   queues one CastWait attackAfter 630 ms later. The box is the WZ summon/attack1/info range round its own place (symmetric: facing does not
//   matter), WZ damage 507+16*x, 4 segments, at most 10 mobs. The first attack is 2900 ms after it comes up (the ticket's call, 未核实).
//   Its hits set off nothing: SkillTraits.NoHitTriggers (the user's call: no Ignite wall, no pool blast, no Meteor Shower passive).
//   A fixed summon: WZ has no move list, so it does not follow its owner; a map change, a death or a recast takes it away (MobWorld).
[ServerSkill(WzSkillData.ErdaFountain)]
internal sealed class ErdaFountainServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var w = c.World;
        var wz = c.Wz;
        int level = c.Build.Passive(WzSkillData.LevelKey(WzSkillData.ErdaShower));
        if (level <= 0) return true; // no Erda Shower node level: a foreign client's cast, nothing is made
        var build = c.Build.WithPassive(WzSkillData.LevelKey(WzSkillData.ErdaFountain), level);
        var footholds = w.Tree.Maps[c.Map].Footholds;
        float x = wz.SummonX(c.X, c.FacingRight);
        var ground = SceneMath.GroundBelow(footholds, (int)x, (int)c.Y);
        if (ground == null) return true; // no floor under the place in front: nothing is made
        int y = SceneMath.FootholdY(ground, (int)x);
        w.RemoveSummonsOf(c.Attacker, wz.SkillId);
        var unit = new SummonUnit
        {
            Uid = w.Tree.Uids.NextSummon(),
            Map = c.Map,
            Attacker = c.Attacker,
            Skill = wz.SkillId,
            X = x,
            Y = y,
            FacingRight = c.FacingRight,
            LifeMs = (int)(wz.Value("time", build) * 1000),
            WaitMs = 0,
        };
        var summon = new LiveSummon { Unit = unit, Wz = wz };
        w.AddSummon(summon, new FountainBrain
        {
            World = w,
            Summon = summon,
            Build = build,
            Rng = c.Rng,
            Element = c.Element,
            Pct = (int)wz.Value("damage", build),
            PeriodMs = (int)wz.Value("attackDelay", build),
            AttackAfterMs = int.Parse(wz.Info["attackAfter"], CultureInfo.InvariantCulture),
            MobCount = SkillBoost.TargetCount(build, wz.SkillId, int.Parse(wz.Info["mobCount"], CultureInfo.InvariantCulture)),
            Segments = int.Parse(wz.Info["attackCount"], CultureInfo.InvariantCulture),
        });
        w.Events.Raise(new SummonEvent(unit.Uid, wz.SkillId, c.Map, unit.X, unit.Y, unit.LifeMs, 0, false, c.Attacker));
        w.Events.Raise(new SummonActEvent(unit.Uid, unit.X, unit.Y, unit.FacingRight, (byte)SummonMode.Stand));
        return true;
    }
}

// The fountain's own clock: it attacks every PeriodMs while it is up. It runs on the summon's object, after SummonUnit (its time) and
// LiveSummon (which ends the summon when the time is over).
internal sealed class FountainBrain : SimComponent
{
    public MobWorld World = null!;
    public LiveSummon Summon = null!;
    public Build Build;
    public Random Rng = null!;
    public AttackElement Element;
    public int Pct;
    public int PeriodMs;
    public int AttackAfterMs;
    public int MobCount;
    public int Segments;

    private int _nextMs = int.MinValue; // the first Step sets it to PeriodMs

    public override void Step(int ms)
    {
        if (Owner.Dead) return; // LiveSummon found the time over just before: the summon is gone
        var u = Summon.Unit;
        if (u.WaitMs > 0) return;
        if (_nextMs == int.MinValue) _nextMs = PeriodMs;
        _nextMs -= ms;
        if (_nextMs > 0) return;
        _nextMs += PeriodMs;
        Attack();
    }

    private void Attack()
    {
        var u = Summon.Unit;
        var wz = Summon.Wz;
        u.Mode = SummonMode.Attack;
        u.BusyMs = wz.Art["attack1"].Delays.Sum();
        World.Events.Raise(new SummonActEvent(u.Uid, u.X, u.Y, u.FacingRight, (byte)SummonMode.Attack));
        World.Tree.Casts.Add(new CastWait
        {
            Map = u.Map,
            X = u.X,
            Y = u.Y,
            CasterX = u.X,
            CasterY = u.Y,
            FacingRight = u.FacingRight,
            MsLeft = AttackAfterMs,
            Rng = Rng,
            Build = Build,
            Wz = wz,
            Element = Element,
            MobCount = MobCount,
            Segments = Segments,
            Pct = Pct,
            Attacker = u.Attacker,
            Due = World.CastLands,
        });
    }
}
