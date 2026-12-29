using MushTown.Shared;

namespace MushTown.Server;

// The drops on the ground: a pickup (the server judges it and tells every client who took what), a player's own drop (the server makes the ground drop from the sender's last State) and the
// drop taken or gone frame. The kill drops themselves are made by the swing and the tick (MobWorld) and go out as events (SendEvents).
public sealed partial class GameServer
{
    // One pickup: the drop must exist on the taker's map within reach. The
    // take carries the loot, so the taker's client claims it and every other
    // client just clears the view. A miss sends nothing (the client retries).
    private void OnPickup(int id, int uid)
    {
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to judge from
            var world = WorldOf(id);
            var d = world.Pickup(uid, p.map, p.x, p.y);
            if (d == null) return;
            world.ApplyPapulatusTimeItem(id, d.Map, d.Id);
            BroadcastDropTake(world, d.Uid, d.Map, id, d.Kind, d.Id, d.Count, d.Amount);
        }
    }

    // One pet's pickup: only a monster drop owned by this player, on the player's map, inside the widest legal box. The client
    // keeps its own interval and pet slots; a miss is silent.
    private void OnPetPickup(int id, int uid, float petX, float petY)
    {
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var p)) return;
            var world = WorldOf(id);
            var d = world.PickupPet(uid, p.map, petX, petY, id);
            if (d == null) return;
            world.ApplyPapulatusTimeItem(id, d.Map, d.Id);
            BroadcastDropTake(world, d.Uid, d.Map, id, d.Kind, d.Id, d.Count, d.Amount);
        }
    }

    // A player drop: the mesos or item leave that client, the server makes the
    // ground drop from the sender's last State and broadcasts it. Only a flagged
    // drop (the player's own bag drop) may feed the altar judge; an unflagged
    // put-back always lands as an ordinary drop.
    private void OnDropItem(int id, int itemId, int count, string tab, byte[]? state, bool sacrifice, long price)
    {
        long amount = tab == "" ? Net.JoinDropAmount(itemId, count) : 0;
        if (tab == "")
        {
            if (amount <= 0) return;
        }
        else if (itemId <= 0 || count <= 0) return;
        lock (_mobLock)
        {
            if (!_mobs.Players.TryGetPos(id, out var p)) return; // no State yet: nothing to drop from
            // The altar eats a flagged sacrifice whole: no ground drop is made and none
            // is broadcast (the sender's client already took the item out of its bag).
            // The fired altar starts the boss fight's wait (T-20261220213446): the body
            // is planted 1 s later (T-20261221213322, shortened T-20261221230603), its spawn and the stage-1
            // BossState riding that tick, like every other spawn.
            var world = WorldOf(id);
            // Defensive guard: medals are destroyed locally on discard and reissued from the Medal book, never dropped on the ground.
            if (sacrifice && tab == "equip" && MedalCollection.IsMedalId(itemId)) return;
            if (sacrifice && tab != "" && world.TryAltarSacrifice(p.map, p.x, p.y, tab, itemId, count))
            {
                world.SummonBossBody(p.map);
                return;
            }
            if (tab == "") world.DropItem(p.map, p.x, p.y, "", DropKind.Mesos, 0, 0, amount);
            else world.DropItem(p.map, p.x, p.y, tab, DropKind.Item, itemId, count, price, state);
            SendEvents(world, DropEvents);
        }
    }

    // One drop gone: claimed (taker + loot) or expired (taker 0, no loot).
    private void BroadcastDropTake(MobWorld world, int uid, int map, int taker, int kind, int id, int count, long amount) =>
        ToWorld(world, Net.Encode(Net.DropTake, w =>
        {
            w.Write(uid);
            w.Write(map);
            w.Write(taker);
            w.Write(kind);
            w.Write(id);
            w.Write(count);
            w.Write(amount);
        }));
}
