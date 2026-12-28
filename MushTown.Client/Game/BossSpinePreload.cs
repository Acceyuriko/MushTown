using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Preload manifest for one Spine boss: the main rig (loads all its atlas +
// phase pages), its unique spine_effect sub rigs and the HitBlendEffect flash
// pages referenced by its hit slots across all looks, all read from the mob data.
// For Zakum also the eight arms with the effects of their slam and clap (an arm's
// first one would stall ~85 ms): the arms are not in the body's data, so their mob ids are
// written here (body + 1..8). And the pictures the boss's attacks show on the ground (MobData.AreaWarnings), all in one step.
// And the art of the mobs his fight plants: the summons, the flame and its remnant, the wall, the petrified arms. All of the summons and petrified arms
// arrive in the one frame the first charge starts, which stalled ~150 ms (T-20261224152013).
internal sealed record BossSpinePreloadPlan(
    int MobId,
    string MainRig,
    IReadOnlyList<string> EffectRigs,
    IReadOnlyList<(int Page, string Look)> FlashKeys,
    IReadOnlyList<int> SlamArms,
    IReadOnlyList<string> GroundImages,
    IReadOnlyList<int> FightMobs)
{
    internal int Total => 1 + EffectRigs.Count + SlamArms.Count + FlashKeys.Count + (GroundImages.Count > 0 ? 1 : 0) + FightMobs.Count;

    internal static BossSpinePreloadPlan Build(MobData mob, SpineRigData mainRig)
    {
        if (mob.Spine == null)
            throw new InvalidDataException($"mob {mob.MobId} is not a Spine mob");
        var effects = mob.Spine.Effects
            .Select(e => e.Rig)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var flashes = BossSpineRig.FlashKeys(mainRig, mob.Spine.HitBlend, mob.Spine.Looks);
        var arms = mob.MobId == MushTownGame.ZakumBodyMob ? Enumerable.Range(MushTownGame.ZakumBodyMob + 1, 8).ToArray() : Array.Empty<int>();
        var ground = (mob.AreaWarnings ?? new()).SelectMany(w => w.Frames).Select(f => f.Image).ToList();
        var planted = mob.MobId == MushTownGame.ZakumBodyMob
            ? Enumerable.Range(8800111, 8).Append(8800120).Concat(Enumerable.Range(8800130, 8)).ToArray()
            : Array.Empty<int>();
        return new BossSpinePreloadPlan(mob.MobId, mob.Spine.Rig, effects, flashes, arms, ground, planted);
    }
}

// Synchronous, one-step-per-frame preloader shown on the Boss room black beat.
// Once the last step finishes, Progress stays at 100% for one frame before
// Active clears so the player sees the completed bar.
internal sealed class BossSpinePreloader : Component
{
    private readonly List<(string Label, Action Run)> _steps = new();
    private long _startedAt;

    internal BossSpinePreloadPlan? Plan { get; private set; }
    internal int Done { get; private set; }
    internal int Total => _steps.Count;
    internal bool Active { get; private set; }
    internal float Progress => Total <= 0 ? 1f : Math.Min(1f, (float)Done / Total);
    internal string LastLabel { get; private set; } = "";

    internal void Begin(BossSpinePreloadPlan plan, IReadOnlyList<(string Label, Action Run)> steps)
    {
        _steps.Clear();
        _steps.AddRange(steps);
        Plan = plan;
        Done = 0;
        LastLabel = "";
        Active = _steps.Count > 0;
        _startedAt = Stopwatch.GetTimestamp();
        if (Active)
            Console.WriteLine($"boss preload {plan.MobId}: {Total} steps (main + {plan.EffectRigs.Count} effects + {plan.SlamArms.Count} arms + {plan.FlashKeys.Count} flash pages; {plan.GroundImages.Count} ground pictures; {plan.FightMobs.Count} fight mobs)");
    }

    // Runs one step per call. When the final step completes, Active stays true
    // for this frame so 100% draws; the following call clears Active.
    internal bool Step()
    {
        if (!Active) return false;
        if (Done >= _steps.Count)
        {
            Cancel();
            return false;
        }
        var (label, run) = _steps[Done];
        run();
        Done++;
        LastLabel = label;
        Console.WriteLine($"boss preload {Plan!.MobId}: {Done}/{Total} {label}");
        if (Done == Total)
            Console.WriteLine($"boss preload {Plan.MobId}: done in {Stopwatch.GetElapsedTime(_startedAt).TotalMilliseconds:F0} ms");
        return true;
    }

    // Used by --shot to stop at an exact step count (0..Total) while keeping
    // the black screen visible for the screenshot.
    internal void Advance(int count)
    {
        int target = Math.Clamp(count, 0, Total);
        while (Done < target && Active) Step();
    }

    internal void Cancel()
    {
        _steps.Clear();
        Plan = null;
        Done = 0;
        LastLabel = "";
        Active = false;
    }
}

public partial class MushTownGame
{
    private readonly BossSpinePreloader _bossPreload = new();
    private bool _preloadSteppedThisDraw;
    private int _spineRigDiskLoads;

    // Reuses MenuLoading's pixel-bar style (WZ has no Boss Spine preload bar art).
    private void DrawBossLoading()
    {
        GraphicsDevice.Clear(Color.Black);
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        int w = BossLoadingLayout.BarW, h = BossLoadingLayout.BarH;
        int x = (GameWidth - w) / 2, y = BossLoadingLayout.BarY, b = BossLoadingLayout.Border;
        float progress = _bossPreload.Progress;
        _spriteBatch.Draw(_pixel, new Rectangle(x - b, y - b, w + b * 2, h + b * 2), new Color(0, 0, 0, 170));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, w, h), new Color(60, 60, 72));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, (int)(w * progress), h), new Color(120, 200, 120));
        var text = _ui.Get($"Loading... {(int)Math.Round(progress * 100)}%");
        _spriteBatch.Draw(text, new Vector2((GameWidth - text.Width) / 2, y - text.Height - BossLoadingLayout.TextGap), Color.White);
        _spriteBatch.End();
        _preloadSteppedThisDraw = false;
    }
}
