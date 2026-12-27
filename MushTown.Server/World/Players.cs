using MushTown.Shared;

namespace MushTown.Server;

// Where one player stands (its last State). Placed is false until its first State, and again after it left the map for the cash shop.
public sealed class PlayerPos : Component
{
    public int Id;
    public bool Placed;
    public int Map;
    public float X;
    public float Y;
    public bool Facing;
    public bool Dead; // from the Died message to the Revived one: what follows its owner (Ifrit) hides
    public bool Invincible; // its last State: no Zakum arm takes him
    public bool Prone; // its last State: the hit box is the prone one (CharaBox)
    public int PierreHat; // 0 = none, 1 = red (189), 2 = blue (190); cleared on death
}

// One player's combat numbers (the Build the client sent); none yet means the caller's default.
public sealed class PlayerBuild : Component
{
    public Build? Value;
}

// The players of the world, one child object each (PlayerPos, PlayerBuild), in the order their State first placed them: that order is the order the mobs see them in. They have no step.
// A player that died is dead until it is revived (a dead player keeps its place and its map). A player in the cash shop is away (its object is not Enabled): it has no place, and no attacks, pickups or party invites. Not thread safe: the caller holds the world lock.
public sealed class Players : Component
{
    private PlayerPos? Find(int id)
    {
        foreach (var child in Owner.Children)
        {
            var pos = child.Get<PlayerPos>()!;
            if (pos.Id == id) return pos;
        }
        return null;
    }

    private PlayerPos FindOrAdd(int id)
    {
        var pos = Find(id);
        if (pos != null) return pos;
        var body = new GameObject();
        pos = body.Add(new PlayerPos { Id = id });
        body.Add(new PlayerBuild());
        Owner.AddChild(body);
        return pos;
    }

    public bool TryGetPos(int id, out (int map, float x, float y, bool facing) pos)
    {
        var p = Find(id);
        if (p == null || !p.Placed)
        {
            pos = default;
            return false;
        }
        pos = (p.Map, p.X, p.Y, p.Facing);
        return true;
    }

    // The player stands here now. A player that was not placed before goes to the end of the order.
    public void SetPos(int id, int map, float x, float y, bool facing)
    {
        var p = FindOrAdd(id);
        if (!p.Placed)
        {
            Owner.RemoveChild(p.Owner);
            Owner.AddChild(p.Owner);
        }
        p.Placed = true;
        p.Map = map;
        p.X = x;
        p.Y = y;
        p.Facing = facing;
    }

    // The player has no place any more (the cash shop); false when it had none.
    public bool ClearPos(int id)
    {
        var p = Find(id);
        if (p == null || !p.Placed) return false;
        p.Placed = false;
        return true;
    }

    public void SetAway(int id, bool away) => FindOrAdd(id).Owner.Enabled = !away;

    public bool IsAway(int id) => Find(id) is { } p && !p.Owner.Enabled;

    public void SetDead(int id, bool dead) => FindOrAdd(id).Dead = dead;

    public bool IsDead(int id) => Find(id) is { Dead: true };

    public void SetInvincible(int id, bool invincible) => FindOrAdd(id).Invincible = invincible;

    public bool IsInvincible(int id) => Find(id) is { Invincible: true };

    public void SetProne(int id, bool prone) => FindOrAdd(id).Prone = prone;

    public bool IsProne(int id) => Find(id) is { Prone: true };

    public void SetPierreHat(int id, int hat) => FindOrAdd(id).PierreHat = hat;

    public int GetPierreHat(int id) => Find(id)?.PierreHat ?? BossRules.HatNone;

    public void SetBuild(int id, Build build) => FindOrAdd(id).Owner.Get<PlayerBuild>()!.Value = build;

    public bool TryGetBuild(int id, out Build build)
    {
        var value = Find(id)?.Owner.Get<PlayerBuild>()!.Value;
        build = value ?? default;
        return value != null;
    }

    // The player leaves the game: place, away flag and build all go.
    public void Remove(int id)
    {
        var p = Find(id);
        if (p != null) Owner.RemoveChild(p.Owner);
    }

    // The players that have a place, in order.
    public IEnumerable<(int id, int map, float x, float y, bool facing)> Placed()
    {
        foreach (var child in Owner.Children)
        {
            var p = child.Get<PlayerPos>()!;
            if (p.Placed) yield return (p.Id, p.Map, p.X, p.Y, p.Facing);
        }
    }

    // The same, as the list the mobs take (no facing).
    public List<(int id, int map, float x, float y)> Snapshot()
    {
        var list = new List<(int id, int map, float x, float y)>();
        foreach (var p in Placed()) list.Add((p.id, p.map, p.x, p.y));
        return list;
    }
}
