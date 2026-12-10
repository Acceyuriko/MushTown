using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Ifrit (212.img 2121005), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/Ifrit.cs.
// Rules (the code below is where each one lives):
//   Cast: the spirit comes up SummonUnit.StartDx behind the caster after WZ createDelay and plays its summoned art (a recast of the caster takes the old one away at once), then follows the caster and
//   attacks by itself until `time` runs out; the client plays die in the last part of that time. The cast's numbers (build, pct, rng) are kept for its attacks. No floor is needed: it flies.
//   Brain (IfritBrain, a component of the summon's object, after LiveSummon): one tick of an Ifrit that is up. It follows its caster (the caster's place in the tick's players; no caster on the map: it holds
//   still): it flies to the place 70 px across from him on its own side and on the line of his feet (SummonUnit.Follow), so it stands on the ground when he does, and does not hang above it. It follows his y too: when he jumps it flies up after him (Mode Move, so it starts no attack1 then; each change of its y is told as a SummonActEvent) and comes down when he lands.
//   When it is free and close to its caster it attacks. An attack picks its side (the way it faces if a mob is in its box there, else the other way, else no attack), plays WZ attack1 and judges
//   attackAfter ms later (a CastWait, like a skill with no ball) with the box lt..rb of WZ summon/attack1/info/range round the place it attacked from. The interval is the attack1 animation (未核实: WZ has none).
//   A change of place, facing or mode is told to everyone (SummonActEvent). The attack uses the Build and the damage % of the cast as they were then (a snapshot: not updated in the 600 s, like the other
//   summons); Elemental Drain counts the mobs round Ifrit's place. An attack that is queued still lands when its owner dies (kept as it was).
//   Map change: a summon that follows its owner goes with him to another map: the old map is told to take it away (a gone event), and the new one gets it again with the time it has left and the time it has
//   been up (the clients play its look on from there: no new summoned art, the time of the buff bar goes on), standing StartDx behind the owner. It is the same summon with the same Build, damage % and time;
//   only the attack it was making is dropped. The tick does not know which way the owner faces, so it stands behind the owner the way the summon itself faces (未核实; using the owner's facing is not done).
//   Death: while its owner is dead (Players.IsDead: the Died and Revived messages) it is hidden: the clients are told it is gone, it does nothing and attacks nothing, but its time runs on (SummonUnit, LiveSummon). When
//   its owner lives again and the time has not run out, the clients are told it is up again with the time it has left (the same event as a map change brings), and it flies to its owner. An attack that is queued still lands. A summon
//   that stands on the map (the totem) is not hidden: the death takes it away for good (MobWorld.SetDead).
//   Its hits set off nothing: SkillTraits.NoHitTriggers (the user's call, 2026-11-29: no Ignite wall, no pool blast, no Meteor Shower passive). MobWorld.IfritTriggersIgnite turns the Ignite part on (tests).
//   Elemental Fury (T-20261201161935, ElementalFuryServer): its cast puts this brain into a storm (StartFury). The spirit jumps to the caster's place (x and y, at once on the server; the client eases the look there at 12/s, about 0.25 s, and the first volley is at 1560 ms, so the judging is not touched: the box of the volleys is the caster's, mirrored by the way he faces; the reference shows it on the caster, on the ground), turns the way the caster faces, holds still (BusyMs, so it does not follow and does not attack
//   with attack1: one that already started still lands) and plays WZ attack2 (SummonMode.Fury); the volleys come from Step (Storm), each one an attack of the Fury skill from that place. When the volleys are over it plays WZ special (SummonMode.FuryEnd, the
//   last art, 未核实: the role of that list) and is free after it. The volleys are hits of the Fury skill (no NoHitTriggers): they set off Ignite, the pool blasts and the meteor passive, unlike attack1 (the user's call, 2026-12-03). A change of map of the owner or his death ends the storm.
// Shot: see the main class.
[ServerSkill(WzSkillData.Ifrit)]
internal sealed class IfritServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var w = c.World;
        var wz = c.Wz;
        w.RemoveSummonsOf(c.Attacker, wz.SkillId);
        int life = SummonLife.Ms(wz, c.Build), wait = int.Parse(wz.Info["createDelay"], CultureInfo.InvariantCulture);
        var unit = new SummonUnit
        {
            Uid = w.Tree.Uids.NextSummon(),
            Map = c.Map,
            Attacker = c.Attacker,
            Skill = wz.SkillId,
            LifeMs = life,
            WaitMs = wait,
            X = wz.SummonX(c.X, c.FacingRight),
            Y = c.Y,
            FacingRight = c.FacingRight,
            BusyMs = wz.Art["summoned"].Delays.Sum(), // it holds still while the summoned art plays
        };
        var summon = new LiveSummon { Unit = unit, Wz = wz };
        w.AddSummon(summon, new IfritBrain { World = w, Summon = summon, Build = c.Build, Rng = c.Rng, Pct = c.Pct, Element = c.Element });
        w.Events.Raise(new SummonEvent(unit.Uid, wz.SkillId, c.Map, unit.X, unit.Y, life, wait, false, c.Attacker));
        w.Events.Raise(new SummonActEvent(unit.Uid, unit.X, unit.Y, c.FacingRight, (byte)SummonMode.Stand)); // so every client turns it the way the caster faces
        return true;
    }
}

// Ifrit's own state and step: it runs on the summon's object, after SummonUnit (its time) and LiveSummon (which ends the summon when the time is over).
internal sealed class IfritBrain : SimComponent
{
    public MobWorld World = null!;
    public LiveSummon Summon = null!;
    public Build Build;
    public Random Rng = null!;
    public int Pct;
    public AttackElement Element;

    // Elemental Fury's storm (StartFury): the cast it came from (null: no storm), the ms since it started, when the next volley comes, when it ends (ms from its start, the last volley is before it) and the time between two volleys.
    private CastContext? _fury;
    private int _furyAgeMs;
    private int _furyNextMs;
    private int _furyEndMs;
    private int _furyGapMs;

    // The storm starts now: the first volley comes WZ stormAttackAfter later, then one every WZ stormGap (Ifrit's attack2 info x, 150 ms) until the storm is over: y seconds from its start (the lead-in to the first volley is part of
    // it) and t seconds for each Fervent Drain layer the caster has at the cast (the layers of the Elemental Drain count, once Fervent Drain is learned). Ifrit jumps to the caster's place at the cast (x and y, no flight), turns the way the caster faces and holds still for
    // the whole storm; the clients are told (SummonMode.Fury).
    public void StartFury(CastContext c)
    {
        var u = Summon.Unit;
        var wz = c.Wz;
        int layers = c.Build.Passive(FerventDrain.Pct) > 0 ? World.DrainLayers(c.Map, c.X, c.Y, c.Build.Passive(ElementalDrain.Max), c.Attacker) : 0;
        _fury = c;
        _furyAgeMs = 0;
        _furyNextMs = int.Parse(Summon.Wz.Info["stormAttackAfter"], CultureInfo.InvariantCulture);
        _furyEndMs = (int)Math.Round((wz.Value("y", c.Build) + layers * wz.Value("t", c.Build)) * 1000);
        _furyGapMs = int.Parse(Summon.Wz.Info["stormGap"], CultureInfo.InvariantCulture);
        u.X = c.X; // it comes to the caster's place (the reference shows it on the caster, on the ground) and the volleys are judged from there: the box is the caster's
        u.Y = c.Y;
        u.FacingRight = c.FacingRight;
        u.Mode = SummonMode.Fury;
        u.BusyMs = _furyEndMs + Summon.Wz.Art["attack2Special"].Delays.Sum(); // the storm, then its last art (FuryEnd)
        World.Events.Raise(new SummonActEvent(u.Uid, u.X, u.Y, u.FacingRight, (byte)u.Mode));
    }

    // One step of the storm: every volley that came due is made (one attack of the Fury skill from Ifrit's place: its WZ hits on its WZ mobs, in the box lt..rb of the way Ifrit faces).
    private void Storm(int ms)
    {
        var c = _fury!;
        var u = Summon.Unit;
        var wz = c.Wz;
        _furyAgeMs += ms;
        for (; _furyNextMs < _furyEndMs && _furyAgeMs >= _furyNextMs; _furyNextMs += _furyGapMs)
            Swing(wz, c.Build, c.Rng, c.Element, c.Pct, 0, null);
        if (_furyAgeMs < _furyEndMs) return;
        _fury = null;
        u.Mode = SummonMode.FuryEnd;
    }

    public override void Step(int ms)
    {
        if (Owner.Dead) return; // LiveSummon found the time over just before: the summon is gone
        var u = Summon.Unit;
        bool dead = World.Players.IsDead(u.Attacker);
        if (dead != u.Hidden)
        {
            u.Hidden = dead;
            if (dead)
            {
                _fury = null; // the storm is over: it is not shown when it comes back
                u.BusyMs = 0;
                u.Mode = SummonMode.Stand;
            }
            World.Events.Raise(dead ? new SummonEvent(u.Uid, u.Skill, u.Map, u.X, u.Y, 0, 0, true) : Told(u.Map));
        }
        if (u.Hidden) return;
        var (x0, y0, facing0, mode0) = (u.X, u.Y, u.FacingRight, u.Mode);
        if (_fury != null) Storm(ms);
        foreach (var p in World.TickPlayers)
            if (p.id == u.Attacker)
            {
                if (p.map != u.Map) CarryTo(p.map, p.x, p.y); // its owner changed map: it comes along
                else u.Follow(ms, p.x, p.y);
                break;
            }
        if (u.WaitMs <= 0 && u.BusyMs <= 0 && u.Mode != SummonMode.Move) // flying after its caster comes first: it attacks once it is close
        {
            bool Sees(bool right) => World.Lives.Any(m => m.Map == u.Map && Summon.Wz.InBodyRect(m.X - u.X, m.Y - u.Y, m.BodyH, right));
            bool side = Sees(u.FacingRight) ? u.FacingRight : !u.FacingRight;
            if (Sees(side)) Attack(side);
        }
        if (u.X != x0 || u.Y != y0 || u.FacingRight != facing0 || u.Mode != mode0)
            World.Events.Raise(new SummonActEvent(u.Uid, u.X, u.Y, u.FacingRight, (byte)u.Mode));
    }

    private void CarryTo(int map, float x, float y)
    {
        var u = Summon.Unit;
        World.Events.Raise(new SummonEvent(u.Uid, u.Skill, u.Map, u.X, u.Y, 0, 0, true));
        _fury = null;
        u.Map = map;
        u.X = SummonUnit.StartX(x, u.FacingRight);
        u.Y = y;
        u.Mode = SummonMode.Stand;
        u.BusyMs = Math.Max(0, Summon.Wz.Art["summoned"].Delays.Sum() - u.AgeMs); // the rest of the summoned art, if it still plays
        World.Events.Raise(Told(map));
    }

    // The summon as the clients are told of it: up on this map with the time it has left and the time it has been up (they play its look on from there).
    private SummonEvent Told(int map)
    {
        var u = Summon.Unit;
        return new SummonEvent(u.Uid, u.Skill, map, u.X, u.Y, u.MsLeft, u.WaitMs, false, u.Attacker, u.AgeMs);
    }

    private void Attack(bool facingRight)
    {
        var u = Summon.Unit;
        var wz = Summon.Wz;
        u.FacingRight = facingRight;
        u.Mode = SummonMode.Attack;
        u.BusyMs = wz.Art["attack1"].Delays.Sum();
        Swing(wz, Build, Rng, Element, Pct, int.Parse(wz.Info["attackAfter"], CultureInfo.InvariantCulture), MobWorld.MakeDot(wz, Element, Build, Rng, u.Map, u.Attacker, u.X, u.Y));
    }

    // One attack of Ifrit from its place, judged msLeft ms from now (a CastWait of the world): attack1 (its own Build, its DoT) and each volley of the storm (the Fury skill's, no DoT). The mobs and hits are the WZ numbers of wz at the level of the build.
    private void Swing(WzSkillData wz, Build build, Random rng, AttackElement element, int pct, int msLeft, Dot? dot)
    {
        var u = Summon.Unit;
        World.Tree.Casts.Add(new CastWait
        {
            Map = u.Map,
            X = u.X,
            Y = u.Y,
            CasterX = u.X,
            CasterY = u.Y,
            FacingRight = u.FacingRight,
            MsLeft = msLeft,
            Rng = rng,
            Build = build,
            Wz = wz,
            Element = element,
            MobCount = SkillBoost.TargetCount(build, wz.SkillId, (int)wz.Value("mobCount", wz.LevelIn(build))),
            Segments = (int)wz.Value("attackCount", wz.LevelIn(build)),
            Pct = pct,
            Attacker = u.Attacker,
            Dot = dot,
            Due = World.CastLands,
        });
    }
}
