using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Server;

// The fights: a basic swing (Attack) and a skill cast (Skill) judged from the sender's last State and Build, the events the world raised sent to their audiences (SendEvents, with one order of the types
// for each place that sends), the Elemental Drain layers of each tick, and one judged hit sent to the clients of its world (BroadcastHit). The tick loop itself, and the cancel and drop sends, call SendEvents from their own files.
public sealed partial class GameServer
{
    // What the world raised, sent type by type, each to its audience (a client on another map drops what is not its map's). Each place that sends has its own order of the types (the order its sends had
    // when each type had its own method; the tick sends the most):
    // the tick: a Megiddo Flame that landed makes flames (ball), a hit that landed now may have started Ignite's wall (zone), rolled a meteor of Meteor Shower's passive (meteor), or a Mist Eruption blast may have reset Flame Haze (cooldown); the summons,
    // where Ifrit went and what it does now, the blasts the chain and the fire hits of this tick set off, the kill drops, the stack and DoT changes and the Elemental Drain layers.
    private static readonly Type[] TickEvents =
    {
        typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(SummonEvent), typeof(SummonActEvent), typeof(PoolBlastEvent), typeof(MobWorld.Drop), typeof(MarkEvent),
        typeof(MobDotEvent), typeof(DrainEvent), typeof(ChainPoisonEvent), typeof(ChainCrystalEvent), typeof(BossStateEvent), typeof(BossPlatformsEvent), typeof(MobActionEvent), typeof(MobPowerEvent), typeof(AreaWarningEvent), typeof(GrabEvent), typeof(FixedHurtEvent), typeof(BossLeaveEvent), typeof(GolluxBombEvent), typeof(HazardSpawnEvent), typeof(HazardClearEvent), typeof(PlayerDebuffEvent), typeof(UserEffectEvent), typeof(PnoTrigramEvent), typeof(PapulatusRoomEvent),
    };

    // A skill cast: the ball is thrown (everyone sees it fly, the damage comes on arrival), a ground zone is started (the poison comes from the tick loop), a Mist Eruption cast picked its mists (everyone sees
    // the explosion wind up and show on the attack frame), a skill that hit at once may have rolled a meteor, a cooldown ended, a summon is put down.
    private static readonly Type[] CastEvents =
    {
        typeof(BallEvent), typeof(OrbSpawnEvent), typeof(OrbEvent), typeof(ZoneEvent), typeof(ZoneBlastEvent), typeof(MeteorDropEvent), typeof(CooldownResetEvent), typeof(CooldownCutEvent), typeof(SummonEvent), typeof(PoolBlastEvent), typeof(MarkEvent),
        typeof(MobWorld.Drop), typeof(GolluxBombEvent),
    };

    // A swing: the marks it put on, the drops it made (kill drops land right after the judging that made them, same lock, so the take race starts after every screen could see the drop).
    private static readonly Type[] SwingEvents = { typeof(MarkEvent), typeof(MobWorld.Drop) };

    // A player's things leave the map (it left, died, switched map or went to the cash shop): the zones, summons and pool blasts that came of it.
    private static readonly Type[] CancelEvents = { typeof(ZoneEvent), typeof(SummonEvent), typeof(PoolBlastEvent) };

    private static readonly Type[] DropEvents = { typeof(MobWorld.Drop) };

    // The Attack carries no body: the swing is judged from the sender's last
    // State (its position and facing) and its Build (combat stats; CLI
    // clients never send one, so they swing as beginners). Every mob in
    // reach takes one hit. Judge and broadcast under one lock: two swings
    // landing together must reach every screen in the order they were judged,
    // or HP would jump back up.
    // No swing cooldown on purpose: LAN self-play trusts the client (like movement).
    private void OnAttack(int id)
    {
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to judge from
            if (!_mobs.Players.TryGetBuild(id, out var build)) build = Progression.Beginner;
            if (build.WeaponAtk <= 0) return; // empty hand: the swing was a client bug or a foreign client
            ApplySavedRates();
            var world = WorldOf(id);
            foreach (var h in world.Strike(p.map, p.x, p.y, p.facing, Random.Shared, build, id))
                BroadcastHit(world, h, id);
            SendEvents(world, SwingEvents);
        }
    }

    // A skill cast: damaging actives are judged from the sender's last State
    // and Build like a swing (their hits carry the skill id for hit sparks); a
    // skill that throws a ball (Energy Bolt) only sends the ball here, and the
    // hits come from the tick loop when it arrives;
    // buffs and other non-damage casts move on the caster's own screen, so the
    // server only relays the effect. The caster plays its own effect live
    // and skips this echo. Unknown skill ids mean a foreign client. No
    // MP/cooldown/level checks: LAN self-play trusts the client (the
    // Character data lives client-side; pct arrives cast-ready).
    private void OnSkill(int id, int skill, int pct)
    {
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to judge from
            var world = WorldOf(id);
            bool damage = world.IsDamageSkill(skill); // unknown id throws: a foreign client
            ToWorld(world, Net.Encode(Net.SkillFx, w =>
            {
                w.Write(id);
                w.Write(skill);
                w.Write(p.map);
                w.Write(p.x);
                w.Write(p.y);
                w.Write(p.facing);
                w.Write((byte)(skill == WzSkillData.ElementalAdaptation && pct == Net.BlockPct ? 1 : 0)); // only the shield reports a blocked status this way
                w.Write(pct); // Rope Lift's target height (the others read nothing from it)
            }), id);
            if (!damage)
            {
                // Erda's Will / StatusImmune dispels Gollux P2 reverse bomb on the server (plan C).
                if (SkillRegistry.Default.Find(skill)?.Traits.HasFlag(SkillTraits.StatusImmune) == true)
                {
                    world.ClearGolluxBomb(id, p.map);
                    SendEvents(world, CastEvents);
                }
                return;
            }
            if (!_mobs.Players.TryGetBuild(id, out var build)) build = Progression.Beginner;
            ApplySavedRates();
            foreach (var h in world.SkillStrike(p.map, p.x, p.y, p.facing, Random.Shared, build, skill, pct, id))
                BroadcastHit(world, h, id);
            SendEvents(world, CastEvents);
        }
    }

    // The events a world raised of these types since the last call, each to its audience among that world's players. Call it under the mob lock.
    private void SendEvents(MobWorld world, Type[] order)
    {
        foreach (var type in order)
            foreach (var e in world.Events.Take(type))
            {
                if (e is BossStateEvent state) // each client has its own death count
                {
                    foreach (var kv in _clients)
                        if (kv.Value.World == world) Send(kv.Value, Net.Frame(world.StateFor(state, kv.Key)));
                    continue;
                }
                if (e is BossLeaveEvent leave && leave.TargetMap == GolluxData.RewardMap)
                    IssueRewardTicket(e.Audience, leave.TargetMap);
                if (e is HazardSpawnEvent hs && hs.Kind == Net.HazardOrb && !hs.ArtKey.StartsWith("mobball/", StringComparison.Ordinal))
                    _log($"hazard orb spawn uid={hs.Uid} map={hs.Map} x={hs.X:F0} y={hs.Y:F0} endX={hs.StartY:F0}");
                var frame = Net.Frame(e);
                if (e.Audience == IWorldEvent.Everyone) ToWorld(world, frame);
                else if (_clients.TryGetValue(e.Audience, out var client)) Send(client, frame);
            }
    }

    // Elemental Drain layers: once a tick, each player who has the skill gets the count near him (the caster's own DoT skills on the nearby mobs); the client draws the buff icon and the two stat rows from it.
    // Caller holds _mobLock (players is that tick's snapshot of the players' places). The events go out with the others (TickEvents).
    private void RaiseDrainLayers(MobWorld world, List<(int id, int map, float x, float y)> players)
    {
        foreach (var p in players)
        {
            if (!_mobs.Players.TryGetBuild(p.id, out var build) || build.Passive(ElementalDrain.Max) <= 0) continue;
            world.Events.Raise(new DrainEvent(world.DrainLayers(p.map, p.x, p.y, build.Passive(ElementalDrain.Max), p.id), p.id));
        }
    }

    // One judged hit to every client of its world (basic swings and skills share this wire shape).
    // A killing blow also ticks the attacker's quests (serverside copy) and
    // pushes the bumped counters back to the killer only. The exp in the frame
    // is the attacker's share: a party kill splits it (GameServerParty).
    private void BroadcastHit(MobWorld world, MobWorld.Hit h, int attacker)
    {
        bool kill = h.Settle && h.HpLeft == 0; // the other segments of a cast only show a number: no EXP share, no quest kill
        long exp = kill ? ShareKillExp(h.Exp, attacker, h.Map, world) : h.Exp;
        ToWorld(world, Net.Encode(Net.MobHit, w =>
        {
            w.Write(h.Uid);
            w.Write(h.Map);
            w.Write(h.Damage);
            w.Write(h.HpLeft);
            w.Write(attacker);
            w.Write(exp);
            w.Write(h.Skill);
            w.Write(h.Crit);
            w.Write(h.Settle);
            w.Write(h.MpGain);
            w.Write(h.Dot);
        }));
        if (kill)
            PushQuestKills(attacker, h.Mob);
    }
}
