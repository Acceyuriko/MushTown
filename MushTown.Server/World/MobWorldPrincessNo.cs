using MushTown.Shared;

namespace MushTown.Server;

// Lightweight Princess No fight state for PNO-1 (room loop, 500B spawn, kill/wipe/timeout cleanup).
// Pattern AI (PNO-2), Eight Trigrams (PNO-3), and summons (PNO-4) build on this class.
public sealed class PrincessNoFight
{
    public int Map { get; }
    public int BossUid { get; internal set; }
    public bool Cleared { get; private set; }
    public bool Failed { get; private set; }

    public PrincessNoFight(int map) { Map = map; }

    public bool IsBossUid(int uid) => BossUid != 0 && uid == BossUid;
    internal void Clear() => Cleared = true;
    internal void Fail() => Failed = true;
}

public sealed partial class MobWorld
{
    private readonly Dictionary<int, PrincessNoFight> _pnoFights = new();

    public PrincessNoFight? PrincessNoFightOf(int map) => _pnoFights.GetValueOrDefault(RoomKey(map));

    public bool IsPrincessNoBossAlive => _pnoBossUid != 0 && LiveByUid(_pnoBossUid) != null;

    private void StartPrincessNoFight(int map)
    {
        if (_pnoBossUid != 0 && LiveByUid(_pnoBossUid) != null) return;
        var fight = new PrincessNoFight(map);
        _pnoFights[map] = fight;
        var st = _assets.Mob(PrincessNoData.BossMob);
        var m = Plant(_uids.NextMob(), PrincessNoData.BossMob, map, PrincessNoData.BossStartX, PrincessNoData.BossGroundY, st);
        m.MaxHp = PrincessNoData.BossMaxHp;
        m.Hp = PrincessNoData.BossMaxHp;
        m.Rooted = true;
        m.Harmless = true; // scripted attacks/patterns belong to PNO-2
        m.FacingRight = false;
        _pnoBossUid = m.Uid;
        fight.BossUid = m.Uid;
        AddMob(m);
        FightSpawn(m, facingRight: false, firstAction: "stand");
        Events.Raise(new BossStateEvent(map, PrincessNoData.BossMob, 1));
    }

    private void EndPrincessNoFight(PrincessNoFight f, bool failed)
    {
        ClearHazards(f.Map);
        foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map == PrincessNoData.WaitingMap).ToList())
            _drops.Remove(drop);
        var boss = LiveByUid(f.BossUid);
        if (boss != null)
        {
            boss.Invincible = false;
            RemoveFightMob(boss);
        }
        if (failed) f.Fail();
        else f.Clear();
        _pnoFights.Remove(f.Map);
        _pnoBossUid = 0;
        Events.Raise(new BossStateEvent(f.Map, 0, 0));
        Events.Raise(new BossStateEvent(PrincessNoData.WaitingMap, 0, 0));
    }

    private void RaisePrincessNoRoomState(int battleMap, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(battleMap);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == PrincessNoData.WaitingMap))
            Events.Raise(state with { Map = PrincessNoData.WaitingMap });
    }
}
