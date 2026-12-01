using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Ifrit (212.img 2121005), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/Ifrit.cs.
// Rules (the code below is where each one lives):
//   Cast: the spirit comes up SummonUnit.StartDx behind the caster after WZ createDelay and plays its summoned art (a recast of the caster takes the old one away at once), then follows the caster and
//   attacks by itself until `time` runs out; the client plays die in the last part of that time. The cast's numbers (build, pct, rng) are kept for its attacks. No floor is needed: it flies.
//   Brain (IfritBrain, a component of the summon's object, after LiveSummon): one tick of an Ifrit that is up. It follows its caster (the caster's place in the tick's players; no caster on the map: it holds
//   still), and when it is free and close to its caster it attacks. An attack picks its side (the way it faces if a mob is in its box there, else the other way, else no attack), plays WZ attack1 and judges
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

    public override void Step(int ms)
    {
        if (Owner.Dead) return; // LiveSummon found the time over just before: the summon is gone
        var u = Summon.Unit;
        bool dead = World.Players.IsDead(u.Attacker);
        if (dead != u.Hidden)
        {
            u.Hidden = dead;
            World.Events.Raise(dead ? new SummonEvent(u.Uid, u.Skill, u.Map, u.X, u.Y, 0, 0, true) : Told(u.Map));
        }
        if (u.Hidden) return;
        var (x0, y0, facing0, mode0) = (u.X, u.Y, u.FacingRight, u.Mode);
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
        World.Tree.Casts.Add(new CastWait
        {
            Map = u.Map,
            X = u.X,
            Y = u.Y,
            CasterX = u.X,
            CasterY = u.Y,
            FacingRight = facingRight,
            MsLeft = int.Parse(wz.Info["attackAfter"], CultureInfo.InvariantCulture),
            Rng = Rng,
            Build = Build,
            Wz = wz,
            Element = Element,
            MobCount = (int)wz.Value("mobCount", wz.MaxLevel),
            Segments = (int)wz.Value("attackCount", wz.MaxLevel),
            Pct = Pct,
            Attacker = u.Attacker,
            Dot = MobWorld.MakeDot(wz, Element, Build, Rng, u.Map, u.Attacker, u.X, u.Y),
            Due = World.CastLands,
        });
    }
}
