using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PierreClientTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        }
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void PierreFireArt_And_BuffLayoutAnchor_ArePresent()
    {
        string root = RepoRoot();
        string fireJson = Path.Combine(root, "assets", "effect", "pierre_fire.json");
        Assert.IsTrue(File.Exists(fireJson), "missing assets/effect/pierre_fire.json (run: dotnet run --project MushTown.Exporter -- cra)");
        var seq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(fireJson))!;
        Assert.IsTrue(seq.Frames.Count > 0, "pierre_fire.json has no frames");
        foreach (var f in seq.Frames)
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");

        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "layouts", "panel-buff.json")));
        Assert.IsTrue(doc.RootElement.TryGetProperty("pierreHatUp", out var hatUp));
        Assert.AreEqual(52, hatUp.GetInt32());
        Assert.IsTrue(doc.RootElement.TryGetProperty("petrifyPromptUp", out var promptUp));
        Assert.IsTrue(promptUp.GetInt32() > 0);
        foreach (string key in new[] { "petrify_key_l", "petrify_key_r" })
        {
            string keyJson = Path.Combine(root, "assets", "effect", $"{key}.json");
            Assert.IsTrue(File.Exists(keyJson), $"missing assets/effect/{key}.json (run: dotnet run --project MushTown.Exporter -- cra)");
            var kseq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(keyJson))!;
            Assert.AreEqual(4, kseq.Frames.Count, $"{key}.json must have 4 official frames");
            foreach (var f in kseq.Frames)
                Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");
        }
    }

    [TestMethod]
    public void PierreGroundHazard_RoundTripsWireEncoding()
    {
        var evt = new HazardSpawnEvent(99, CraData.PierreMap, Net.HazardGround, "pierre_fire", 700f, CraData.PierreGroundY, CraData.PierreGroundY, 1f, 4000, 0, -1, 0);
        byte[] frame = Net.Frame(evt);
        var reader = new NetReader();
        byte[] payload = reader.Feed(frame, frame.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(evt, HazardSpawnEvent.Decode(br));
    }

    [TestMethod]
    public void CraBosses_HaveNonEmptyGageIcons()
    {
        string root = RepoRoot();
        foreach (int mobId in new[] { 8900000, 8900001, 8900002, 8910000, 8920000, 8920001, 8920002, 8930000 })
        {
            string mobPath = Path.Combine(root, "assets", "mob", $"{mobId}.json");
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(mobPath))!;
            Assert.IsTrue(mob.Gage, $"mob {mobId} missing Gage=true");
            Assert.IsFalse(string.IsNullOrEmpty(mob.GageIcon), $"mob {mobId} has empty GageIcon");
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", mob.GageIcon)), $"mob {mobId} missing GageIcon file {mob.GageIcon}");
        }
    }

    [TestMethod]
    public void GolluxRewardAndVonBonRealm_AreBossBattleMaps_AndSanitizeDirtyReturnMap()
    {
        var isBattle = typeof(MushTownGame).GetMethod("IsBossBattleMap", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, new[] { typeof(int) })!;
        var isReady = typeof(MushTownGame).GetMethod("IsBossReadyMap", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, new[] { typeof(int) })!;
        Assert.IsTrue((bool)isBattle.Invoke(null, new object[] { GolluxData.RewardMap })!);
        Assert.IsTrue((bool)isBattle.Invoke(null, new object[] { CraData.VonBonRealmMap })!);
        Assert.IsFalse((bool)isReady.Invoke(null, new object[] { GolluxData.RewardMap })!, "reward map must not wait for BossReady");

        using var game = TestGame.Loaded("cra-reward-sanitize.png", new CharaSlot { Level = 200 });
        var dirty = new CharaSlot { BossReturnMap = GolluxData.RewardMap };
        Assert.AreEqual(SaveStore.StartMap, game.SanitizeBossReturnMap(dirty));
        var zero = new CharaSlot { BossReturnMap = 0 };
        Assert.AreEqual(SaveStore.StartMap, game.SanitizeBossReturnMap(zero));
        var valid = new CharaSlot { BossReturnMap = 100000000 };
        Assert.AreEqual(100000000, game.SanitizeBossReturnMap(valid));
    }

    [TestMethod]
    public void HealDamageSkin_And_BossNoFlinch_And_ReactorAt_Work()
    {
        string root = RepoRoot();
        string healPath = Path.Combine(root, "assets", "effect", "healdmg.json");
        Assert.IsTrue(File.Exists(healPath), "missing assets/effect/healdmg.json (run: dotnet run --project MushTown.Exporter -- export)");
        var heal = JsonSerializer.Deserialize<DmgData>(File.ReadAllText(healPath))!;
        Assert.AreEqual(10, heal.Digits.Count);
        Assert.AreEqual(10, heal.Red1.Count);
        foreach (var d in heal.Digits.Concat(heal.Red1))
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", d.Image)), $"missing {d.Image}");

        using var game = TestGame.Loaded("cra-fix-check.png", new CharaSlot { Level = 200 });
        var spawn = typeof(MushTownGame).GetMethod("ApplySpawnFull", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var hit = typeof(MushTownGame).GetMethod("ApplyHit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var numbers = TestGame.Get<List<FloatingNumber>>(game, "_numbers");

        // Non-Spine Boss=true mobs (Pierre 8900000 & Von Bon 8910000) skip hit1 on normal hit, enter hit1 on SetBound(true).
        spawn.Invoke(game, new object[] { 101, CraData.PierrePurpleMob, 500f, 551f, 80_000_000_000L, 80_000_000_000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 101, 5000L, 79_999_995_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("stand", mobs[101].Action, "Pierre must not switch to hit1 on ordinary hit");
        mobs[101].SetBound(true);
        Assert.AreEqual("hit1", mobs[101].Action, "bound boss must still enter hit1");

        spawn.Invoke(game, new object[] { 103, CraData.VonBonBossMob, 200f, 455f, 100_000_000_000L, 100_000_000_000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 103, 5000L, 99_999_995_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("stand", mobs[103].Action, "Von Bon must not switch to hit1 on ordinary hit");
        mobs[103].SetBound(true);
        Assert.AreEqual("hit1", mobs[103].Action, "bound Von Bon must still enter hit1");

        // Negative Damage displays green HealSkin number without triggering hit1.
        mobs[101].SetBound(false);
        numbers.Clear();
        hit.Invoke(game, new object[] { 101, -12345L, 80_000_000_000L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual(1, numbers.Count);
        Assert.AreEqual("12345", numbers[0].Text);
        Assert.AreEqual(FloatingNumber.HealSkin, numbers[0].Skin);
        Assert.AreEqual("stand", mobs[101].Action, "heal hit must not play hit1");

        // Ordinary mob (Boss=false) still switches to hit1.
        spawn.Invoke(game, new object[] { 102, 100000, 300f, 551f, 1000L, 1000L, false, "stand", 0 });
        hit.Invoke(game, new object[] { 102, 100L, 900L, true, 0L, 0, false, true, 0, false });
        Assert.AreEqual("hit1", mobs[102].Action, "normal mob must still flinch into hit1");

        // ApplyHazardSpawn maps orb TargetX from StartY so rightward orbs flip horizontally.
        var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
        mapSession.StandUp(CraData.VonBonMap);
        var spawnHazard = typeof(MushTownGame).GetMethod("ApplyHazardSpawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        spawnHazard.Invoke(game, new object[] { new HazardSpawnEvent(555, CraData.VonBonMap, Net.HazardOrb, "vonbon_ball", -120f, 405f, 760f, 250f, 0, 0, -1, 0) });
        var hazards = TestGame.Get<System.Collections.IList>(game, "_clientHazards");
        Assert.AreEqual(1, hazards.Count);
        var hObj = hazards[0]!;
        Assert.AreEqual(760f, (float)hObj.GetType().GetField("TargetX")!.GetValue(hObj)!);
        Assert.AreEqual("vonbon_ball", (string)hObj.GetType().GetField("ArtKey")!.GetValue(hObj)!);

        // ReactorAt skips hidden 1058017 after boss stage > 0 and skips missing textures cleanly.
        TestGame.Set(game, "_bossStage", 1);
        Assert.IsNull(game.ReactorAt(0, 0));
    }

    [TestMethod]
    public void SyncPortalPredicates_GateLeave_ClickableExitPortal_AndNoMoonwalkOnTransformOrBind()
    {
        using var game = TestGame.Loaded("cra-portal-check.png", new CharaSlot { Level = 200 });
        var mover = TestGame.Get<PlayerMover>(game, "_mover");

        // Login straight into CRA lobby enables boss00..boss03 script portals.
        game.SyncPortalPredicates(CraData.LobbyMap);
        Assert.IsNotNull(mover.ScriptPortal);
        Assert.IsNotNull(mover.PortalAllowed);
        Assert.IsTrue(mover.ScriptPortal!(new PortalItem { Pn = "boss00" }));
        Assert.IsTrue(mover.ScriptPortal!(new PortalItem { Pn = "boss01" }));
        Assert.IsTrue(mover.ScriptPortal!(new PortalItem { Pn = "boss02" }));
        Assert.IsTrue(mover.ScriptPortal!(new PortalItem { Pn = "boss03" }));
        Assert.IsFalse(mover.ScriptPortal!(new PortalItem { Pn = "in01" }));

        // Login straight into Gollux lobby enables in01 script portal.
        game.SyncPortalPredicates(GolluxData.LobbyMap);
        Assert.IsTrue(mover.ScriptPortal!(new PortalItem { Pn = "in01" }));
        Assert.IsFalse(mover.ScriptPortal!(new PortalItem { Pn = "boss00" }));

        // CRA Gate NPCs carry Leave row; ordinary NPC does not.
        Assert.IsTrue(game.NpcHasLeave(2030010));
        foreach (int gate in CraData.GateNpcs)
            Assert.IsTrue(game.NpcHasLeave(gate), $"Gate NPC {gate} must have Leave row");
        Assert.IsFalse(game.NpcHasLeave(1012100));

        // Exit portal classification for boss rooms.
        Assert.IsTrue(MushTownGame.IsClickableBossExitPortal(CraData.PierreMap, new PortalItem { Pn = "hid00", Tm = CraData.LobbyMap }));
        Assert.IsTrue(MushTownGame.IsClickableBossExitPortal(GolluxData.HeadMap, new PortalItem { Pn = "out00", Tm = GolluxData.HeartMap }));
        Assert.IsTrue(MushTownGame.IsClickableBossExitPortal(GolluxData.HeartMap, new PortalItem { Pn = "out00", Tm = GolluxData.LobbyMap }));
        Assert.IsTrue(MushTownGame.IsClickableBossExitPortal(CraData.VonBonMap, new PortalItem { Pn = "ret", Return = true }));
        Assert.IsFalse(MushTownGame.IsClickableBossExitPortal(CraData.VonBonMap, new PortalItem { Pn = "Pt01", Tm = PortalRules.NoTarget }));

        // ApplyMove must not slide (moonwalk) during transform or Bind.
        var spawn = typeof(MushTownGame).GetMethod("ApplySpawnFull", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var move = typeof(MushTownGame).GetMethod("ApplyMove", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        spawn.Invoke(game, new object[] { 201, CraData.PierreBlueMob, 600f, 551f, 80_000_000_000L, 60_000_000_000L, false, "transform", 0 });
        move.Invoke(game, new object[] { 201, 750f, 551f, true });
        Assert.AreEqual(600f, mobs[201].ToX, "transforming Blue Pierre must not slide");
        mobs[201].SetAction("move");
        var mobDots = TestGame.Get<Dictionary<int, List<int>>>(game, "_mobDots");
        mobDots[201] = new List<int> { 400001008 }; // Erda Nova bind skill (just like real MobDotEvent)
        mobs[201].SetBound(true);
        move.Invoke(game, new object[] { 201, 900f, 551f, true });
        Assert.AreEqual(600f, mobs[201].ToX, "bound Blue Pierre must not slide");
    }

    [TestMethod]
    public void MobArt_TransformAndRegen_ReturnToIdle_AndVonBonHidesMinimap()
    {
        using var game = TestGame.Loaded("cra-r4-mobart.png", new CharaSlot { Level = 200 });
        var spawn = typeof(MushTownGame).GetMethod("ApplySpawnFull", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var move = typeof(MushTownGame).GetMethod("ApplyMove", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");

        // transform finishes and returns to idle, then ApplyMove switches to move and updates ToX.
        spawn.Invoke(game, new object[] { 301, CraData.PierreBlueMob, 500f, 551f, 80_000_000_000L, 60_000_000_000L, false, "transform", 0 });
        Assert.AreEqual("transform", mobs[301].Action);
        mobs[301].Update(2.0f);
        Assert.AreEqual("stand", mobs[301].Action, "transform must return to Idle when finished");
        move.Invoke(game, new object[] { 301, 640f, 551f, true });
        Assert.AreEqual(640f, mobs[301].ToX);
        Assert.AreEqual("move", mobs[301].Action);

        // regen finishes and returns to idle.
        spawn.Invoke(game, new object[] { 302, CraData.PierrePurpleMob, 700f, 551f, 80_000_000_000L, 80_000_000_000L, false, "regen", 0 });
        Assert.AreEqual("regen", mobs[302].Action);
        mobs[302].Update(4.0f);
        Assert.AreEqual("stand", mobs[302].Action, "regen must return to Idle when finished");

        // Exported 105200510.json carries HideMinimap = true (hides baked 9 purple circles).
        var mapJson = Path.Combine(RepoRoot(), "assets", "maps", "105200510.json");
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(mapJson))!;
        Assert.IsTrue(map.Info.HideMinimap, "105200510 must export HideMinimap=true (re-run Exporter -- cra)");
    }
}
