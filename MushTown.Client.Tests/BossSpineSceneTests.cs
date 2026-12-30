using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class BossSpineSceneTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    private static Texture2D FirstPage(BossSpineRig rig) =>
        ((Dictionary<string, Texture2D>)typeof(BossSpineRig).GetField("_textures", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(rig)!).Values.First();

    // The arm spawn wiring (T-20261222101454): the Spawn's facing lands on the view,
    // a regenerated arm opens with regen (no generic fade) and ends back at stand,
    // and a 0-height arm rig anchors at its setup top while 8800107 keeps its
    // exported 230 height.
    [TestMethod]
    public void ArmSpawn_FacingRegenOpeningAndFallbackHeight()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");

        TestGame.Call(game, "ApplySpawnFull", 910001, 8800103, -40f, -64f, 10500000000L, 10500000000L, false, "regen", 0);
        var regen = mobs[910001];
        Assert.AreEqual("regen", regen.Action);
        Assert.AreEqual("01_Arm_arm_create", regen.Spine!.AnimationName);
        Assert.IsFalse(regen.FadeIn, "the authored shaping replaces the generic spawn fade");
        Assert.AreEqual(1f, regen.FadeAlpha, 1e-6f);
        Assert.IsFalse(regen.FacingRight, "the left arm faces left");
        Assert.IsTrue(regen.BodyHeight > 300, $"the 0-height arm rig falls back to its setup top: {regen.BodyHeight}");
        TestGame.Call(game, "ApplyMove", 910001, -40f, -64f, false);
        TestGame.Call(game, "ApplyMove", 910001, -40f, -64f, false);
        Assert.AreEqual("regen", regen.Action, "the server's Moves of a standing arm do not cut the shaping");
        regen.Update(2.1f);
        Assert.AreEqual("stand", regen.Action, "the shaping ends back at the idle");

        TestGame.Call(game, "ApplySpawnFull", 910002, 8800107, 60f, -64f, 10500000000L, 10500000000L, true, "", 0);
        var open = mobs[910002];
        Assert.IsTrue(open.FacingRight, "the right arm faces right");
        Assert.AreEqual("stand", open.Action, "the opening spawn plays no create");
        Assert.IsTrue(open.FadeIn, "an ordinary spawn keeps the generic 1 s fade");
        Assert.AreEqual(230.37f, open.BodyHeight, 0.05f, "8800107 keeps its exported skeleton height");
    }

    // A mob leaving without dying (T-20261222110325): ApplyMobTake drops only the mob view
    // (and its marks/dots), at once, no death anim — a ground drop sharing the uid (mob and
    // drop uids are separate counters) stays. The MobTake frame decodes onto that path:
    // a Take MobEvent, never a hit.
    [TestMethod]
    public void MobTake_RemovesOnlyTheMobView_SameUidDropSurvives()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var drops = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops");
        var marks = TestGame.Get<Dictionary<int, int>>(game, "_markStacks");
        var dots = TestGame.Get<Dictionary<int, List<int>>>(game, "_mobDots");

        const int uid = 910010;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800103, -40f, -64f, 10500000000L, 10500000000L, false, "", 0);
        TestGame.Call(game, "ApplyDropSpawn", uid, 0f, 86f, 0f, 40f, "etc", DropKind.Item, ItemData.EyeOfFire, 1, 0L, false, null, -1);
        marks[uid] = 3;
        dots[uid] = new List<int> { 7 };
        Assert.IsTrue(mobs.ContainsKey(uid));
        Assert.IsTrue(drops.ContainsKey(uid), "the same-uid drop view stands beside the mob view");

        TestGame.Call(game, "ApplyMobTake", uid);
        Assert.IsFalse(mobs.ContainsKey(uid), "the mob view goes at once (stage 3's cleared arm)");
        Assert.IsFalse(marks.ContainsKey(uid), "its stacks go with it");
        Assert.IsFalse(dots.ContainsKey(uid), "its DoT icons go with it");
        Assert.IsTrue(drops.ContainsKey(uid), "the same-uid drop is not the mob's business: it stays");

        TestGame.Call(game, "ApplyMobTake", uid); // a second take for a view already gone: no-op, no throw
        Assert.IsTrue(drops.ContainsKey(uid));
    }

    // The wire side of the same path: NetClient decodes a MobTake frame (63: int uid, int map)
    // as a Take MobEvent on the mob queue — not a hit, not a drop take.
    [TestMethod]
    public void MobTakeFrame_DecodesAsTakeNotHit()
    {
        using var client = new NetClient(_ => { });
        var frame = new byte[9];
        frame[0] = Net.MobTake;
        BitConverter.GetBytes(4242).CopyTo(frame, 1);
        BitConverter.GetBytes(280030000).CopyTo(frame, 5);
        typeof(NetClient).GetMethod("Enqueue", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(client, new object[] { frame });
        Assert.IsTrue(client.TryTakeMob(out var e), "the take lands on the mob queue");
        Assert.IsTrue(e.Take);
        Assert.IsFalse(e.Spawn);
        Assert.AreEqual(4242, e.Uid);
        Assert.AreEqual(280030000, e.Map);
        Assert.AreEqual(0L, e.Damage, "a take carries no damage (no hit, no exp)");
    }

    // An entry snapshot caught mid-regen (T-20261222174839): the spawn poses the
    // regen shaping at the ms already played (700 ms into the 2 s shaping), then
    // runs on and ends back at the idle — never replayed from zero.
    [TestMethod]
    public void SnapshotRegenSpawn_PosesAtProgress_ThenEndsAtStand()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");

        TestGame.Call(game, "ApplySpawnFull", 910020, 8800103, -40f, -64f, 10500000000L, 10500000000L, false, "regen", 700);
        var arm = mobs[910020];
        Assert.AreEqual("regen", arm.Action);
        Assert.AreEqual(0.7f, arm.Spine!.Time, 0.01f, "posed 700 ms into the shaping");
        Assert.IsFalse(arm.FadeIn, "the authored shaping replaces the generic spawn fade");
        arm.Update(1.5f); // past the 2 s shaping
        Assert.AreEqual("stand", arm.Action, "the shaping runs out into the idle");
    }

    // The wire side (T-20261222174839): GameServer's MobSpawn frame carries the
    // regen progress after the first-action string, and NetClient decodes it
    // onto the MobEvent. A pre-change frame (ends at the string) decodes with 0.
    [TestMethod]
    public void MobSpawnFrame_CarriesRegenProgress_OldFrameReadsZero()
    {
        var frameOf = typeof(GameServer).GetMethod("MobSpawnFrame", BindingFlags.NonPublic | BindingFlags.Static)!;
        var spawn = new MobWorld.Spawn(4242, 8800103, 280030000, 10f, 86f, 10500000000L, 10500000000L, true, "regen", 700);
        var frame = (byte[])frameOf.Invoke(null, new object[] { spawn })!;
        var payload = frame.AsSpan(4).ToArray(); // strip the length header: Enqueue takes the payload

        using var client = new NetClient(_ => { });
        typeof(NetClient).GetMethod("Enqueue", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(client, new object[] { payload });
        Assert.IsTrue(client.TryTakeMob(out var e), "the spawn lands on the mob queue");
        Assert.IsTrue(e.Spawn);
        Assert.AreEqual("regen", e.FirstAction);
        Assert.AreEqual(700, e.RegenElapsedMs, "the progress rides the frame");
        Assert.IsTrue(e.FacingRight);

        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms))
        {
            w.Write(Net.MobSpawn);
            w.Write(4243); w.Write(8800104); w.Write(280030000);
            w.Write(10f); w.Write(86f); w.Write(10500000000L); w.Write(10500000000L);
            w.Write((byte)0); w.Write("");
        }
        typeof(NetClient).GetMethod("Enqueue", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(client, new object[] { ms.ToArray() });
        Assert.IsTrue(client.TryTakeMob(out var old));
        Assert.AreEqual(0, old.RegenElapsedMs, "a frame ending at the string reads as not started");
    }

    // The wire side of the platform switch (T-20261220213448): a BossPlatforms
    // frame decodes onto its event (map + shown), like BossState.
    [TestMethod]
    public void BossPlatformsFrame_DecodesAsShownFlag()
    {
        var frame = (byte[])typeof(Net).GetMethod("Frame", new[] { typeof(IWorldEvent) })!
            .Invoke(null, new object[] { new BossPlatformsEvent(280030000, true) })!;
        var payload = frame.AsSpan(4).ToArray(); // strip the length header: Enqueue takes the payload
        using var client = new NetClient(_ => { });
        typeof(NetClient).GetMethod("Enqueue", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(client, new object[] { payload });
        Assert.IsTrue(client.TryTake<BossPlatformsEvent>(out var e), "the platforms event lands on the world queue");
        Assert.AreEqual(280030000, e.Map);
        Assert.IsTrue(e.Shown);
    }

    // The side platforms (T-20261220213448): loading 280030000 leaves them DOWN
    // (user decision: normally there are none), SetPlatforms(true) stands the 18
    // layer-5 segments and their objs again, and false takes them out. The map's
    // spawn point stands on a platform segment, so at load the SpawnGround is
    // recomputed onto the floor and Spawn() puts the player there, not in the
    // air. A mover
    // standing on a platform segment when it goes finds no ground there and
    // falls to the floor (the existing fall physics on the live foothold list).
    [TestMethod]
    public void ZakumPlatforms_HiddenAtLoad_ShownBySetPlatforms_PlayerFallsWhenTheyGo()
    {
        _ = AssetsDir();
        var chara = new CharaSlot { Name = "hero" };
        using var game = TestGame.Loaded("zakum-platforms.png", chara);
        TestGame.Call(game, "LoadQuestData"); // the npc art LoadMapData reads (the DropWiringTests altar pattern)
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var map = session.Map;
        Assert.AreEqual(3, map.Footholds.Count, "at load only the floor and the two end walls stand (no side platforms)");
        Assert.AreEqual(0, map.Objs.Count(o => o.Layer == 5), "and no platform objs are drawn");

        // The spawn path: the file's spawn ground was a platform segment (hidden
        // at load), so Commit recomputed it onto the live floor and Spawn() puts
        // the player standing on that floor, never on the removed segment.
        Assert.IsFalse(session.IsPlatformSegment(session.SpawnGround), "the spawn ground is not a hidden platform segment");
        Assert.AreNotEqual(5, session.SpawnGround.Layer, "the spawn ground is not a layer-5 platform");
        Assert.AreEqual(86, SceneMath.FootholdY(session.SpawnGround, map.Info.SpawnX), "the spawn ground is the floor");
        TestGame.Call(game, "Spawn");
        var spawned = TestGame.Get<PlayerMover>(game, "_mover");
        Assert.AreSame(session.SpawnGround, spawned.Ground, "Spawn() stands him on the recomputed live ground");
        Assert.AreEqual(86f, spawned.Y, 0.01f, "he stands on the floor at spawn, not in the air");

        session.SetPlatforms(true);
        Assert.AreEqual(21, map.Footholds.Count, "shown: the 18 platform segments are back");
        Assert.AreEqual(18, map.Objs.Count(o => o.Layer == 5), "and their 18 objs");
        Assert.IsNotNull(SceneMath.StepTo(map.Footholds, -400, -19), "a left top segment holds feet at -400,-19");

        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = -400;
        mover.Y = -19;
        mover.Ground = SceneMath.StepTo(map.Footholds, -400, -19);
        TestGame.Call(game, "ApplyBossPlatforms", new BossPlatformsEvent(280030000, false)); // the real handler: lists + the stale-Ground clear
        Assert.AreEqual(3, map.Footholds.Count, "gone again");
        Assert.IsNull(SceneMath.StepTo(map.Footholds, -400, -19), "no ground where the platform was");
        Assert.IsNull(mover.Ground, "the handler cleared the stale platform Ground (else he would stand on air)");
        for (int i = 0; i < 600 && mover.Y < 86; i++) mover.Update(1f / 60); // step the mover directly, like MoverTests
        Assert.AreEqual(86f, mover.Y, 0.01f, "the player falls to the floor when his platform goes");
        Assert.IsNotNull(mover.Ground, "and lands on the floor");
    }

    [TestMethod]
    public void ApplySpawn_LoadsTheRig_AndAMapSwitchDisposesItsPages()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900001;
        TestGame.Call(game, "ApplySpawn", uid, 8800102, -331f, -19f, 2100000000L, 2100000000L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        Assert.IsTrue(mobs.TryGetValue(uid, out var mob), "the staged Spine mob was not added");
        Assert.AreEqual("stand", mob!.Action, "no hit1 is required: the mob starts on its Idle");
        Assert.AreEqual(460f, mob.BodyWidth);
        Assert.AreEqual(401f, mob.BodyHeight, 1e-2f);
        Assert.IsNotNull(mob.Spine);
        Assert.AreEqual("01_stand", mob.Spine!.AnimationName);
        mob.SetAction("hit1"); // 8800102 has no hit1: this must keep the current action
        Assert.AreEqual("stand", mob.Action);
        mob.SetSpinePage("4");
        mob.SetSpineSlot("L_arm", false);

        var rigs = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines");
        Assert.AreEqual(1, rigs.Count);
        var rig = rigs.Values.Single();
        Assert.AreEqual(460f, rig.Data.Width, 1e-4f);
        Assert.AreEqual(22, rig.PageCount);
        Assert.IsTrue(rig.PageBytes > 20 * 1024 * 1024, $"pages were only {rig.PageBytes} bytes");
        Assert.IsTrue(rig.HasLook("3"));
        Assert.IsTrue(rig.HasLook("4"));
        Assert.IsFalse(rig.HasLook("5"));
        var page = FirstPage(rig);

        TestGame.Call(game, "TravelTo", 410013608);
        Assert.AreEqual(0, rigs.Count, "the old map's rig stayed cached");
        Assert.IsFalse(mobs.ContainsKey(uid), "the old map's mob stayed in the view");
        Assert.AreEqual(0, rig.PageCount);
        Assert.IsTrue(page.IsDisposed, "the old map's page texture was not disposed");
    }

    // The arm's slam (T-20261222220524): the world's MobActionEvent plays skill1, the animation's "effect" event starts the ground circle of this arm's place (the x of
    // zakum-attacks-split 1.2, from the arm origin), no side is mirrored, a Move at the same place does not cut the action, and it ends back at the idle.
    [TestMethod]
    public void ArmSlam_PlaysTheGroundCircleAtTheArmsPlace()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var events = TestGame.Get<EventRouter>(game, "_events");
        float[] circleX = { -100, -224, -349, -475, 48, 191, 337, 484 }; // arms 1..8

        for (int i = 0; i < 8; i++)
        {
            int uid = 910100 + i;
            TestGame.Call(game, "ApplySpawnFull", uid, 8800103 + i, 10f, 86f, 10500000000L, 10500000000L, i >= 4, "", 0);
            events.Route(new IWorldEvent[] { new MobActionEvent(uid, "skill1") });
            var arm = mobs[uid];
            Assert.AreEqual("03_Arm_arm_attack01_15", arm.Spine!.AnimationName);
            arm.Update(0);
            arm.Update(0.5f);
            Assert.AreEqual("attack_01_effect", arm.EffectName, $"arm {i + 1}");
            var effect = arm.Effect!;
            int slot = effect.Data.Slots.FindIndex(s => s.Name == "03_Circle");
            Assert.IsNotNull(effect.Attachments[slot], $"arm {i + 1}: the circle shows at 0.5 s");
            Assert.AreEqual(circleX[i], effect.Bones[effect.Data.Slots[slot].Bone].X, 5f, $"arm {i + 1}");
            Assert.IsFalse(GameMobsFlips(arm), $"arm {i + 1}: the effect is not mirrored");

            TestGame.Call(game, "ApplyMove", uid, 10f, 86f, i >= 4);
            TestGame.Call(game, "ApplyMove", uid, 10f, 86f, i >= 4);
            TestGame.Call(game, "ApplyMove", uid, 10f, 86f, i >= 4);
            Assert.AreEqual("skill1", arm.Action, "the Moves of a standing arm leave the action alone");
            arm.Update(2.5f);
            Assert.AreEqual("stand", arm.Action);
        }
    }

    // Single player (T-20261222220524): the local world raises the action, the local tick routes it to the arm, and the Moves of the same ticks leave it playing.
    [TestMethod]
    public void LocalWorld_PlayMobAction_PlaysOnTheArm()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var save = new SaveData();
        save.Slots[0] = new CharaSlot { Name = "hero" };
        TestGame.Get<CharaSession>(game, "_session").Save = save;
        TestGame.Get<CharaSession>(game, "_session").Slot = 0;
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        Assert.IsTrue(world.TryAltarSacrifice(280030000, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(280030000);
        TestGame.Call(game, "TickLocalWorld", 1000, true); // the body and the eight arms arrive on this tick
        var (uid, arm) = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Single(m => m.Value.Mob == 8800103);

        world.PlayMobAction(uid, "skill1");
        for (int i = 0; i < 3; i++) TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual("skill1", arm.Action);
    }

    private static bool GameMobsFlips(MobArt m) => MushTownGame.MobFlips(m).Effect;

    // Single player on the Zakum battle map, the body and the eight arms there.
    private static MushTownGame GameWithZakumArms()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        try
        {
            TestGame.EmptyInput(game);
            game.RunOneFrame();
            var save = new SaveData();
            save.Slots[0] = new CharaSlot { Name = "hero" };
            TestGame.Get<CharaSession>(game, "_session").Save = save;
            TestGame.Get<CharaSession>(game, "_session").Slot = 0;
            TestGame.Call(game, "LoadQuestData");
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", 280030000);
            TestGame.Call(game, "StartLocalWorld");
            var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
            Assert.IsTrue(world.TryAltarSacrifice(280030000, 10, 86, "etc", ItemData.EyeOfFire, 1));
            world.SummonBossBody(280030000);
            TestGame.Call(game, "TickLocalWorld", 1000, true); // the body and the eight arms arrive on this tick
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    // Held by an arm that the fight takes away whole (no death of it is seen), the client lets itself go (T-20261222220539).
    [TestMethod]
    public void Held_TheArmIsTakenAway_HeIsFree()
    {
        using var game = GameWithZakumArms();
        int uid = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").First(m => m.Value.Mob == 8800103).Key;

        TestGame.Call(game, "ApplyGrab", new GrabEvent(280030000, uid, 0));
        TestGame.Call(game, "HoldInHand");
        Assert.AreEqual(uid, TestGame.Get<int>(game, "_heldBy"), "the arm stands: still held");
        TestGame.Call(game, "ApplyMobTake", uid);
        TestGame.Call(game, "HoldInHand");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_heldBy"));
    }

    // In an arm's hand he only drinks potions: no NPC dialogue, and the pickup key asks for nothing (T-20261222220539).
    [TestMethod]
    public void Held_NoNpcDialogue_AndNoPickup()
    {
        using var game = GameWithZakumArms();
        TestGame.Call(game, "LoadDollAssets", new List<int>()); // the frame step reads the body actions' times
        TestGame.Call(game, "RefreshStats");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        TestGame.Call(game, "ApplyDropSpawn", 8001, mover.X, mover.Y, mover.X, mover.Y, "etc", DropKind.Item, ItemData.EyeOfFire, 1, 0L, false, null, -1);
        var drop = TestGame.Get<Dictionary<int, DropArt>>(game, "_drops")[8001];
        drop.State = DropState.Resting;
        int uid = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").First(m => m.Value.Mob == 8800103).Key;
        var sent = TestGame.Get<HashSet<int>>(game, "_pickupSent");
        var z = new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.Z);
        game.Input.Install(new() { ["Z"] = "Pickup" });
        void PressPickup()
        {
            game.Input.Poll(default, default, false, false, 0);
            game.Input.Poll(z, default, false, false, 0);
            TestGame.Call(game, "UpdateWorld", 1f / 60, 1000f / 60, z, false);
        }

        TestGame.Call(game, "OpenTalk", 9000000, true);
        Assert.AreEqual(9000000, TestGame.Get<int>(game, "_talkNpc"));
        TestGame.Call(game, "ApplyGrab", new GrabEvent(280030000, uid, 0));
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "the open dialogue closes when the hand takes him");
        TestGame.Call(game, "OpenTalk", 9000000, true);
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "held: no dialogue");
        PressPickup();
        Assert.AreEqual(0, sent.Count, "held: no pickup");

        TestGame.Call(game, "ApplyGrab", new GrabEvent(280030000, 0, 0));
        (mover.X, mover.Y) = (drop.X, drop.Y); // the hand had lifted him up
        PressPickup();
        CollectionAssert.AreEqual(new[] { 8001 }, sent.ToList(), "free again");
        TestGame.Call(game, "OpenTalk", 9000000, true);
        Assert.AreEqual(9000000, TestGame.Get<int>(game, "_talkNpc"));
    }

    // T-20261222220526, single player: the world starts the waves itself, and the slam that lands on the player takes his whole max HP past Magic Guard.
    [TestMethod]
    public void LocalWorld_ArmSlam_KillsThePlayerInTheCircle_PastMagicGuard()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (chara, mover) = EnterSlamFight(game);
        long hp = chara.Hp, mp = chara.Mp;
        var slamming = FirstSlam(game);
        mover.X = 10 + BossFight.SlamCircleX(slamming.Mob - 8800103);

        for (int i = 0; i < 16; i++) TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual(hp, chara.Hp, "1.6 s: not yet");
        TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual(0, chara.Hp);
        Assert.AreEqual(mp, chara.Mp, "Magic Guard pays none of it");
        Assert.IsTrue(TestGame.Get<CombatSession>(game, "_combat").Death.Dead);
    }

    // An arm bound in the middle of its slam: its circle and hand go at once, the arm is back at its idle, and the player in the circle is not hit.
    [TestMethod]
    public void LocalWorld_ArmBoundMidSlam_DropsTheCircle_AndNoHit()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (chara, mover) = EnterSlamFight(game);
        long hp = chara.Hp;
        var slamming = FirstSlam(game);
        var (uid, _) = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Single(m => m.Value == slamming);
        mover.X = 10 + BossFight.SlamCircleX(slamming.Mob - 8800103);
        slamming.Update(0.5f);
        Assert.AreEqual("attack_01_effect", slamming.EffectName);

        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var lives = (IEnumerable<Mob>)typeof(MobWorld).GetProperty("Lives", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(world)!;
        foreach (var arm in lives.Where(m => m.MobId != 8800102))
            arm.Statuses.Add(MobStatusKind.Bind, WzSkillData.ErdaNova, 10000); // every arm: no later wave comes to muddy the check
        for (int i = 0; i < 20; i++) TestGame.Call(game, "TickLocalWorld", 100, true);

        Assert.IsNull(slamming.Effect);
        Assert.AreEqual("stand", slamming.Action);
        Assert.AreEqual("02_Arm_arm_stand", slamming.Spine!.AnimationName);
        Assert.AreEqual(hp, chara.Hp, $"arm {uid} hits nobody");
    }

    // A destroyed arm's slam vanishes with the hit that kills it.
    [TestMethod]
    public void ArmDestroyedMidSlam_DropsTheCircle()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        const int uid = 910300;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800103, 10f, 86f, 10500000000L, 10500000000L, false, "", 0);
        TestGame.Get<EventRouter>(game, "_events").Route(new IWorldEvent[] { new MobActionEvent(uid, "skill1") });
        var arm = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        arm.Update(0);
        arm.Update(0.5f);
        Assert.IsNotNull(arm.Effect);

        TestGame.Call(game, "ApplyHit", uid, 10500000000L, 0L, false, 0L, 0, false, true, 0, false);
        Assert.IsNull(arm.Effect);
        Assert.AreEqual("die1", arm.Action);

        // Its slam taken after its death (over the net) is ignored: die1 plays to its end and the arm goes.
        TestGame.Get<EventRouter>(game, "_events").Route(new IWorldEvent[] { new MobActionEvent(uid, "skill1") });
        Assert.AreEqual("die1", arm.Action);
        arm.Update(60f);
        Assert.IsTrue(arm.Owner.Dead);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        MobArt.CollectDead(mobs, TestGame.Get<GameObject>(game, "_world"), TestGame.Get<Dictionary<int, int>>(game, "_markStacks"), TestGame.Get<Dictionary<int, List<int>>>(game, "_mobDots"));
        Assert.IsFalse(mobs.ContainsKey(uid));
    }

    // A share attack on the player: that share of the max HP, none of it from MP. Ethereal Form (active) blocks it; the second after a touch or a dodge (passive) does not, and such a hit
    // starts no second; and not for another map.
    [TestMethod]
    public void FixedHurt_TakesTheShare_PastThePassiveInvincibility_NotTheActive()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (chara, _) = EnterSlamFight(game);
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        var events = TestGame.Get<EventRouter>(game, "_events");
        long max = chara.Hp, mp = chara.Mp, share = max * 30 / 100;
        long Slam(int map = 280030000) // a slam on the full-HP player: the HP it took
        {
            chara.Hp = max;
            events.Route(new IWorldEvent[] { new FixedHurtEvent(map, 30) });
            return max - chara.Hp;
        }

        Assert.AreEqual(share, Slam());
        Assert.IsFalse(combat.Hurt.Invincible, "it starts no passive invincibility");
        Assert.AreEqual(share, Slam(), "so the next one lands too");
        Assert.AreEqual(mp, chara.Mp);

        foreach (bool dodge in new[] { false, true })
        {
            combat.Hurt.Clear();
            if (dodge) combat.Hurt.Dodge();
            else combat.Hurt.Apply(chara, 1); // a touch of a body
            combat.Hurt.Tick();
            int left = combat.Hurt.LeftFrames;
            Assert.AreEqual(share, Slam(), dodge ? "just dodged a touch" : "just touched");
            Assert.AreEqual(left, combat.Hurt.LeftFrames, "the second of the touch runs on as it was");
        }

        combat.Hurt.Clear();
        combat.Fighter.TimedBuffs[WzSkillData.EtherealForm] = (3000f, 3000f);
        Assert.AreEqual(0, Slam(), "Ethereal Form");
        combat.Fighter.TimedBuffs.Clear();
        Assert.AreEqual(0, Slam(map: 211042300), "a slam of a map he left");
    }

    // The ground fire (T-20261222220528): 40% of the max HP, none of it from MP, never dodged; the second after a touch blocks it and it starts one, and Ethereal Form blocks it.
    [TestMethod]
    public void FlameTouch_Takes40Percent_AndThePassiveInvincibilityBlocksIt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (chara, _) = EnterSlamFight(game);
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        const int uid = 910400;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800117, -60f, 86f, 1000000000L, 1000000000L, false, "", 0);
        long max = chara.Hp, mp = chara.Mp;
        long Burn() // the HP one burn took from the full-HP player
        {
            chara.Hp = max;
            TestGame.Call(game, "ApplyHurt", 1000L, uid, 8800117, (double?)0.0, (PlayerStatus?)null, 0); // a roll of 0 would dodge a mob's touch
            return max - chara.Hp;
        }

        Assert.AreEqual(max * 40 / 100, Burn());
        Assert.AreEqual(mp, chara.Mp, "Magic Guard pays none of it");
        Assert.IsTrue(combat.Hurt.Invincible, "it starts the passive second");
        Assert.AreEqual(0, Burn(), "and the passive second blocks it");
        combat.Hurt.Clear();
        combat.Fighter.TimedBuffs[WzSkillData.EtherealForm] = (3000f, 3000f);
        Assert.AreEqual(0, Burn(), "Ethereal Form");
    }

    // Single player: the flame comes after 70 s and burns the one on the floor by itself.
    [TestMethod]
    public void LocalWorld_TheFlameBurnsThePlayerOnTheFloor()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (chara, _) = EnterSlamFight(game);
        long max = chara.Hp;
        for (int i = 0; i < 699; i++) TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual(max, chara.Hp, "69.9 s: no flame yet");
        TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual(max, chara.Hp, "it appears");
        TestGame.Call(game, "TickLocalWorld", 100, true);
        Assert.AreEqual(max - max * 40 / 100, chara.Hp);
    }

    // An arm bound in the middle of its clap: the warning line and the hands go at once, as with the slam.
    [TestMethod]
    public void ArmBoundMidClap_DropsTheWarning()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        const int uid = 910500;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800108, 10f, 86f, 10500000000L, 10500000000L, false, "", 0);
        TestGame.Get<EventRouter>(game, "_events").Route(new IWorldEvent[] { new MobActionEvent(uid, "skill3") });
        var arm = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        arm.Update(0);
        arm.Update(0.5f);
        Assert.AreEqual("04_Arm_attack01-01", arm.EffectName);

        arm.SetBound(true);
        Assert.IsNull(arm.Effect);
        Assert.AreEqual("stand", arm.Action);
    }

    // The body's stage 3 pictures (T-20261222220533), from the local world: the box and the rock appear where told, their frames were loaded at the body's spawn (live play has no load on
    // read), each plays its frames once and goes (3.24 s and 2.4 s); a uid that is not on this screen shows nothing.
    [TestMethod]
    public void LocalWorld_AreaWarnings_PlayOnceAndGo()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        EnterSlamFight(game);
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        world.SummonBossBody(280030000);
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        var (uid, body) = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Single(m => m.Value.Mob == 8800102);
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        foreach (var frame in body.Data.AreaWarnings!.SelectMany(w => w.Frames))
            Assert.IsTrue(textures.ContainsKey(frame.Image), frame.Image);
        var shown = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings");
        var tree = TestGame.Get<GameObject>(game, "_world");

        world.PlayAreaWarning(uid, "attack7", -300, 86);
        world.PlayAreaWarning(uid, "attack8", 200, 86);
        world.PlayAreaWarning(uid + 1000, "attack8", 0, 86);
        TestGame.Call(game, "TickLocalWorld", 100, true);
        CollectionAssert.AreEqual(new (float, float, int)[] { (-300, 86, 36), (200, 86, 20) }, shown.Select(a => (a.X, a.Y, a.Frames.Count)).ToArray());

        TreeUpdate.UpdateObject(tree, 2.39f);
        TestGame.Call(game, "CollectDeadAreaWarnings");
        Assert.AreEqual(2, shown.Count);
        TreeUpdate.UpdateObject(tree, 0.02f);
        TestGame.Call(game, "CollectDeadAreaWarnings");
        Assert.AreEqual(36, shown.Single().Frames.Count, "the rock is over at 2.4 s, the box still stands");
        TreeUpdate.UpdateObject(tree, 0.84f);
        TestGame.Call(game, "CollectDeadAreaWarnings");
        Assert.AreEqual(0, shown.Count);
    }

    // The slam's words (T-20261222220534) show with its box, in the frame and in the chat; a bind on the body takes the box, the rocks and the words.
    [TestMethod]
    public void TheSlamsWords_ShowWithItsBox_AndABindTakesThemAll()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        const int uid = 910700;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800102, 10f, 86f, 56700000000L, 11340000000L, false, "", 0);
        var events = TestGame.Get<EventRouter>(game, "_events");
        var shown = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings");
        var speak = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid].Data.Attacks!.Single(a => a.Action == 7).Speak!;

        events.Route(new IWorldEvent[] { new AreaWarningEvent(uid, "attack8", 200, 86) });
        Assert.IsNull(TestGame.Call(game, "CurrentNotice"), "the rocks say nothing");
        events.Route(new IWorldEvent[] { new AreaWarningEvent(uid, "attack7", -300, 86) });
        Assert.AreEqual(speak, TestGame.Call(game, "CurrentNotice"));
        Assert.AreEqual(2, shown.Count);

        events.Route(new IWorldEvent[] { new MobDotEvent(uid, WzSkillData.ErdaNova, true) });
        Assert.AreEqual(0, shown.Count, "the ground is clear");
        Assert.IsNull(TestGame.Call(game, "CurrentNotice"));
    }

    // Single player, the real fight at 20% (T-20261222220534): the slam comes with its box and words, the body jumps and lands; after the dive it is by the player on the screen too.
    [TestMethod]
    public void LocalWorld_Stage3_TheBodySlams_AndComesOutByThePlayer()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var (_, mover) = EnterSlamFight(game);
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        world.SummonBossBody(280030000);
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        var (uid, view) = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Single(m => m.Value.Mob == 8800102);
        var mobs = (IEnumerable<Mob>)typeof(MobWorld).GetField("_lives", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(world)!;
        var body = mobs.Single(m => m.Uid == uid);
        body.Hp = body.MaxHp / 5;
        TestGame.Get<CombatSession>(game, "_combat").Fighter.TimedBuffs[WzSkillData.EtherealForm] = (60000f, 60000f); // the slam does not end the test

        var played = new List<string>();
        for (int i = 0; i < 200 && view.Action != "skillAfter7"; i++)
        {
            TestGame.Call(game, "TickLocalWorld", 100, true);
            if (played.Count == 0 || played[^1] != view.Action) played.Add(view.Action);
            if (view.Action == "attack7") Assert.IsNotNull(TestGame.Call(game, "CurrentNotice"));
        }
        CollectionAssert.IsSubsetOf(new[] { "attack7", "attackAfter7", "attack9", "skillAfter7" }, played);
        Assert.AreEqual(mover.X, view.X, "the view is at the new place at once");
    }

    // The body's jump and dig (T-20261222220533): the animation ends with no body to see and stays so (a Move does not bring it back) until it is told to land or come out, and then it is
    // back at its idle.
    [TestMethod]
    public void Body_StaysGone_UntilItLandsOrComesOut()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        const int uid = 910600;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800102, 10f, 86f, 56700000000L, 56700000000L, false, "", 0);
        var events = TestGame.Get<EventRouter>(game, "_events");
        var body = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];

        foreach (var (leave, gone, back, shown) in new[]
        {
            ("attack7", "03_jump_start", "attackAfter7", "04_jump_end"),
            ("attack9", "05_teleport_down", "skillAfter7", "05_teleport_up"),
        })
        {
            events.Route(new IWorldEvent[] { new MobActionEvent(uid, leave) });
            body.Update(5f);
            TestGame.Call(game, "ApplyMove", uid, 200f, 86f, false);
            body.Update(5f);
            Assert.AreEqual(leave, body.Action);
            Assert.AreEqual(gone, body.Spine!.AnimationName);
            Assert.AreEqual(200f, body.X, "it moves while it is gone");

            events.Route(new IWorldEvent[] { new MobActionEvent(uid, back) });
            Assert.AreEqual(shown, body.Spine.AnimationName);
            body.Update(5f);
            Assert.AreEqual("stand", body.Action);
        }
    }

    // Stage 3 cuts the body's charge off (the world sends stand): the explosion's effect, already running, goes with it.
    [TestMethod]
    public void Body_ChargeCutOff_DropsItsEffect()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        const int uid = 910700;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800102, 10f, 86f, 56700000000L, 56700000000L, false, "", 0);
        var events = TestGame.Get<EventRouter>(game, "_events");
        var body = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        events.Route(new IWorldEvent[] { new MobActionEvent(uid, "attack4") });
        Assert.IsTrue((bool)TestGame.Call(game, "PlaySpineEffect", uid, "body_attack", "bust_1")!);

        events.Route(new IWorldEvent[] { new MobActionEvent(uid, "stand") });
        Assert.AreEqual("stand", body.Action);
        Assert.IsNull(body.EffectName);
    }

    // A magician with Magic Guard at full pools in a local Zakum fight that has just opened, standing clear of every circle and touch.
    private static (CharaSlot Chara, PlayerMover Mover) EnterSlamFight(MushTownGame game)
    {
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var save = new SaveData();
        var chara = save.Slots[0] = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage };
        TestGame.Get<CharaSession>(game, "_session").Save = save;
        TestGame.Get<CharaSession>(game, "_session").Slot = 0;
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        TestGame.Call(game, "StartLocalWorld");
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "ClampPoolsToMax");
        chara.Hp = (long)TestGame.Call(game, "MaxHpNow")!;
        chara.Mp = (long)TestGame.Call(game, "MaxMpNow")!;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = -600;
        mover.Y = 86;
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        Assert.IsTrue(world.TryAltarSacrifice(280030000, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(280030000);
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        return (chara, mover);
    }

    // Ticks to the first wave (2.5 s) and gives the slamming arm whose circle is farthest from the fight's origin (no touch of the body reaches there).
    private static MobArt FirstSlam(MushTownGame game)
    {
        for (int i = 0; i < 25; i++) TestGame.Call(game, "TickLocalWorld", 100, true);
        var slamming = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Values.Where(m => m.Action == "skill1").ToList();
        CollectionAssert.Contains(new[] { 2, 3, 4, 6 }, slamming.Count);
        return slamming.MaxBy(m => Math.Abs(BossFight.SlamCircleX(m.Mob - 8800103)))!;
    }

    // The clap of the rows upper / middle / lower (arms 5 / 6 / 7): skill3 starts its own row's effect, and the warning line lies at the height of that row's side platforms.
    [TestMethod]
    public void ArmClap_WarningLineAtThePlatformHeight()
    {
        string assets = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var events = TestGame.Get<EventRouter>(game, "_events");
        var map = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "280030000.json")))!;
        var platforms = map.Footholds.Where(f => f.Layer == ZakumPlatforms.Layer).Select(f => f.Y1).ToList();
        int[][] rows = { new[] { -201, -198 }, new[] { -113 }, new[] { -19 } };

        for (int row = 0; row < 3; row++)
        {
            int uid = 910200 + row;
            TestGame.Call(game, "ApplySpawnFull", uid, 8800107 + row, 10f, 86f, 10500000000L, 10500000000L, true, "", 0);
            events.Route(new IWorldEvent[] { new MobActionEvent(uid, "skill3") });
            var arm = mobs[uid];
            arm.Update(0);
            arm.Update(0.73f); // the line blinks: full here
            Assert.AreEqual("04_Arm_attack01-01", arm.EffectName);
            var effect = arm.Effect!;
            Assert.AreEqual($"04_Arm_Attack02[Clap]_0{row + 1}", effect.AnimationName);
            int slot = effect.Data.Slots.FindIndex(s => s.Name == "alarm_01");
            Assert.IsNotNull(effect.Attachments[slot]);
            float lineY = arm.Y - effect.Bones[effect.Data.Slots[slot].Bone].Y;
            foreach (int y in rows[row])
            {
                CollectionAssert.Contains(platforms, y);
                Assert.AreEqual(y, lineY, 10f, $"row {row + 1}");
            }
        }
    }

    [TestMethod]
    public void AttackEvent_PlaysTheMatchingSpineEffect()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900002;
        TestGame.Call(game, "ApplySpawn", uid, 8800102, -331f, -19f, 2100000000L, 2100000000L);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        mob.SetAction("attack4");
        mob.Update(19.3f);
        Assert.AreEqual(11, mob.Statues.Count, "each bust event raises its own statue (ZakumExplosionTests)");
        Assert.IsNull(mob.Effect);
        TestGame.Call(game, "PlaySpineEffect", uid, "body_attack", "bust_3");
        Assert.AreEqual("body_attack", mob.EffectName);
        var first = mob.Effect;
        TestGame.Call(game, "PlaySpineEffect", uid, "body_attack", "bust_4");
        Assert.AreSame(first, mob.Effect, "a repeating effect restarts the same animator");
        Assert.AreEqual("bust_4", mob.Effect!.AnimationName);
        mob.Update(0.5f);
        Assert.IsNotNull(mob.Effect);
        Assert.AreEqual(0.5f, mob.Effect.Time, 1e-3f);
        Assert.IsTrue(TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines")
            .ContainsKey("spineboss/8800102/effects/body_attack/rig.json"));
    }

    [TestMethod]
    public void Julieta_UsesTheInfoDefaultSkinAndDrawsOneFrame()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        const int uid = 900003;
        TestGame.Call(game, "ApplySpawn", uid, 9402270, -331f, -19f, 1000000000L, 1000000000L);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[uid];
        var rig = TestGame.Get<Dictionary<string, BossSpineRig>>(game, "_mobSpines")
            .Values.Single(r => r.Data.Id.EndsWith("9402270", StringComparison.Ordinal));
        Assert.AreEqual("phase0", rig.Data.DefaultSkin);
        Assert.AreEqual(22, rig.PageCount);
        Assert.AreEqual("Stand1", mob.Spine!.AnimationName);
        game.RunOneFrame(); // draws; a phase-specific attachment may be hidden
    }

    [TestMethod]
    public void AllChaosZakumMobs_LoadThroughGameMobs()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var ids = new[] { 8800102 }
            .Concat(Enumerable.Range(8800103, 8))
            .Concat(Enumerable.Range(8800111, 6))
            .Concat(new[] { 8800117, 8800118, 8800120 })
            .Concat(Enumerable.Range(8800130, 8));
        foreach (int id in ids)
        {
            var data = (MushTown.Shared.MobData)TestGame.Call(game, "LoadMob", id)!;
            Assert.AreEqual(id, data.MobId);
            if (id is >= 8800102 and <= 8800110)
            {
                Assert.IsNotNull(data.Spine, $"mob {id} should have Spine");
                Assert.IsTrue(data.MaxHp > int.MaxValue, $"mob {id} HP should exceed int.MaxValue");
            }
        }
    }
}
