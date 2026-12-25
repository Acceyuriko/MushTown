using MushTown.Shared;

namespace MushTown.Client;

// Component driving equipment info/effect (Effect/CharacterEff.img/*) particles for the local player or a remote peer.
// Spawns particles on interval while alive (and moving when GenOnMove is set), drifts by (dx, dy) over delay ms,
// and cleans up on unequip, death, map switch, or cash shop transition.
public sealed class MoveEffectFx : Component
{
    private sealed class Emitter
    {
        public int ItemId;
        public MoveEffectDef Def = null!;
        public float SpawnAccMs;
    }

    private struct Particle
    {
        public int ItemId;
        public MoveEffectGroup Group;
        public float BaseX;
        public float BaseY;
        public bool Follow;
        public bool FacingRight;
        public int Dx;
        public int Dy;
        public float AgeMs;
        public float DelayMs;
        public int Z;
    }

    private readonly List<Emitter> _emitters = new();
    private readonly List<Particle> _particles = new();
    private readonly Random _rng;
    private float _feetX;
    private float _feetY;
    private bool _facingRight;
    private bool _moving;
    private bool _alive;

    public MoveEffectFx(int seed = 1062114) => _rng = new Random(seed);

    public int ParticleCount => _particles.Count;
    public int EmitterCount => _emitters.Count;

    public void Sync(IReadOnlyList<(int ItemId, MoveEffectDef Def)> active, bool moving, float feetX, float feetY, bool facingRight, bool alive)
    {
        _feetX = feetX;
        _feetY = feetY;
        _facingRight = facingRight;
        _moving = moving;
        _alive = alive;

        if (!alive)
        {
            Clear();
            return;
        }

        bool same = _emitters.Count == active.Count;
        if (same)
            for (int i = 0; i < active.Count; i++)
                if (_emitters[i].ItemId != active[i].ItemId || !ReferenceEquals(_emitters[i].Def, active[i].Def))
                {
                    same = false;
                    break;
                }
        if (same) return;

        var keep = new HashSet<int>(active.Select(a => a.ItemId));
        _particles.RemoveAll(p => !keep.Contains(p.ItemId));
        var oldById = _emitters.ToDictionary(e => e.ItemId);
        _emitters.Clear();
        foreach (var (itemId, def) in active)
        {
            if (def.Groups.Count == 0) continue;
            if (oldById.TryGetValue(itemId, out var prev) && ReferenceEquals(prev.Def, def))
                _emitters.Add(prev);
            else
                _emitters.Add(new Emitter { ItemId = itemId, Def = def });
        }
    }

    public override void Update(float dt)
    {
        float dtMs = dt * 1000f;
        if (dtMs <= 0f) return;

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.AgeMs += dtMs;
            if (p.AgeMs >= p.DelayMs) _particles.RemoveAt(i);
            else _particles[i] = p;
        }

        for (int i = 0; i < _emitters.Count; i++)
        {
            var e = _emitters[i];
            if (!_alive || (e.Def.GenOnMove && !_moving))
            {
                e.SpawnAccMs = 0f;
                continue;
            }
            int interval = Math.Max(16, e.Def.Interval);
            e.SpawnAccMs += dtMs;
            while (e.SpawnAccMs >= interval)
            {
                e.SpawnAccMs -= interval;
                Spawn(e);
            }
        }
    }

    public void Clear()
    {
        _particles.Clear();
        foreach (var e in _emitters) e.SpawnAccMs = 0f;
    }

    public void Draw(bool front, Action<string, int, int, int, int, bool, byte> drawFrame)
    {
        foreach (var p in _particles)
        {
            if ((p.Z >= 0) != front) continue;
            if (p.Group.Frames.Count == 0) continue;
            float lifeT = Math.Clamp(p.AgeMs / p.DelayMs, 0f, 1f);
            float x = (p.Follow ? _feetX : 0f) + p.BaseX + p.Dx * lifeT;
            float y = (p.Follow ? _feetY : 0f) + p.BaseY + p.Dy * lifeT;
            var (frame, frameT) = FrameAt(p.Group, p.AgeMs);
            byte alpha = frame.A0 == frame.A1
                ? (byte)frame.A0
                : (byte)Math.Clamp((int)MathF.Round(frame.A0 + (frame.A1 - frame.A0) * frameT), 0, 255);
            drawFrame(frame.Image, (int)MathF.Round(x), (int)MathF.Round(y), frame.Ox, frame.Oy, p.FacingRight, alpha);
        }
    }

    private void Spawn(Emitter e)
    {
        var d = e.Def;
        var group = d.Groups[_rng.Next(d.Groups.Count)];
        if (group.Frames.Count == 0) return;
        int minX = Math.Min(d.Left, d.Right), maxX = Math.Max(d.Left, d.Right);
        int minY = Math.Min(d.Top, d.Bottom), maxY = Math.Max(d.Top, d.Bottom);
        int rx = _rng.Next(minX, maxX + 1);
        int ry = _rng.Next(minY, maxY + 1);
        int sign = _facingRight ? -1 : 1;
        _particles.Add(new Particle
        {
            ItemId = e.ItemId,
            Group = group,
            BaseX = d.Follow ? rx * sign : _feetX + rx * sign,
            BaseY = d.Follow ? ry : _feetY + ry,
            Follow = d.Follow,
            FacingRight = _facingRight,
            Dx = d.Dx * sign,
            Dy = d.Dy,
            AgeMs = 0f,
            DelayMs = Math.Max(1, d.Delay),
            Z = d.Z,
        });
    }

    private static (MoveEffectFrame Frame, float Progress) FrameAt(MoveEffectGroup group, float ageMs)
    {
        int total = 0;
        foreach (var f in group.Frames) total += Math.Max(1, f.Delay);
        float t = total > 0 ? ageMs % total : 0f;
        foreach (var f in group.Frames)
        {
            int d = Math.Max(1, f.Delay);
            if (t < d) return (f, t / d);
            t -= d;
        }
        return (group.Frames[^1], 1f);
    }
}
