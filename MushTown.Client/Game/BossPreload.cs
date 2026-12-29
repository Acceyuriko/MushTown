using MushTown.Shared;

namespace MushTown.Client;

// Declarative preload manifest for one Boss fight. Maps that belong to the same fight
// (Gollux heart/head, Von Bon arena/realm, Cygnus battle/banish) share one manifest so
// switching to the sub-map never triggers a second loading screen.
internal sealed record BossPreloadManifest(
    string Key,
    int[] Maps,
    int[] MobIds,
    string[] EffectSheets,
    string[] DebuffEffects,
    string[] AtomEffects
);

// Single registry of every implemented Boss's preload manifest.
// Adding a new Boss requires registering it here (enforced by BossPreloadCoverageTests).
internal static class BossPreloadCatalog
{
    internal static readonly BossPreloadManifest Zakum = new(
        Key: "zakum",
        Maps: new[] { 280030000 },
        MobIds: new[]
        {
            8800102,
            8800103, 8800104, 8800105, 8800106, 8800107, 8800108, 8800109, 8800110,
            8800111, 8800112, 8800113, 8800114, 8800115, 8800116, 8800117, 8800118,
            8800120,
            8800130, 8800131, 8800132, 8800133, 8800134, 8800135, 8800136, 8800137,
        },
        EffectSheets: new[] { "powerup", "powerupicon", "explosionhit" },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest Gollux = new(
        Key: "gollux",
        Maps: new[] { GolluxData.HeartMap, GolluxData.HeadMap },
        MobIds: new[]
        {
            GolluxData.P1JawMob, GolluxData.P2EyesMob, GolluxData.P3JewelMob,
            9390620, 9390621, 9390622, GolluxData.VeilstoneHardMob, GolluxData.RewardHeartMob,
        },
        EffectSheets: new[] { "gollux_bomb_icon", "gollux_bomb_hit", "gollux_reflect", "gollux_hardskin" },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest Pierre = new(
        Key: "pierre",
        Maps: new[] { CraData.PierreMap },
        MobIds: new[] { CraData.PierrePurpleMob, CraData.PierreRedMob, CraData.PierreBlueMob, CraData.PierreChestMob },
        EffectSheets: new[]
        {
            "pierre_fire", "hat_red", "hat_blue",
            "burn_0", "burn_1", "burn_2",
            "petrify", "petrify_key_l", "petrify_key_r",
            "seal", "seduce",
        },
        DebuffEffects: new[] { "debuff_cap" },
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest VonBon = new(
        Key: "vonbon",
        Maps: new[] { CraData.VonBonMap, CraData.VonBonRealmMap },
        MobIds: new[] { CraData.VonBonBossMob, CraData.VonBonSoulMob },
        EffectSheets: new[]
        {
            "vonbon_ball", "vonbon_shadow", "vonbon_collapse",
            "vonbon_crack_minus", "vonbon_crack_plus",
        },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: new[] { "atom_22", "atom_23", "atom_24" }
    );

    internal static readonly BossPreloadManifest Queen = new(
        Key: "queen",
        Maps: new[] { CraData.QueenMap },
        MobIds: new[]
        {
            CraData.QueenSmileMob, CraData.QueenJoyMob, CraData.QueenWrathMob,
            CraData.QueenHeartMob, CraData.QueenMirrorMob, CraData.QueenChestMob,
        },
        EffectSheets: new[] { "queen_blackhole", "burn_0", "burn_1", "burn_2", "seduce", "seal" },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest Vellum = new(
        Key: "vellum",
        Maps: new[] { CraData.VellumMap },
        MobIds: new[] { CraData.VellumBossMob, CraData.VellumTailMob },
        EffectSheets: new[] { "vellum_poison" },
        DebuffEffects: new[] { "debuff_stone" },
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest Cygnus = new(
        Key: "cygnus",
        Maps: new[] { CygnusData.BattleMap, CygnusData.BanishMap },
        MobIds: CygnusData.MobIds,
        EffectSheets: new[]
        {
            "cygnus_ball", "cygnus_fire", "cygnus_tornado", "cygnus_zombie",
            "cygnus_pig_stand", "cygnus_pig_walk", "cygnus_pig_jump",
            "cygnus_shield", "gollux_reflect",
        },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest PrincessNo = new(
        Key: "pno",
        Maps: new[] { PrincessNoData.BattleMap },
        MobIds: PrincessNoData.MobIds,
        EffectSheets: PrincessNoData.PatternEffectSheets,
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest ChaosPinkBean = new(
        Key: "cpb",
        Maps: new[] { PinkBeanData.BattleMap, PinkBeanData.BanishMap },
        MobIds: PinkBeanData.MobIds,
        EffectSheets: new[] { "vellum_poison", "gollux_reflect" },
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: Array.Empty<string>()
    );

    internal static readonly BossPreloadManifest ChaosPapulatus = new(
        Key: "cpap",
        Maps: new[] { PapulatusData.BattleMap },
        MobIds: PapulatusData.MobIds,
        EffectSheets: Array.Empty<string>(),
        DebuffEffects: Array.Empty<string>(),
        AtomEffects: new[] { "atom_60", "atom_61" }
    );

    internal static readonly BossPreloadManifest[] All =
    {
        Zakum, Gollux, Pierre, VonBon, Queen, Vellum, Cygnus, PrincessNo, ChaosPinkBean, ChaosPapulatus,
    };

    internal static BossPreloadManifest? ForMap(int mapId)
    {
        foreach (var m in All)
            if (Array.IndexOf(m.Maps, mapId) >= 0) return m;
        return null;
    }
}

public partial class MushTownGame
{
    // True once every mob (plus any live Spine rig since ClearBossSpineRigs frees them on exit),
    // effect sheet, debuff effect, and atom effect in the manifest is resident in memory.
    private bool HasBossPreloaded(BossPreloadManifest manifest)
    {
        foreach (int id in manifest.MobIds)
        {
            if (!_mobData.TryGetValue(id, out var data)) return false;
            if (data.Spine != null && !_mobSpines.ContainsKey(data.Spine.Rig)) return false;
        }
        foreach (string key in manifest.EffectSheets)
            if (!_effectSheetCache.ContainsKey(key)) return false;
        foreach (string key in manifest.DebuffEffects)
            if (!_debuffArt.ContainsKey(key)) return false;
        foreach (string key in manifest.AtomEffects)
            if (!_atomArt.ContainsKey(key)) return false;
        return true;
    }

    // Generic step-by-step preloader for any BossPreloadManifest. Reads only JSONs upfront
    // to build the plan; no Texture2D or Spine rig is loaded until each black-beat frame runs.
    private void BeginBossPreload(BossPreloadManifest manifest)
    {
        _bossPreload.Cancel();
        var steps = new List<(string Label, Action Run)>();
        var effectRigs = new List<string>();
        var flashKeys = new List<(int Page, string Look)>();
        var armIds = new List<int>();
        var groundImages = new List<string>();
        var fightMobIds = new List<int>();
        int primaryMobId = manifest.MobIds.Length > 0 ? manifest.MobIds[0] : 0;
        string mainRigPath = manifest.Key;

        for (int i = 0; i < manifest.MobIds.Length; i++)
        {
            int mobId = manifest.MobIds[i];
            bool isPrimary = i == 0;
            string mobPath = Path.Combine(_assetsDir, "mob", $"{mobId}.json");
            if (!File.Exists(mobPath))
                throw new InvalidDataException($"boss preload '{manifest.Key}': missing mob json '{mobPath}'");
            var mob = _mobData.TryGetValue(mobId, out var cached) ? cached : LoadJson<MobData>(mobPath);

            if (mob.Spine != null && isPrimary)
            {
                if (!mob.Spine.Actions.ContainsKey(mob.Spine.Idle))
                    throw new InvalidDataException($"mob {mobId} has no {mob.Spine.Idle} action");
                if (!mob.Spine.Actions.ContainsKey("die1"))
                    throw new InvalidDataException($"mob {mobId} has no die1 action");

                string rigPath = Path.Combine(_assetsDir, mob.Spine.Rig);
                if (!File.Exists(rigPath))
                    throw new InvalidDataException($"mob {mobId}: spine rig '{mob.Spine.Rig}' is missing");
                var mainData = LoadJson<SpineRigData>(rigPath);
                if (mainData.Id.Length == 0) mainData.Id = Path.GetFileName(Path.GetDirectoryName(rigPath)) ?? "";
                mainRigPath = mob.Spine.Rig;

                steps.Add(($"main {mob.Spine.Rig}", () =>
                {
                    _mobData[mobId] = mob;
                    LoadBossSpineRig(mobId, mob.Spine, mainData);
                    if (mob.Gage)
                        foreach (string path in BossBar.BossBarTextures(mob)) LoadTexture(path);
                }
                ));

                foreach (string er in mob.Spine.Effects.Select(e => e.Rig).Distinct(StringComparer.Ordinal))
                {
                    string path = er;
                    effectRigs.Add(path);
                    steps.Add(($"effect {path}", () => LoadBossSpineRig(path, $"mob {mobId} effect '{path}'")));
                }

                // Queue warnings/effects/flashes after sub-mobs to preserve familiar progress ordering.
                if (mob.AreaWarnings is { Count: > 0 } warnList)
                    groundImages.AddRange(warnList.SelectMany(w => w.Frames).Select(f => f.Image));
                if (mob.AttackEffects is { Count: > 0 } atkFxList)
                {
                    var imgs = atkFxList.SelectMany(e => e.Frames).Select(f => f.Image).ToList();
                    if (imgs.Count > 0)
                        steps.Add(($"effects {mobId}", () => { foreach (string img in imgs) LoadTexture(img); }));
                }
                flashKeys.AddRange(BossSpineRig.FlashKeys(mainData, mob.Spine.HitBlend, mob.Spine.Looks));
            }
            else if (mob.Spine != null)
            {
                armIds.Add(mobId);
                steps.Add(($"mob {mobId}", () => PreloadSpineSubMob(mobId)));
            }
            else
            {
                fightMobIds.Add(mobId);
                steps.Add(($"mob {mobId}", () =>
                {
                    var data = LoadMob(mobId);
                    if (data.Gage)
                        foreach (string path in BossBar.BossBarTextures(data)) LoadTexture(path);
                }
                ));
                if (mob.AreaWarnings is { Count: > 0 })
                {
                    steps.Add(($"warnings {mobId}", () =>
                    {
                        var data = LoadMob(mobId);
                        foreach (var w in data.AreaWarnings ?? new())
                            foreach (var f in w.Frames) LoadTexture(f.Image);
                    }
                    ));
                }
                if (mob.AttackEffects is { Count: > 0 })
                {
                    steps.Add(($"effects {mobId}", () =>
                    {
                        var data = LoadMob(mobId);
                        foreach (var eff in data.AttackEffects ?? new())
                            foreach (var f in eff.Frames) LoadTexture(f.Image);
                    }
                    ));
                }
            }
        }

        if (groundImages.Count > 0)
        {
            var imgs = groundImages.ToArray();
            steps.Add(("ground pictures", () => { foreach (string image in imgs) LoadTexture(image); }));
        }
        foreach (var (page, look) in flashKeys)
        {
            int p = page;
            string l = look;
            string rigKey = mainRigPath;
            string lookLabel = l.Length == 0 ? "main" : l;
            steps.Add(($"flash ({p}, {lookLabel})", () => _mobSpines[rigKey].PreloadFlashPage(GraphicsDevice, p, l)));
        }
        if (manifest.EffectSheets.Length > 0)
        {
            var keys = manifest.EffectSheets;
            steps.Add(($"{manifest.Key} effect sheets", () => { foreach (string key in keys) LoadEffectSheet(key); }));
        }
        if (manifest.DebuffEffects.Length > 0)
        {
            var keys = manifest.DebuffEffects;
            steps.Add(($"{manifest.Key} debuff effects", () => { foreach (string key in keys) LoadDebuffArt(key); }));
        }
        if (manifest.AtomEffects.Length > 0)
        {
            var keys = manifest.AtomEffects;
            steps.Add(($"{manifest.Key} atom effects", () => { foreach (string key in keys) LoadAtomArt(key); }));
        }
        if (manifest.Key == "pno")
        {
            steps.Add(("pno trigrams", () => LoadPrincessNoTrigrams()));
            steps.Add(("pno goldfish ball", () => LoadEffectSheet(PrincessNoData.GoldfishBallArt)));
        }

        var plan = new BossSpinePreloadPlan(primaryMobId, mainRigPath, effectRigs, flashKeys, armIds, groundImages, fightMobIds);
        _bossPreload.Begin(plan, steps);
    }

    // Loads a non-primary Spine mob (such as a Zakum arm) along with the effect rigs its attacks trigger.
    private void PreloadSpineSubMob(int mobId)
    {
        var data = LoadMob(mobId);
        if (data.Gage)
            foreach (string path in BossBar.BossBarTextures(data)) LoadTexture(path);
        var spine = data.Spine!;
        foreach (string name in spine.EffectTriggers.Where(t => t.Event == "effect").Select(t => t.Effect).Distinct())
            LoadBossSpineRig(spine.Effects.First(e => e.Name == name).Rig, $"mob {mobId} effect '{name}'");
    }
}
