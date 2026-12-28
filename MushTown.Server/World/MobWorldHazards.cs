using MushTown.Shared;

namespace MushTown.Server;

// Generic falling obstacle (ObtacleAtom / DebuffEffect) simulation and map
// periodic fixed % HP drain (info/isFixDec, decHPr, decInterval) for CRA-C2+.
public sealed partial class MobWorld
{
    private sealed class HazardInstance
    {
        public int Uid;
        public int Map;
        public byte Kind;
        public string ArtKey = "";
        public float X;
        public float Y;
        public float CurrentY;
        public float StartY;
        public float FallSpeed;
        public int WarnMs;
        public int DamagePct;
        public int FlatDamage;
        public int TickMs;
        public PlayerStatus? Status;
        public int StatusMs;
        public int HitHalfW;
        public int HitHeight;
    }

    private int _nextHazardUid = 1;
    private readonly List<HazardInstance> _hazards = new();
    private readonly Dictionary<(int Map, int Player), int> _fixDecMs = new();

    public int ActiveHazardCount(int map) => _hazards.Count(h => h.Map == map);

    public int SpawnHazard(
        int map,
        byte kind,
        string artKey,
        float x,
        float y,
        float startY = 0,
        float fallSpeed = 420f,
        int warnMs = 0,
        int damagePct = 0,
        PlayerStatus? status = null,
        int statusMs = 0,
        int hitHalfW = 48,
        int hitHeight = 140,
        int flatDamage = 0)
    {
        int uid = _nextHazardUid++;
        var h = new HazardInstance
        {
            Uid = uid,
            Map = map,
            Kind = kind,
            ArtKey = artKey,
            X = x,
            Y = y,
            StartY = startY,
            CurrentY = startY,
            FallSpeed = Math.Max(1f, fallSpeed),
            WarnMs = Math.Max(0, warnMs),
            DamagePct = damagePct,
            FlatDamage = Math.Max(0, flatDamage),
            TickMs = kind == Net.HazardGround ? 0 : 0,
            Status = status,
            StatusMs = statusMs,
            HitHalfW = Math.Max(1, hitHalfW),
            HitHeight = Math.Max(1, hitHeight),
        };
        _hazards.Add(h);
        Events.Raise(new HazardSpawnEvent(
            uid, map, kind, artKey, x, y, startY, h.FallSpeed, h.WarnMs, damagePct,
            status.HasValue ? (int)status.Value : -1, statusMs));
        return uid;
    }

    public void ClearHazards(int map)
    {
        int removed = _hazards.RemoveAll(h => h.Map == map);
        if (removed > 0) Events.Raise(new HazardClearEvent(0, map));
    }

    private void TickHazards(int dtMs, List<(int id, int map, float x, float y)> players)
    {
        if (_hazards.Count == 0 || dtMs <= 0) return;
        for (int i = _hazards.Count - 1; i >= 0; i--)
        {
            var h = _hazards[i];
            if (h.Kind == Net.HazardGround)
            {
                h.WarnMs -= dtMs;
                h.TickMs += dtMs;
                while (h.TickMs >= 1000)
                {
                    h.TickMs -= 1000;
                    ResolveHazardImpact(h, players);
                }
                if (h.WarnMs <= 0)
                {
                    _hazards.RemoveAt(i);
                    Events.Raise(new HazardClearEvent(h.Uid, h.Map));
                }
                continue;
            }
            bool landed = false;
            if (h.Kind == Net.HazardDebuff)
            {
                h.WarnMs -= dtMs;
                landed = h.WarnMs <= 0;
            }
            else
            {
                if (h.WarnMs > 0)
                {
                    h.WarnMs = Math.Max(0, h.WarnMs - dtMs);
                }
                else
                {
                    h.CurrentY += h.FallSpeed * (dtMs / 1000f);
                    landed = h.CurrentY >= h.Y;
                }
            }
            if (!landed) continue;

            ResolveHazardImpact(h, players);
            _hazards.RemoveAt(i);
            Events.Raise(new HazardClearEvent(h.Uid, h.Map));
        }
    }

    private void ResolveHazardImpact(HazardInstance h, List<(int id, int map, float x, float y)> players)
    {
        foreach (var (id, map, px, py) in players)
        {
            if (map != h.Map) continue;
            if (Math.Abs(px - h.X) > h.HitHalfW) continue;
            if (py < h.Y - h.HitHeight || py > h.Y + 14) continue;

            if (h.FlatDamage > 0)
            {
                if (!Players.IsDead(id) && !Players.IsInvincible(id))
                    Events.Raise(new FixedHurtEvent(h.Map, 0, Owner: id, FlatDamage: h.FlatDamage));
                continue;
            }
            if (h.DamagePct > 0 || h.Status is PlayerStatus.Stun or PlayerStatus.Slow or PlayerStatus.Reverse or PlayerStatus.Poison or PlayerStatus.Blind)
            {
                var legacyStatus = h.Status is PlayerStatus.Stun or PlayerStatus.Slow or PlayerStatus.Reverse or PlayerStatus.Poison or PlayerStatus.Blind
                    ? h.Status
                    : null;
                Events.Raise(new FixedHurtEvent(
                    h.Map, h.DamagePct, Owner: id,
                    Stun: h.Status == PlayerStatus.Stun,
                    Status: legacyStatus,
                    StatusMs: h.StatusMs));
            }
            if (h.Status is PlayerStatus.Seal or PlayerStatus.Seduce or PlayerStatus.Petrify)
            {
                byte kind = h.Status switch
                {
                    PlayerStatus.Seal => Net.DebuffSeal,
                    PlayerStatus.Seduce => Net.DebuffSeduce,
                    _ => Net.DebuffPetrify,
                };
                Events.Raise(new PlayerDebuffEvent(h.Map, kind, 0, h.StatusMs, h.X, Owner: id));
            }
        }
    }

    private void TickFixDec(int dtMs, List<(int id, int map, float x, float y)> players)
    {
        if (dtMs <= 0) return;
        var active = new HashSet<(int, int)>();
        foreach (var (id, map, _, _) in players)
        {
            if (Players.IsDead(id) || Players.IsInvincible(id)) continue;
            if (!_maps.IsSpawned(map)) continue;
            var info = _maps[map].Info;
            if (!info.IsFixDec || info.DecHpr <= 0 || info.DecIntervalMs <= 0) continue;
            var key = (map, id);
            active.Add(key);
            int acc = _fixDecMs.GetValueOrDefault(key) + dtMs;
            while (acc >= info.DecIntervalMs)
            {
                acc -= info.DecIntervalMs;
                Events.Raise(new FixedHurtEvent(map, info.DecHpr, Owner: id));
            }
            _fixDecMs[key] = acc;
        }
        if (_fixDecMs.Count > active.Count)
            foreach (var key in _fixDecMs.Keys.Where(k => !active.Contains(k)).ToList())
                _fixDecMs.Remove(key);
    }
}
