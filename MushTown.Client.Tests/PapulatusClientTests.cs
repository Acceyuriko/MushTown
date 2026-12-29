using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PapulatusClientTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir);
        return dir.FullName;
    }

    [TestMethod]
    public void ExportedPapulatusAssets_ExistAndExcludeSoulShard()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "maps", "220080000.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "maps", "220080300.json")));
        foreach (int mobId in PapulatusData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{mobId}.json")), $"missing mob/{mobId}.json");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PapulatusData.PapulatusMarkId}.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PapulatusData.CrackedPieceItemId}.json")));
        foreach (int id in PapulatusData.ConsumeItemIds)
        {
            var item = System.Text.Json.JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(assets, "item", $"{id}.json")))!;
            Assert.AreEqual(50, item.IconW, $"{id} must use the iconReward frame");
            Assert.IsTrue(File.Exists(Path.Combine(assets, item.Image)));
        }
        Assert.IsFalse(File.Exists(Path.Combine(assets, "item", "2437478.json")), "Soul Shard 2437478 must not be exported");
        string configPath = Path.Combine(assets, "papulatus", "config.json");
        Assert.IsTrue(File.Exists(configPath));
        string configText = File.ReadAllText(configPath);
        Assert.IsFalse(configText.Contains("Wz_Vector", StringComparison.Ordinal), "config.json must serialize Wz_Vector as {x,y}, not type name");
        using (var doc = System.Text.Json.JsonDocument.Parse(configText))
        {
            var crane = doc.RootElement.GetProperty("ticktockCrane");
            Assert.IsTrue(crane.GetProperty("TweezerHoldFrontFrames").GetInt32() > 0, "tweezer/hold/front frames missing");
            Assert.IsTrue(crane.GetProperty("TweezerHoldBackFrames").GetInt32() > 0, "tweezer/hold/back frames missing");
            Assert.IsTrue(crane.GetProperty("TweezerIdleBackFrames").GetInt32() > 0, "tweezer/idle/back frames missing");
            var laser0 = doc.RootElement.GetProperty("ticktockLaser").GetProperty("Types").GetProperty("0");
            Assert.IsTrue(laser0.GetProperty("repeat").GetInt32() > 0, "laser/type/0/repeat frames missing");
        }

        var battleMap = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "220080300.json")))!;
        var summon = battleMap.Reactors.SingleOrDefault(r => r.Id == PapulatusData.ReactorId);
        Assert.IsNotNull(summon, "220080300.json must include summon reactor 2201004");
        Assert.AreEqual(PapulatusData.ReactorX, summon.X);
        Assert.AreEqual(PapulatusData.ReactorY, summon.Y);
        Assert.AreEqual(PapulatusData.CrackedPieceItemId, summon.ItemId);
        Assert.AreEqual(PapulatusData.ReactorLtX, summon.LtX);
        Assert.AreEqual(PapulatusData.ReactorLtY, summon.LtY);
        Assert.AreEqual(PapulatusData.ReactorRbX, summon.RbX);
        Assert.AreEqual(PapulatusData.ReactorRbY, summon.RbY);
        Assert.IsTrue(summon.Frames.Count > 0, "summon reactor 2201004 must have frames");
        foreach (var vr in battleMap.Reactors.Where(r => PapulatusData.IsVisualReactor(r.Id)))
            Assert.IsTrue(vr.Frames.Count > 0, $"visual reactor {vr.Id} must not be empty");

        foreach (string skillFile in new[] { "skill_241_3.json", "skill_241_4.json" })
        {
            string p = Path.Combine(assets, "papulatus", skillFile);
            Assert.IsTrue(File.Exists(p), $"missing papulatus/{skillFile}");
            var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(p))!;
            Assert.IsTrue(dict.Count > 0 && dict.Values.All(v => v > 0), $"papulatus/{skillFile} must contain real frames, not empty JSON");
        }
    }

    [TestMethod]
    public void BossUi_EnterGrantsCrackedPiece_AndGateNpcHasLeave()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200 };
        Inventory.Ensure(chara);
        using var game = TestGame.Loaded("cpap-flow.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");

        var pap = MushTownGame.ImplementedFamilies(game.BossParty).SingleOrDefault(f => f.Id == PapulatusData.Family);
        Assert.IsNotNull(pap, "Family 22 (Papulatus) must be implemented");
        var diff = MushTownGame.ImplementedDifficulties(pap).Single();
        Assert.AreEqual(PapulatusData.ChaosDifficulty, diff.Difficulty);
        Assert.AreEqual(PapulatusData.LobbyMap, diff.EnterFieldId);
        Assert.AreEqual(PapulatusData.CrackedPieceItemId, diff.ReqItem?.ItemId);

        Assert.IsTrue(game.NpcHasLeave(PapulatusData.GateNpc));
        Assert.IsTrue(game.EnterBossRoom(pap, diff));
        Assert.AreEqual(PapulatusData.BattleMap, game.GameMap.MapId);
        Assert.AreEqual(1, Inventory.Count(chara, "etc", PapulatusData.CrackedPieceItemId));
    }

    [TestMethod]
    public void AlarmPotionCooldown_Is6sDuringAlarm_AndRestores5sAfter()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200 };
        Inventory.Ensure(chara);
        using var game = TestGame.Loaded("cpap-cd.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        var pap = MushTownGame.ImplementedFamilies(game.BossParty).Single(f => f.Id == PapulatusData.Family);
        var diff = MushTownGame.ImplementedDifficulties(pap).Single();
        Assert.IsTrue(game.EnterBossRoom(pap, diff));

        int baseMs = PapulatusData.ConsumeItemCoolTimeSec * 1000;
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));

        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 15_000, ExplosionMs: 0));
        Assert.AreEqual(6000, game.EffectivePotionCooldownMs(baseMs));

        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 0, ExplosionMs: 0));
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));

        // Leaving battle map clears _cpapRoom even if alarm was active.
        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 15_000, ExplosionMs: 0));
        game.LeaveBossRoom();
        Assert.IsNull(game.PapulatusRoomState);
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));
    }

    [TestMethod]
    public void ClockGate_PressUpAtIn00OrTalkToTombstone_OpensSameChaosEntry()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PapulatusData.LobbyMap);
        CollectionAssert.AreEqual(new[] { (2208001, -289, -772), (2208002, -294, -848), (2208003, -299, -735) },
            game.GameMap.Reactors.Select(r => (r.Id, r.X, r.Y)).ToArray());
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var window = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        var camera = TestGame.Get<CameraComp>(game, "_camera");
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        foreach (var gate in game.GameMap.Reactors)
        {
            var frame = gate.Frames.Single();
            Assert.IsTrue(textures.ContainsKey(frame.Image));
            var tex = textures[frame.Image];
            Assert.IsNull(game.ReactorAt(gate.X + frame.Dx + tex.Width / 2 - camera.X,
                gate.Y + frame.Dy + tex.Height / 2 - camera.Y));
        }
        var step = game.GameMap.Footholds.Single(f => f.Sn == 4);
        mover.Land(-260, -631, step);
        mover.Input = new PlayerInput { UpPressed = true };
        mover.Update(0.016f);
        Assert.IsNull(mover.Travel);
        Assert.IsFalse(window.Show);
        mover.Land(-295, -631, step);
        mover.Update(0.016f);
        Assert.AreEqual("in00", mover.Travel?.Pn);
        game.ActivatePortal(mover.Travel!);
        Assert.IsTrue(window.Show);
        Assert.AreEqual(PapulatusData.LobbyMap, window.Difficulties.Single().EnterFieldId);
        window.Show = false;
        window.OnClosed();
        var tomb = game.GameMap.Npcs.Single(n => n.NpcId == PapulatusData.LobbyNpc);
        TestGame.Call(game, "NpcClick", tomb.X - camera.X, tomb.Cy - 50 - camera.Y);
        Assert.IsTrue(window.Show);
        Assert.AreEqual(PapulatusData.ChaosDifficulty, window.Difficulties.Single().Difficulty);
    }

    [DataTestMethod]
    [DataRow(8500021, "skill3", "skill4")]
    [DataRow(8500022, "skill5", "skill6")]
    public void AlarmFrames_LoopFrom21AndReturnToIdleAfterFinish(int mob, string cast, string finish)
    {
        var file = Path.Combine(RepoRoot(), "assets", "mob", $"{mob}.json");
        var data = System.Text.Json.JsonSerializer.Deserialize<MobData>(File.ReadAllText(file))!;
        var art = new GameObject().Add(new MobArt { Mob = mob, Data = data });
        art.SetAction(cast);
        Assert.AreEqual(33, art.Frames.Count);
        art.Update(4.5f);
        Assert.AreEqual(21, art.Frame);
        art.Update(0.72f);
        Assert.AreEqual(21, art.Frame);
        art.SetBound(true);
        art.Update(0.12f);
        art.SetBound(false);
        Assert.AreEqual(23, art.Frame);
        art.Update(24f);
        Assert.AreEqual(cast, art.Action);
        Assert.IsTrue(art.Frame is >= 21 and < 33);
        art.SetAction(finish);
        Assert.AreEqual(PapulatusData.AlarmFinishMs, art.Frames.Sum(f => f.Delay));
        art.Update(2.159f);
        Assert.AreEqual(finish, art.Action);
        art.Update(0.002f);
        Assert.AreEqual(art.Idle, art.Action);
        art.SetAction(cast);
        art.SetAction("die1");
        art.Update(5);
        Assert.IsTrue(art.Owner.Dead);
    }

    [TestMethod]
    public void RouletteClock_HandsMatchSectors_GateTracksSealRangeAndExit()
    {
        using var game = TestGame.Loaded("cpap-clock.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "EnterMap", PapulatusData.BattleMap);
        var paths = game.PapulatusImages();
        Assert.AreEqual(63, paths.Count(p => p.StartsWith("papulatus/heal/") || p.StartsWith("papulatus/alarm/")));
        foreach (int state in new[] { 1, 2 })
            Assert.AreEqual(16, paths.Count(p => p.StartsWith($"papulatus/gate_{state}/")));
        for (int minute = 0; minute < 720; minute++)
        {
            var (hour, min) = MushTownGame.PapulatusAngles(minute);
            Assert.AreEqual(PapulatusData.RouletteSectorOf(minute), (int)MathF.Floor(hour * 6 / MathF.Tau + 0.00001f));
            Assert.AreEqual(minute % 60 * 6f, min * 180f / MathF.PI, 0.001f);
        }
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = PapulatusData.TimeGateX;
        mover.Y = PapulatusData.TimeGateY;
        Assert.IsNull(game.PapulatusGateFrame());
        Assert.IsFalse(game.TryUsePapulatusTimeGate());
        var room = new PapulatusRoomEvent(PapulatusData.BattleMap, new short[6], [-1, -1, -1, -1, -1, -1], -1, 0, 0, 0, 0, -1, -1, 0, 0,
            RouletteLeftMs: 60000, RouletteMinutes: 150, RoulettePcts: [100, 1, 0, 10, 1, 100]);
        TestGame.Call(game, "ApplyPapulatusRoom", room);
        StringAssert.StartsWith(game.PapulatusGateFrame()!.Image, "papulatus/gate_1/");
        Assert.IsTrue(game.TryUsePapulatusTimeGate());
        mover.X += PapulatusData.TimeGateInteractHalfW + 1;
        Assert.IsFalse(game.TryUsePapulatusTimeGate());
        TestGame.Call(game, "ApplyPapulatusRoom", room with { RouletteSealedMask = 2 });
        StringAssert.StartsWith(game.PapulatusGateFrame()!.Image, "papulatus/gate_2/");
        TestGame.Call(game, "ApplyPapulatusRoom", room with { RouletteSealedMask = 2, RouletteMinutes = 240 });
        StringAssert.StartsWith(game.PapulatusGateFrame()!.Image, "papulatus/gate_1/");
        TestGame.Call(game, "ApplyPapulatusRoom", room with { RouletteLeftMs = 0 });
        Assert.IsNull(game.PapulatusGateFrame());
        mover.X = PapulatusData.TimeGateX;
        Assert.IsFalse(game.TryUsePapulatusTimeGate());
    }

    [TestMethod]
    public void CraneHold_FollowsHead_ThenReleasesOnDeathExitAndDrop()
    {
        using var game = TestGame.Loaded("cpap-hold.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "EnterMap", PapulatusData.BattleMap);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var room = new PapulatusRoomEvent(PapulatusData.BattleMap, new short[6], [0, -1, -1, -1, -1, -1], -1, 0, 0, 0, 0, -1, -1, 0, 0);
        TestGame.Call(game, "ApplyPapulatusRoom", room);
        Assert.IsTrue(game.IsGrabbedByPapulatusCrane);
        Assert.AreEqual((935f, -268f), (mover.X, mover.Y));
        TestGame.Call(game, "ApplyPapulatusRoom", room with { CraneYs = [270, 0, 0, 0, 0, 0] });
        Assert.AreEqual(2f, mover.Y);
        TestGame.Call(game, "ApplyPapulatusRoom", room with { CraneHolders = [-1, -1, -1, -1, -1, -1] });
        Assert.IsFalse(game.IsGrabbedByPapulatusCrane);
        TestGame.Call(game, "ApplyPapulatusRoom", room);
        TestGame.Get<CombatSession>(game, "_combat").Death.Die(0, 179);
        Assert.IsFalse(game.IsGrabbedByPapulatusCrane);
        TestGame.Call(game, "EnterMap", PapulatusData.LobbyMap);
        Assert.IsNull(game.PapulatusRoomState);
    }

    [TestMethod]
    public void LaserAndCrane_WzTimingOriginsAndClosing()
    {
        using var game = TestGame.Loaded("cpap-rays.png", new CharaSlot { Level = 200 });
        var paths = game.PapulatusImages();
        var parts = TestGame.Get<Dictionary<(int, string), UiFramesData>>(game, "_cpapLasers");
        foreach (int type in new[] { 0, 1 })
        {
            foreach (string part in new[] { "activate", "repeat_back", "repeat", "repeat_front", "deactivate", "blocked" })
            {
                var seq = parts[(type, part)];
                Assert.IsTrue(seq.Frames.All(f => paths.Contains(f.Image)));
                Assert.AreSame(seq.Frames[0], MushTownGame.PapulatusFrame(seq, seq.Frames[0].Delay - 1, 0));
                Assert.AreSame(seq.Frames[1], MushTownGame.PapulatusFrame(seq, seq.Frames[0].Delay, 0));
                int duration = seq.Frames.Sum(f => f.Delay);
                Assert.IsNull(MushTownGame.PapulatusFrame(seq, duration, -1));
                Assert.AreSame(seq.Frames[0], MushTownGame.PapulatusFrame(seq, duration, 0));
            }
        }
        var front = TestGame.Get<UiFramesData>(game, "_cpapTweezerHoldFront");
        Assert.AreSame(front.Frames[7], MushTownGame.PapulatusFrame(front, 1400, 7));
        Assert.AreSame(front.Frames[12], MushTownGame.PapulatusFrame(front, 1900, 7));
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "EnterMap", PapulatusData.BattleMap);
        var room = new PapulatusRoomEvent(PapulatusData.BattleMap, new short[6], [-1, -1, -1, -1, -1, -1], 2, 0, 215, 300, 913, 0, -1, 0, 0);
        TestGame.Call(game, "ApplyPapulatusRoom", room);
        TestGame.Set(game, "_timeMs", 600d);
        var turn = room with { LaserAngle0 = 30, LaserAngle1 = 205 };
        TestGame.Call(game, "ApplyPapulatusRoom", turn);
        Assert.AreEqual(0, TestGame.Get<int>(game, "_cpapLaserAt"));
        TestGame.Call(game, "ApplyPapulatusRoom", turn with { LaserPair = -1 });
        Assert.AreEqual(turn, TestGame.Get<PapulatusRoomEvent?>(game, "_cpapClosingLaser"));
        TestGame.Set(game, "_timeMs", 1000d);
        TestGame.Call(game, "DrawPapulatusMechanisms");
        Assert.AreEqual(turn, TestGame.Get<PapulatusRoomEvent?>(game, "_cpapClosingLaser"));
        TestGame.Call(game, "UpdatePapulatusCraneHold", 16f);
        Assert.IsNull(TestGame.Get<PapulatusRoomEvent?>(game, "_cpapClosingLaser"));
    }

    [TestMethod]
    public void LightWindows_StepOncePerWorldUpdate()
    {
        using var game = TestGame.Loaded("cpap-windows.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "EnterMap", PapulatusData.BattleMap);
        var world = TestGame.Get<GameObject>(game, "_world");
        var reactors = TestGame.Get<MapSession>(game, "_mapSession").Reactors;
        var first = reactors.Single(r => r.Reactor.Id == 2208005);
        var second = reactors.Single(r => r.Reactor.Id == 2208007);
        Assert.AreEqual((420, 360), (first.Delays.Sum(), second.Delays.Sum()));
        for (int tick = 1; tick <= 42; tick++)
        {
            TreeUpdate.UpdateObject(world, 0.01f);
            Assert.AreEqual((tick / 6 % 7, tick / 6 % 6), (first.Frame, second.Frame));
            Assert.AreEqual((tick % 6 * 10f, tick % 6 * 10f), (first.Timer, second.Timer));
        }
    }
}
