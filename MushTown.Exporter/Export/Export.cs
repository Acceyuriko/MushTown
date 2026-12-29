using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Writes assets/ from the local MapleStory client data:
//   assets/maps/{id}.json + tiles/back/obj png files
//   assets/chara/body/{action}.json + {action}_s1..s5.json + part png files
//   assets/ui/*.png (login/server/chars/job/setup art, normal states only)
// Usage: export [DataDir] [OutDir]
public static partial class Export
{
    // Dev helper: bake one action with a chosen hair into outDir (hair picker).
    internal static bool BakeCharacter(WzRoot baseRoot, WzRoot chara, string outDir, string action, string hairImg) =>
        ExportCharacter(baseRoot, chara, outDir, action, hair: hairImg);

    // The two Medals of Honor only (T-20261210111044): assets/item/2431174.json, 2433103.json + icons.
    public static bool RunMedals(string outDir) =>
        ExportHonorMedals(WzRoot.LoadCategory(ExporterPaths.DataDir, "Item"), WzRoot.LoadCategory(ExporterPaths.DataDir, "String"), outDir);

    // Medal equips (medalTag + imdR) and UI/NameTag.img/medal/* 3-slice plates (T-20261227160004).
    public static bool RunMedalTags(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var saved = new HashSet<string>();
        var equips = ReadEquips(chara, str, baseRoot, effect, new HashSet<int>(MedalEquipIds));
        if (equips == null || !WriteEquips(equips, chara, outDir, saved)) return false;
        return ExportMedalTags(ui, equips.Select(e => e.Data.MedalTag), outDir)
            && ExportMedalUi(ui, outDir);
    }

    // Official Medal/Title collection book UI only (T-20261227160005).
    public static bool RunMedalUi(string outDir) =>
        ExportMedalUi(WzRoot.LoadCategory(ExporterPaths.DataDir, "UI"), outDir);

    // Chaos Root Abyss data & art only (C1): lobby 105200000, 5 battle/realm maps
    // (105200510/520/610/710/810), 14 mobs (reading finalmaxHP + attack chains/balls/warnings),
    // 3 reactors (1058017/19/21), Bgm29 + Mob SFX, MobSkills, and bossenter_mob_4..7.png.
    public static bool RunCra(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in CraData.AllMaps)
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        if (!VerifyLinks(maps)) return false;
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        if (!SoundExport.ExportMobSounds(baseRoot, CraMobIds, outDir, "Bgm29/banbantime")) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in CraMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        return ExportMobSkills(baseRoot, ZakumSpineIds.Concat(ZakumMobIds).Concat(GolluxMobIds).Concat(CraMobIds), outDir)
            && ExportCraEffects(baseRoot, outDir, saved)
            && ExportCraItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportBossUi(ui, etc, str, outDir);
    }

    // Cygnus Normal data & art only (CYG-1): lobby 271040000, battle 271040100, banish 271040300,
    // 17 mobs (8850011 63B HP ignoring dirty revive=8840006, 8850010, 8850000..009, 8610023..027),
    // BGM (Bgm25/knightsStronghold, Bgm25/CygnusGarden), Mob SFX, MobSkills, Set 26 Dragon Tail Mage gear + pieces, bossenter_mob_12.png.
    public static bool RunCygnus(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in CygnusData.AllMaps)
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        if (!VerifyLinks(maps)) return false;
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        if (!SoundExport.ExportMobSounds(baseRoot, CygnusMobIds, outDir, "Bgm25/CygnusGarden")) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in CygnusMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        foreach (int mobId in PinkBeanMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        return ExportMobSkills(baseRoot, ZakumSpineIds.Concat(ZakumMobIds).Concat(GolluxMobIds).Concat(CraMobIds).Concat(CygnusMobIds), outDir)
            && ExportCygnusEffects(baseRoot, outDir, saved)
            && ExportCygnusItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportBossUi(ui, etc, str, outDir);
    }

    // Princess No Normal data & art only (PNO-1): plaza 811000999, waiting room 811002000,
    // 5th floor battle map 811000500 (dynamic NH0..NH4 platforms + SN0), 6 mobs (9450022 HP=500B),
    // NPCs 9130100/9270325/9401486, BossNohime/PatternSystem 8000, BgmJp3/MobPattern/Die audio,
    // bossenter_mob_18.png, bossparty.json, and chair 3010864.
    public static bool RunPrincessNo(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in PrincessNoData.AllMaps)
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        if (!VerifyLinks(maps)) return false;
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in PrincessNoMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        return ExportPrincessNoData(baseRoot, etc, outDir, saved)
            && ExportPrincessNoItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportChairs(baseRoot, item, str, outDir, saved)
            && ExportBossUi(ui, etc, str, outDir)
            && ExportBossParty(etc, ui, str, outDir, MapIds);
    }

    // Chaos Pink Bean data & art only (CPB-1): lobby 270050000, battle 270051100, banish 270051200,
    // 9 mobs (throne, 5 terminal statues, body 8820212 with attack3/info/areaWarning 29f, mini beans),
    // NPCs 2141001/2141002, BGM Bgm16/{Duskofgod,FightingPinkBeen}, SFX, and family 11 Boss UI.
    public static bool RunChaosPinkBean(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in PinkBeanData.AllMaps)
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        var verifyMaps = new Dictionary<int, MapData>(maps);
        string retPath = Path.Combine(outDir, "maps", "270000000.json");
        if (File.Exists(retPath))
            verifyMaps[270000000] = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(retPath))!;
        if (!VerifyLinks(verifyMaps)) return false;
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in PinkBeanMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        return ExportPinkBeanItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportBossUi(ui, etc, str, outDir)
            && ExportBossParty(etc, ui, str, outDir, MapIds);
    }

    // Chaos Papulatus data & art only (CPAP-1): lobby 220080000, battle 220080300,
    // mobs 8500020..022/8500003..004/8500007..008/8500013..015, reactors 2201004/2208005..011,
    // Etc/BossPapulatus.img dynamic parts, ObtacleAtom 60/61, MobSkill 241/176 effects,
    // Papulatus Mark 1022277 (art: true), ETC 4031179, Consume 2437606/607/659..664 (NO 2437478 Soul Shard, NO Cubes).
    public static bool RunChaosPapulatus(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in PapulatusData.AllMaps)
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in PapulatusMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        return ExportPapulatusData(baseRoot, etc, outDir, saved)
            && ExportPapulatusItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportBossUi(ui, etc, str, outDir)
            && ExportBossParty(etc, ui, str, outDir, MapIds);
    }

    // Gollux data & art only (T-20261223102905): lobby 863010000 (out00 return portal + 4 NPCs),
    // head battle map 863010600 (5 footholds, 4 hidden portals, 15s potion CD), reward map 863010700
    // (raw data + art only; no reward exit/drop logic yet), mobs 9390600..602 / 9390620..623 / 9601461 / 9601462 / 9601463,
    // BGM, and boss UI (bossenter_mob_16.png + bossparty.json Hard difficulty override).
    public static bool RunGollux(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var npc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Npc");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
        var saved = new HashSet<string>();
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in new[] { 863010000, 863010500, 863010600, 863010700 })
        {
            var map = ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null) return false;
            maps[mapId] = map;
        }
        if (!VerifyLinks(maps)) return false;
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir)) return false;
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id))
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs)) return false;
        foreach (var map in maps.Values)
        {
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        }
        foreach (int mobId in GolluxMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        return ExportMobSkills(baseRoot, ZakumSpineIds.Concat(ZakumMobIds).Concat(GolluxMobIds), outDir)
            && ExportGolluxSkillArt(baseRoot, outDir, saved)
            && ExportGolluxItems(baseRoot, str, outDir, saved)
            && ExportSets(etc, item, str, chara, outDir)
            && ExportBossUi(ui, etc, str, outDir) && ExportBossParty(etc, ui, str, outDir, MapIds);
    }

    // Chaos Zakum data & art only (T-20261220213443): map 280030000 (with its altar reactor
    // since T-20261220213445), body 8800102, arms 8800103..8800110, normal-frame
    // summons/regen, and assets/mobskill.json.
    public static bool RunZakum(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var saved = new HashSet<string>();
        var map = ExportMap(baseRoot, 280030000, outDir, saved);
        if (map == null) return false;
        WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        foreach (int mobId in ZakumSpineIds)
            if (!ExportBossSpine(baseRoot, str, mobId, outDir, ui)) return false;
        foreach (int mobId in ZakumMobIds)
            if (!ExportMob(baseRoot, str, mobId, outDir, saved, includeMeta: true, ui: ui)) return false;
        return ExportMobSkills(baseRoot, ZakumSpineIds.Concat(ZakumMobIds), outDir) && ExportPlayerStatus(baseRoot, outDir);
    }

    // The six Arcane Symbols only (T-20261114000523): assets/item/1712001..6.json + icons, no other step.
    public static bool RunSymbols(string outDir) =>
        ExportSymbols(WzRoot.LoadCategory(ExporterPaths.DataDir, "Character"), WzRoot.LoadCategory(ExporterPaths.DataDir, "String"), outDir);

    // One panel's art export: the workers use it to get their art fast,
    // without the full export.
    public static bool RunPanel(string name, string outDir)
    {
        if (name == "passive") // the default passives of the skill window beginner page: no UI art
            return ExportPassiveSkills(WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), WzRoot.LoadCategory(ExporterPaths.DataDir, "Skill"),
                WzRoot.LoadCategory(ExporterPaths.DataDir, "String"), WzRoot.LoadCategory(ExporterPaths.DataDir, "Item"), outDir);
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        if (name == "vmatrix")
            return ExportVMatrixUi(ui, WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc"), WzRoot.LoadCategory(ExporterPaths.DataDir, "Skill"),
                WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), outDir);
        // The two map exporters read the same two categories, so load them once
        // (LoadCategory does not cache).
        if (name == "map")
        {
            var map = WzRoot.LoadCategory(ExporterPaths.DataDir, "Map");
            var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
            return ExportMapUi(ui, map, str, outDir) && ExportWorldMap(ui, map, str, outDir);
        }
        if (name == "damageskin") // the base and hurt skins (BasicEff.img) too, since their second digit set
            return ExportDamageSkin(WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect"), outDir)
                && ExportDamageSkins(WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc"), WzRoot.LoadCategory(ExporterPaths.DataDir, "Item"),
                    WzRoot.LoadCategory(ExporterPaths.DataDir, "String"), outDir);
        if (name == "death")
            return ExportDeath(WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect"), ui, outDir);
        if (name == "petteleport")
            return ExportPetTeleport(WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect"), outDir);
        if (name == "petset")
            return ExportPetSets(WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), WzRoot.LoadCategory(ExporterPaths.DataDir, "Skill"),
                WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc"), WzRoot.LoadCategory(ExporterPaths.DataDir, "Item"), outDir);
        if (name == "cashshop")
        {
            var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
            var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
            return ExportCashShopUi(ui, item, WzRoot.LoadCategory(ExporterPaths.DataDir, "Character"), str, outDir);
        }
        if (name == "boss") // the Boss UI art and the boss table it lists
        {
            var etc = WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc");
            var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
            return ExportBossUi(ui, etc, str, outDir) && ExportBossParty(etc, ui, str, outDir, MapIds);
        }
        return name switch
        {
            "inventory" => ExportInventoryUi(ui, outDir),
            "equip" => ExportEquipUi(ui, outDir),
            "arc" => ExportArcUi(ui, outDir),
            "hyper" => ExportHyperUi(ui, WzRoot.LoadCategory(ExporterPaths.DataDir, "String"), outDir),
            "ability" => ExportAbilityUi(ui, outDir),
            "enhance" => ExportEnchantUi(ui, outDir),
            "stat" => ExportStatUi(ui, outDir),
            "skill" => ExportSkillUi(ui, WzRoot.LoadCategory(ExporterPaths.DataDir, "Skill"), WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), outDir),
            "quest" => ExportQuestUi(ui, outDir),
            "keys" => ExportKeyUi(ui, outDir),
            "menu" => ExportMenuUi(ui, outDir),
            "quickmenu" => ExportQuickMenuUi(ui, outDir),
            "chat" => ExportChatUi(ui, outDir),
            "shop" => ExportShopUi(ui, outDir),
            "buff" => ExportBuffUi(ui, outDir),
            "party" => ExportPartyUi(ui, outDir),
            "guide" => ExportGuideUi(ui, outDir),
            "loading" => ExportLoadingBackgrounds(ui, outDir),
            _ => false,
        };
    }

    public static void Run(string dataDir, string outDir)
    {
        var baseRoot = WzRoot.LoadBase(dataDir, packs: true);
        var saved = new HashSet<string>(); // png names are global: one set for all maps
        var maps = new Dictionary<int, MapData>();
        foreach (int mapId in MapIds)
        {
            // The Vanishing Journey generated maps are composed from the exported first
            // field, not read from their WZ scenes (T-20261229204608, T-20261229214935).
            if (IsGeneratedMap(mapId) && !maps.ContainsKey(VanishingField))
            {
                Console.WriteLine($"map {mapId}: generated maps are built from map {VanishingField}, which is not exported yet");
                Environment.ExitCode = 1;
                return;
            }
            var map = IsGeneratedMap(mapId)
                ? BuildGeneratedMap(maps[VanishingField], mapId)
                : ExportMap(baseRoot, mapId, outDir, saved);
            if (map == null)
            {
                Environment.ExitCode = 1;
                return;
            }
            maps[mapId] = map;
        }
        if (!VerifyLinks(maps))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!SoundExport.Run(baseRoot, maps.Values.Select(m => m.Info.Bgm), outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        var str = WzRoot.LoadCategory(dataDir, "String");
        var npc = WzRoot.LoadCategory(dataDir, "Npc");
        var npcIds = maps.Values.SelectMany(m => m.Npcs).Select(n => n.NpcId).Distinct().OrderBy(id => id);
        var skippedNpcs = new HashSet<int>();
        foreach (int npcId in npcIds)
        {
            if (!ExportNpc(npc, str, npcId, outDir, saved, skippedNpcs))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        // A skipped NPC has no art or data. The map must not name it: the client looks up every spawn.
        foreach (var map in maps.Values)
            map.Npcs.RemoveAll(n => skippedNpcs.Contains(n.NpcId));
        foreach (var map in maps.Values)
            WriteJson(Path.Combine(outDir, "maps", $"{map.MapId}.json"), map);
        Console.WriteLine("loading Character and Effect categories...");
        var chara = WzRoot.LoadCategory(dataDir, "Character");
        var effect = WzRoot.LoadCategory(dataDir, "Effect");
        // Pairings are checked before any gear is baked: a bad pair must not
        // bake wrong art. The defs are written after the bake: a failed bake
        // must not leave a def whose art is missing.
        Console.WriteLine("reading equip defs...");
        var equips = ReadEquips(chara, str, baseRoot, effect);
        if (equips == null)
        {
            Environment.ExitCode = 1;
            return;
        }
        Console.WriteLine($"read {equips.Count} equip defs");
        foreach (string action in Net.Actions)
        {
            for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
            {
                if (!ExportCharacter(baseRoot, chara, outDir, action, skin))
                {
                    Environment.ExitCode = 1;
                    return;
                }
            }
        }
        if (!ExportAvatarParts(baseRoot, chara, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        foreach (GearRow row in Gears)
        {
            if (!row.art) continue; // rings and icon-only accessories carry no doll art
            foreach (string action in Net.Actions)
            {
                if (!ExportCharacter(baseRoot, chara, outDir, action, gear: row.gear, gearBeginner: row.beginner, gearGroup: row.group, effectRoot: effect))
                {
                    Environment.ExitCode = 1;
                    return;
                }
            }
        }
        if (!WriteEquips(equips, chara, outDir, saved))
        {
            Environment.ExitCode = 1;
            return;
        }
        // Mob structure (origin/delay/_outlink) lives in Data/Packs/*.ms, not in
        // Data/Mob; baseRoot already loaded them with the Base tree.
        var mob = baseRoot;
        var ui = WzRoot.LoadCategory(dataDir, "UI"); // the mob Gage fields read MobGage from here
        foreach (int mobId in Mobs.Keys.OrderBy(id => id))
        {
            // Arcane River mobs (T-20261229222811) carry meta: the `arcane` export
            // is their primary writer and a full export must not reshape their
            // files (the Erda variants clone 8641000, so their shape follows it).
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: ArcaneMobIds.Contains(mobId), ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in BossSpineIds)
        {
            if (!ExportBossSpine(baseRoot, str, mobId, outDir, ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in ZakumMobIds)
        {
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: true, ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in GolluxMobIds)
        {
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: true, ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in CraMobIds)
        {
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: true, ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in CygnusMobIds)
        {
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: true, ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        foreach (int mobId in PapulatusMobIds)
        {
            if (!ExportMob(mob, str, mobId, outDir, saved, includeMeta: true, ui: ui))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        if (!ExportMobSkills(baseRoot, ZakumSpineIds.Concat(ZakumMobIds).Concat(GolluxMobIds).Concat(CraMobIds).Concat(CygnusMobIds), outDir) || !ExportPlayerStatus(baseRoot, outDir) || !ExportGolluxSkillArt(baseRoot, outDir, saved) || !ExportCraEffects(baseRoot, outDir, saved) || !ExportCygnusEffects(baseRoot, outDir, saved) || !ExportUserEffects(baseRoot, outDir, saved))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportDamageSkin(effect, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportDeath(effect, ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        var etc = WzRoot.LoadCategory(dataDir, "Etc");
        var item = WzRoot.LoadCategory(dataDir, "Item");
        if (!ExportDamageSkins(etc, item, str, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportBossParty(etc, ui, str, outDir, MapIds))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportPapulatusData(baseRoot, etc, outDir, saved) || !ExportPapulatusItems(baseRoot, str, outDir, saved))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportPotions(item, str, outDir) || !ExportEtcItems(item, str, outDir) || !ExportVStones(etc, item, str, outDir) || !ExportHonorMedals(item, str, outDir) || !ExportCraPieces(item, str, outDir) || !ExportCygnusPieces(item, str, outDir) || !ExportPrincessNoConsumables(item, str, outDir) || !ExportChairs(baseRoot, item, str, outDir, saved) || !ExportMesoIcons(item, outDir) || !ExportSymbols(chara, str, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportCashCoupons(item, str, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportSets(etc, item, str, chara, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportVCore(etc, baseRoot, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        // Quests run after items: reward validation reads the exported defs.
        if (!ExportQuests(baseRoot, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        var skill = WzRoot.LoadCategory(dataDir, "Skill");
        if (!ExportPassiveSkills(baseRoot, skill, str, item, outDir) || !ExportWzSkills(baseRoot, chara, skill, str, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportCashShopUi(ui, item, chara, str, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        foreach ((string node, string file) in UiFiles)
        {
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
            {
                Environment.ExitCode = 1;
                return;
            }
        }
        if (!ExportJobs(ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!SpineBake.BakeAll(ui, outDir)) // missing ClassSelect aborts, like the other steps
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportUiFrames(ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportLoadingBackgrounds(ui, outDir)) // the loading screen's WorldSelect backgrounds (ui/loadbg)
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportNameTag(ui, outDir) || !ExportMedalTags(ui, equips.Select(e => e.Data.MedalTag), outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportHud(ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        // The game panels: one export step per panel.
        if (!ExportInventoryUi(ui, outDir) || !ExportEquipUi(ui, outDir) || !ExportArcUi(ui, outDir) || !ExportHyperUi(ui, str, outDir) || !ExportAbilityUi(ui, outDir) || !ExportEnchantUi(ui, outDir) || !ExportStatUi(ui, outDir) || !ExportSkillUi(ui, skill, baseRoot, outDir)
            || !ExportQuestUi(ui, outDir) || !ExportMapUi(ui, baseRoot, str, outDir) || !ExportWorldMap(ui, baseRoot, str, outDir) || !ExportKeyUi(ui, outDir)
            || !ExportMenuUi(ui, outDir) || !ExportQuickMenuUi(ui, outDir) || !ExportChatUi(ui, outDir)
            || !ExportShopUi(ui, outDir) || !ExportBuffUi(ui, outDir)
            || !ExportGuideUi(ui, outDir) || !ExportPartyUi(ui, outDir) || !ExportBossUi(ui, etc, str, outDir) || !ExportVMatrixUi(ui, etc, skill, baseRoot, outDir) || !ExportMedalUi(ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        if (!ExportCursor(ui, outDir))
        {
            Environment.ExitCode = 1;
            return;
        }
        WriteJson(Path.Combine(outDir, "manifest.json"), new ManifestData
        {
            Potions = PotionIds.OrderBy(x => x).ToList(),
            VStones = VStoneIds.OrderBy(x => x).ToList(),
            Equips = GearIds.OrderBy(x => x).ToList(),
            CashItems = CashCoupons.Select(c => c.Id).OrderBy(x => x).ToList(),
            DamageSkins = DamageSkinList.Select(r => r.Skin).OrderBy(x => x).ToList(),
        });
        // Tracked art/fonts (official free Nexon fonts, see art/fonts/README.md)
        // ride into every export: the game reads only assets/fonts/.
        Directory.CreateDirectory(Path.Combine(outDir, "fonts"));
        foreach (string f in Directory.GetFiles(Path.Combine("art", "fonts"), "*.ttf"))
            File.Copy(f, Path.Combine(outDir, "fonts", Path.GetFileName(f)), true);
        Console.WriteLine("export done -> " + Path.GetFullPath(outDir));
    }
}
