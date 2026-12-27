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
    private int _spineRigDiskLoads;

    // Reads only the mob and main rig JSONs to build the preload manifest; no
    // Texture2D is created until BossSpinePreloader steps run on the black beat.
    private void BeginBossSpinePreload(int mobId)
    {
        _bossPreload.Cancel();
        if (mobId <= 0) return;
        if (!_mobData.TryGetValue(mobId, out var mob))
        {
            string mobPath = Path.Combine(_assetsDir, "mob", $"{mobId}.json");
            if (!File.Exists(mobPath)) return;
            mob = LoadJson<MobData>(mobPath);
            if (mob.Spine == null)
            {
                // Ordinary mobs load through the normal path, not Boss Spine preload.
                return;
            }
            if (!mob.Spine.Actions.ContainsKey(mob.Spine.Idle))
                throw new InvalidDataException($"mob {mobId} has no {mob.Spine.Idle} action");
            if (!mob.Spine.Actions.ContainsKey("die1"))
                throw new InvalidDataException($"mob {mobId} has no die1 action");
            _mobData[mobId] = mob;
        }
        if (mob.Spine == null) return;

        string mainPath = Path.Combine(_assetsDir, mob.Spine.Rig);
        if (!File.Exists(mainPath))
            throw new InvalidDataException($"mob {mobId}: spine rig '{mob.Spine.Rig}' is missing");
        var mainData = LoadJson<SpineRigData>(mainPath);
        if (mainData.Id.Length == 0) mainData.Id = Path.GetFileName(Path.GetDirectoryName(mainPath)) ?? "";
        var plan = BossSpinePreloadPlan.Build(mob, mainData);
        var steps = new List<(string Label, Action Run)>(plan.Total)
        {
            ($"main {plan.MainRig}", () => LoadBossSpineRig(mobId, mob.Spine, mainData)),
        };
        foreach (string effectRig in plan.EffectRigs)
        {
            string path = effectRig;
            steps.Add(($"effect {path}", () => LoadBossSpineRig(path, $"mob {mobId} effect '{path}'")));
        }
        foreach (int arm in plan.SlamArms)
            steps.Add(($"arm {arm}", () => PreloadSlamArm(arm)));
        if (plan.GroundImages.Count > 0)
            steps.Add(("ground pictures", () => { foreach (string image in plan.GroundImages) LoadTexture(image); }));
        foreach (int id in plan.FightMobs)
            steps.Add(($"mob {id}", () => LoadMob(id)));
        foreach (var (page, look) in plan.FlashKeys)
        {
            int p = page;
            string l = look;
            string lookLabel = l.Length == 0 ? "main" : l;
            steps.Add(($"flash ({p}, {lookLabel})", () => _mobSpines[plan.MainRig].PreloadFlashPage(GraphicsDevice, p, l)));
        }
        _bossPreload.Begin(plan, steps);
    }

    private static readonly int[] GolluxPreloadMobs = { GolluxData.P1JawMob, GolluxData.P2EyesMob, GolluxData.P3JewelMob, GolluxData.VeilstoneHardMob };
    private static readonly string[] GolluxPreloadEffects = { "gollux_bomb_icon", "gollux_bomb_hit", "gollux_reflect", "gollux_hardskin" };

    // True once all four Gollux mob definitions and four status effect sheets are cached in memory (persisted across map switches).
    private bool HasGolluxPreloaded() =>
        GolluxPreloadMobs.All(_mobData.ContainsKey) && GolluxPreloadEffects.All(_effectFrames.ContainsKey);

    // Preloads all three Gollux phases, Veilstone Gamma, boss bars, AreaWarnings, AttackEffects,
    // and gollux_*.json effect sheets during the Heart (863010500) black beat (or Head fallback) so P1->P2 never stalls.
    // Intentionally excludes unused AttackHits.
    private void BeginGolluxPreload()
    {
        _bossPreload.Cancel();
        var steps = new List<(string Label, Action Run)>();
        foreach (int id in GolluxPreloadMobs)
        {
            int mobId = id;
            steps.Add(($"gollux mob {mobId}", () =>
            {
                var data = LoadMob(mobId);
                if (data.Gage)
                    foreach (string path in BossBar.BossBarTextures(data)) LoadTexture(path);
            }
            ));
            steps.Add(($"gollux warnings {mobId}", () =>
            {
                var data = LoadMob(mobId);
                foreach (var w in data.AreaWarnings ?? new())
                    foreach (var f in w.Frames) LoadTexture(f.Image);
            }
            ));
            steps.Add(($"gollux effects {mobId}", () =>
            {
                var data = LoadMob(mobId);
                foreach (var eff in data.AttackEffects ?? new())
                    foreach (var f in eff.Frames) LoadTexture(f.Image);
            }
            ));
        }
        steps.Add(("gollux status effects", () =>
        {
            foreach (string name in GolluxPreloadEffects)
                EffectFrames(name);
        }
        ));
        var plan = new BossSpinePreloadPlan(GolluxData.P1JawMob, "gollux", Array.Empty<string>(), Array.Empty<(int, string)>(), Array.Empty<int>(), Array.Empty<string>(), GolluxPreloadMobs);
        _bossPreload.Begin(plan, steps);
    }

    // One Zakum arm: its mob data and rig, and the rigs of the effects its attacks start (the slam; Arm 5..7 also the clap).
    private void PreloadSlamArm(int arm)
    {
        var spine = LoadMob(arm).Spine!;
        foreach (string name in spine.EffectTriggers.Where(t => t.Event == "effect").Select(t => t.Effect).Distinct())
            LoadBossSpineRig(spine.Effects.First(e => e.Name == name).Rig, $"mob {arm} effect '{name}'");
    }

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
    }
}
