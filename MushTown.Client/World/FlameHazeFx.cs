using MushTown.Shared;

namespace MushTown.Client;

// Flame Haze's special (WZ 2121011/special): after the ball hits, the mob is wrapped in fire bursts for a while. WZ gives four groups of 16 frames
// (90 ms each) and the timing: the first burst after `start`, then `count` bursts every `interval`, for `duration`; each burst plays its group once and
// fades over `fadeTime`. Which group and where on the mob body is random (the leader's call, 2026-11-29: 位置随机、样式随机). The server knows nothing
// of it: each client makes its own bursts at the ball's landing when the ball arrives (SpawnImpacts), so the positions and styles can differ between peers.
public sealed class FlameHazeFx : Component
{
    // The WZ numbers of this special (ms; count is how many bursts each time). The four groups and their frames come from the skill json.
    private const int StartMs = 1200;
    private const int IntervalMs = 1380;
    private const int Count = 2;
    private const int DurationMs = 10000;
    public const int FadeMs = 540;

    // One burst: which group it plays, where its WZ origin goes (world), and how long it has played.
    public sealed class Burst
    {
        public int Group;
        public float X;
        public float Y;
        public float AgeMs;
    }

    private readonly List<Burst> _bursts = new();
    private WzArt[] _arts = null!;
    private Random _rng = null!;
    private float _ageMs;
    private float _nextMs;
    private float _centerX;
    private float _feetY;
    private float _halfW;
    private int _bodyH;

    public int Actor; // whose cast it is (SkillFx.Actor)
    public IReadOnlyList<Burst> Bursts => _bursts;
    public WzArt GroupArt(int group) => _arts[group];

    // A pooled node comes back clean: the start sets the four groups, the body box and the clock.
    public void Start(WzSkillData wz, float centerX, float feetY, float halfW, int bodyH, Random rng)
    {
        _arts = Enumerable.Range(0, WzSkillData.FlameHazeGroups).Select(g => wz.Art[$"special{g}"]).ToArray();
        _centerX = centerX;
        _feetY = feetY;
        _halfW = halfW;
        _bodyH = bodyH;
        _ageMs = 0;
        _nextMs = StartMs;
        _bursts.Clear();
        _rng = rng;
        Owner.Dead = false;
    }

    public override void Update(float dt)
    {
        float ms = dt * 1000f;
        _ageMs += ms;
        while (_nextMs <= DurationMs && _ageMs >= _nextMs) // the bursts of this time (start, then one interval later each)
        {
            for (int k = 0; k < Count; k++) _bursts.Add(Spawn());
            _nextMs += IntervalMs;
        }
        for (int i = _bursts.Count - 1; i >= 0; i--) // a burst is gone after its frames and the fade
        {
            var b = _bursts[i];
            b.AgeMs += ms;
            if (b.AgeMs >= PlayMs(b.Group) + FadeMs) _bursts.RemoveAt(i);
        }
        if (_ageMs >= DurationMs + PlayMs(0) + FadeMs) Owner.Dead = true; // the last burst is over
    }

    // A random group at a random point of the mob body: x anywhere across the body's width, y from the feet up to the head.
    private Burst Spawn()
    {
        return new Burst
        {
            Group = _rng.Next(WzSkillData.FlameHazeGroups),
            X = _centerX + (_rng.NextSingle() * 2 - 1) * _halfW,
            Y = _feetY - _rng.NextSingle() * _bodyH,
        };
    }

    private int PlayMs(int group) => _arts[group].Delays.Sum();
}
