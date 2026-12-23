using MushTown.Shared;

namespace MushTown.Client;

// The screen shake (T-20261223111659), a component of the camera node. Any move shakes the screen by calling Trigger.
// Only the picture moves: the world is drawn Offset px lower and comes back (up and down only). Offset is big and small frame by frame under a height that falls in a straight line from Height to 0 in DurationMs.
// Two shakes never add: a new one starts the fall again, and as all shakes are the same size that is the bigger of the two at every moment.
internal sealed class ScreenShake : Component
{
    public const int Height = 15; // px of the 1366x768 picture
    public const float DurationMs = 600;
    private const float FrameMs = 1000f / 60;
    private static readonly float[] Jitter = { 1f, 0.2f, 0.8f, 0.35f, 0.9f, 0.15f, 0.7f, 0.4f }; // the share of the height each frame takes, over and over
    private float _ageMs = DurationMs;

    public int Offset => _ageMs >= DurationMs ? 0 : (int)MathF.Round(Height * (1 - _ageMs / DurationMs) * Jitter[(int)(_ageMs / FrameMs) % Jitter.Length]);

    public void Trigger() => _ageMs = 0;

    public void Stop() => _ageMs = DurationMs; // the pictures are dropped (a map change): a shake that runs ends with them

    public override void Update(float dt) => _ageMs += dt * 1000f;
}
