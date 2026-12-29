using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// Zakum on the path the game is played on (T-20261224104736): a hosted game, its own server beside it, frames in real time.
[TestClass]
public class ZakumHostedTests
{
    private const int Map = 280030000, Lobby = 211042300, Elixir = 2000005;
    private readonly List<DirectoryInfo> _tempDirs = new();

    private string NewTempDir()
    {
        var d = Directory.CreateTempSubdirectory("mt-hosted-");
        _tempDirs.Add(d);
        return d.FullName;
    }

    [TestCleanup]
    public void CleanupTempDirs()
    {
        foreach (var d in _tempDirs)
            try { d.Delete(true); } catch { }
        _tempDirs.Clear();
    }

    private static object? Call(object o, string method, params object?[] args) =>
        o.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    // Headless UpdateFrame loops never call DrawBossLoading(), which is what clears the per-Draw preload gate in real play.
    private static readonly FieldInfo PreloadSteppedField = typeof(MushTownGame).GetField("_preloadSteppedThisDraw", BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static void UnlockPreloadDraw(MushTownGame game)
    {
        PreloadSteppedField.SetValue(game, false);
        // UpdateFrame alone never renders the first battle frame required for BossReady.
        if (TestGame.Get<MapSession>(game, "_mapSession").Id == Map &&
            !TestGame.Get<BossSpinePreloader>(game, "_bossPreload").Active &&
            TestGame.Get<int>(game, "_loadBeat") == 0 && !TestGame.Get<bool>(game, "_mapFrameDrawn"))
            TestGame.Call(game, "Draw", new GameTime());
    }

    // No save names a boss room (user 2026-12-24): a character saved in one (an older save) enters at its lobby, and a save made in the room names the lobby.
    [TestMethod]
    public void Hosted_ABossRoomSave_EntersAtTheLobby()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "maps", "280030000.json"))) Assert.Inconclusive("no exported assets");

        UiWindow.List.Clear();
        var data = NewTempDir();
        using var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var session = TestGame.Get<CharaSession>(game, "_session");
        var chara = session.Store.CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        (chara.Map, chara.X, chara.Y) = (Map, -250, 86);
        session.Save = session.Store.Saves[0];
        session.SaveSlot = session.Slot = 0;
        var map = TestGame.Get<MapSession>(game, "_mapSession");

        void Enter()
        {
            TestGame.Call(game, "StartGame", "host");
            var clock = Stopwatch.StartNew();
            while (Field(game, "_screen").ToString() != "Game")
            {
                Assert.IsTrue(clock.Elapsed.TotalSeconds < 60, "the game was not entered");
                game.UpdateFrame(new GameTime(clock.Elapsed, TimeSpan.FromMilliseconds(16.6)), () => new KeyboardState(), () => new MouseState());
                UnlockPreloadDraw(game);
                Thread.Sleep(10);
            }
        }
        CharaSlot Saved() => SaveStore.Load(Path.Combine(data, "saves.json")).Saves[0]!.Slots[0]!;

        Enter();
        Assert.AreEqual(Lobby, map.Id, "the older save enters at the lobby");
        Assert.AreEqual(Lobby, chara.Map);

        var zakum = game.BossParty.Families.Single(f => f.Id == 1);
        Assert.IsTrue(game.EnterBossRoom(zakum, MushTownGame.DefaultDifficulty(zakum)!)); // it saves
        Assert.AreEqual(Map, map.Id);
        Assert.AreEqual((Lobby, null, null), (Saved().Map, Saved().X, Saved().Y), "a save made in the room");

        chara.Hp = 0; // he quits lying dead in the room
        TestGame.Call(game, "ToChars"); // saves again, the room still loaded
        Assert.AreEqual((Lobby, 0L), (Saved().Map, (long)Saved().Hp));
        Enter();
        Assert.AreEqual(Lobby, map.Id);
        Assert.IsTrue(chara.Hp > 0, "that death is counted already: he is up again");
    }

    [TestMethod]
    public void Hosted_SummonsAreDrawnGliding_AndTheExplosionHitsBeforeThePetRefills()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "effect", "explosionhit.json"))) Assert.Inconclusive("no exported assets");

        // a new character with a pet that refills his HP, standing in the altar of his own room
        UiWindow.List.Clear();
        var data = NewTempDir();
        using var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var chara = new CharaSlot
        {
            Name = "hero",
            PetSlots = new List<CashPiece?> { new() { ItemId = 5002197, Uid = 1 }, null, null },
            PetHpPotion = Elixir,
            PetHpThreshold = 70
        };
        Assert.IsTrue(Inventory.Add(chara, "use", Elixir, 5));
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Save.Slots[0] = chara;
        session.Slot = 0;
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Map);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        (mover.X, mover.Y) = (-250, 86);
        var net = TestGame.Get<NetworkSession>(game, "_network");
        net.Start(true, null, _ => { }, assets, port: 0);
        TestGame.Call(game, "PushBuild");
        TestGame.Call(game, "PushName");
        TestGame.Call(game, "PushAppearance");
        session.PendingMode = "host";
        Call(Field(game, "_loading"), "StartRandom");
        TestGame.Call(game, "FinishEnterGame");

        var mobLock = Field(net.Server!, "_mobLock");
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        var clock = Stopwatch.StartNew();
        double last = 0;
        bool Frames(int ms, Func<bool>? until = null, Action? each = null)
        {
            var end = clock.Elapsed.TotalMilliseconds + ms;
            while (clock.Elapsed.TotalMilliseconds < end)
            {
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (elapsed < 16.6) { Thread.Sleep(1); continue; }
                last = now;
                game.UpdateFrame(new GameTime(TimeSpan.FromMilliseconds(now), TimeSpan.FromMilliseconds(elapsed)),
                    () => new KeyboardState(), () => new MouseState());
                UnlockPreloadDraw(game);
                each?.Invoke();
                if (until?.Invoke() == true) return true;
            }
            return false;
        }

        fighter.ReviveInvincibleMs = 600000; // nothing hurts him until the explosion is looked at
        long max = (long)TestGame.Call(game, "MaxHpNow")!;
        chara.Hp = max; // full, so the pet drinks nothing yet (a drink starts the altar's 10 s potion cooldown)
        Frames(500);
        var world = (MobWorld)Call(net.Server!, "WorldOf", net.Client!.PlayerId)!; // his boss room: the server has his State by now
        lock (mobLock) world.SummonBossBody(Map);
        Frames(2500);
        lock (mobLock) world.ForceBossStage2(Map); // the small mobs come, and the first charge
        Frames(1000);

        // every drawn summon goes a little each frame, not a server step at a time
        var drawn = new Dictionary<int, (float X, float Y)>();
        var steps = new List<float>();
        Frames(3000, each: () =>
        {
            foreach (var (uid, m) in mobs)
            {
                if (m.Mob is < 8800111 or > 8800116) continue;
                if (drawn.TryGetValue(uid, out var was))
                {
                    float step = Vector2.Distance(new Vector2(was.X, was.Y), new Vector2(m.X, m.Y));
                    if (step > 0.01f) steps.Add(step);
                }
                drawn[uid] = (m.X, m.Y);
            }
        });
        steps.Sort();
        Assert.IsTrue(steps.Count > 200, $"the summons walk and fly: {steps.Count} moving frames");
        Assert.IsTrue(steps[steps.Count * 95 / 100] < 5f, $"19 of 20 frames move under 5 px: {steps[steps.Count * 95 / 100]}");

        // the explosion takes his HP through the real server, and the pet's Elixir has it back a frame later
        Assert.AreEqual((max, 5), (chara.Hp, Inventory.Count(chara, "use", Elixir)));
        fighter.ReviveInvincibleMs = 0;
        lock (mobLock)
        {
            world.ForceBossStage2(Map); // the two arms the charge brought back slam for all of his HP
            var server = (Phase)Field(world, "_mobs");
            foreach (var m in server.Live<Mob>().Where(m => m.MobId is >= 8800111 and <= 8800116).ToList())
                server.Owner.RemoveChild(m.Owner); // one touch would kill this character, with nothing on him
            ((BossFight)Call(world, "FightOf", Map)!).TickClock(BossFight.ChargeMs);
        }
        Assert.IsTrue(Frames(3000, until: () => chara.Hp <= max / 50), $"hit: {chara.Hp} of {max}");
        var hit = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings").Single(a => a.Follow != null);
        Assert.AreEqual((mover.X, mover.Y - 40), hit.Place);
        Assert.IsTrue(Frames(500, until: () => chara.Hp == max), $"refilled: {chara.Hp} of {max}");
        Assert.AreEqual(4, Inventory.Count(chara, "use", Elixir));
    }

    private MouseState _hostMouse; // what the host's frames read

    // Both stand in the lobby. The guest joins the host's party and the host clicks ENTER: the guest is called into the same new room (T-20261220213452), while the host is
    // still loading the boss. Only the leader's Boss Entry window keeps ENTER. Returns the room.
    private MobWorld EnterTogether(MushTownGame host, MushTownGame guest, Func<int, Func<bool>?, bool> frames)
    {
        var hostNet = TestGame.Get<NetworkSession>(host, "_network");
        var guestNet = TestGame.Get<NetworkSession>(guest, "_network");
        int hostId = hostNet.Client!.PlayerId;
        frames(500, null); // the server has both places
        var guestWindow = TestGame.Get<BossEnterWindow>(guest, "_bossEnterWindow");
        guestWindow.Build();
        Assert.IsTrue(HasEnter(guestWindow), "alone, he has ENTER");
        guestWindow.Dirty = false;

        int guestId = guestNet.Client!.PlayerId;
        hostNet.SendPartyMake();
        hostNet.SendPartyInvite(guestId);
        Assert.IsTrue(frames(3000, () => guest.PartyAsk != null), "asked");
        guestNet.SendPartyAnswer(true);
        Assert.IsTrue(frames(3000, () => host.PartyMembers.Length == 2 && guest.PartyMembers.Length == 2), "a party of two");
        Assert.IsTrue(guestWindow.Dirty, "the party changed his window");
        guestWindow.Build();
        Assert.IsFalse(HasEnter(guestWindow), "a member has no ENTER");
        Call(host, "ShowWindow", HotkeyAction.BossEnter);
        frames(300, null);
        var enter = Enter(TestGame.Get<BossEnterWindow>(host, "_bossEnterWindow").Host)!.Get<Rect>()!.Screen.Center;
        var window = host.GraphicsDevice.PresentationParameters; // the mouse is in window pixels
        _hostMouse = new MouseState(enter.X * window.BackBufferWidth / MushTownGame.GameWidth, enter.Y * window.BackBufferHeight / MushTownGame.GameHeight, 0,
            ButtonState.Pressed, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        var hostMap = TestGame.Get<MapSession>(host, "_mapSession");
        Assert.IsTrue(frames(3000, () => hostMap.Id == Map), "the click on ENTER");
        _hostMouse = default;
        var map = TestGame.Get<MapSession>(guest, "_mapSession");
        Assert.IsTrue(frames(20000, () => map.Id == Map), "the member went in after his leader");
        Assert.IsTrue(TestGame.Get<BossSpinePreloader>(host, "_bossPreload").Active, "he is called at the click: the leader is still loading");
        // a game says its new map after its boss loading: the member's puts him in the room
        var server = hostNet.Server!;
        var world = (MobWorld)Call(server, "WorldOf", hostId)!;
        Assert.AreNotSame(Field(server, "_mobs"), world);
        Assert.IsTrue(frames(20000, () => Call(server, "WorldOf", guestId) == world), "one room");
        frames(300, null);
        Assert.AreEqual(1, Inventory.Count(TestGame.Get<CharaSession>(guest, "_session").Save!.Slots[0]!, "etc", ItemData.EyeOfFire), "with his own Eye of Fire");
        return world;

        static bool HasEnter(BossEnterWindow window) => Enter(window.Host) != null;
    }

    // The ENTER button of a built Boss Entry window (null: it has none).
    private static GameObject? Enter(GameObject o) => o.Get<Button>()?.LegacyId == "bossenter_entry" ? o : o.Children.Select(Enter).FirstOrDefault(c => c != null);

    // The link drops while a member looks at his window without ENTER: the party is gone with it, so the window has ENTER again and he goes in alone.
    [TestMethod]
    public void Hosted_TheLinkDrops_AMemberHasEnterAgain()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "maps", "280030000.json"))) Assert.Inconclusive("no exported assets");

        UiWindow.List.Clear();
        var server = new GameServer(_ => { }, assets, 0); // disposed below, once: it is the lost link
        server.Start();
        using var leader = new NetClient(_ => { });
        leader.Connect("127.0.0.1", server.Port);
        using var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, NewTempDir(), quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Save.Slots[0] = new CharaSlot { Name = "member" };
        session.Slot = 0;
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Lobby);
        TestGame.Call(game, "Spawn");
        var net = TestGame.Get<NetworkSession>(game, "_network");
        net.Start(false, "127.0.0.1", _ => { }, assets, server.Port);
        TestGame.Call(game, "PushName");
        session.PendingMode = "join";
        Call(Field(game, "_loading"), "StartRandom");
        TestGame.Call(game, "FinishEnterGame");

        var clock = Stopwatch.StartNew();
        double last = 0;
        bool Frames(int ms, Func<bool>? until = null)
        {
            var end = clock.Elapsed.TotalMilliseconds + ms;
            while (clock.Elapsed.TotalMilliseconds < end)
            {
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (elapsed < 16.6) { Thread.Sleep(1); continue; }
                last = now;
                game.UpdateFrame(new GameTime(TimeSpan.FromMilliseconds(now), TimeSpan.FromMilliseconds(elapsed)), () => new KeyboardState(), () => new MouseState());
                UnlockPreloadDraw(game);
                if (until?.Invoke() == true) return true;
            }
            return false;
        }

        leader.SendState(Lobby, 0, 0, Net.ActStand, 0, false);
        Frames(500);
        leader.SendPartyMake();
        leader.SendPartyInvite(net.Client!.PlayerId);
        Assert.IsTrue(Frames(3000, () => game.PartyAsk != null), "asked");
        net.SendPartyAnswer(true);
        Assert.IsTrue(Frames(3000, () => game.PartyMembers.Length == 2), "a party of two");
        Call(game, "ShowWindow", HotkeyAction.BossEnter);
        Frames(300);
        var window = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        Assert.IsTrue(window.Show && window.Host.Children.Any());
        Assert.IsNull(Enter(window.Host), "a member has no ENTER");

        server.Dispose();
        Assert.IsTrue(Frames(5000, () => game.PartyMembers.Length == 0), "the party is gone with the link");
        Frames(300);
        var enter = Enter(window.Host);
        Assert.IsNotNull(enter, "he has ENTER again");
        enter.Get<Button>()!.Press();
        Assert.AreEqual(Map, TestGame.Get<MapSession>(game, "_mapSession").Id);
    }

    // Stage 2's arm grab on a hosted room with a second game joined to it (T-20261222220539): the server takes the one in the box, his own game holds him in the hand
    // and locks him there, the other sees him there, damage on the arm lets him go, and the hand that keeps him 20 s kills him.
    [TestMethod]
    public void Hosted_TwoPlayers_AnArmHoldsTheGuest_TheHostSeesIt_DamageFreesHim_AndHoldingKills()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "maps", "280030000.json"))) Assert.Inconclusive("no exported assets");

        UiWindow.List.Clear();
        var keys = new KeyboardState(); // the guest's
        using var host = new MushTownGame(new ShotOptions(), false, null, false, false, 0, NewTempDir(), quiet: true);
        using var guest = new MushTownGame(new ShotOptions(), false, null, false, false, 0, NewTempDir(), quiet: true);
        TestGame.EmptyInput(host);
        guest.UseInput(() => keys, () => new MouseState());
        host.RunOneFrame();
        guest.RunOneFrame();

        void Enter(MushTownGame game, string mode, int port)
        {
            var session = TestGame.Get<CharaSession>(game, "_session");
            session.Save = new SaveData();
            session.Save.Slots[0] = new CharaSlot { Name = mode };
            session.Slot = 0;
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", Lobby);
            TestGame.Call(game, "Spawn");
            TestGame.Get<NetworkSession>(game, "_network").Start(mode == "host", "127.0.0.1", _ => { }, assets, port);
            TestGame.Call(game, "PushBuild");
            TestGame.Call(game, "PushName");
            TestGame.Call(game, "PushAppearance");
            session.PendingMode = mode;
            Call(Field(game, "_loading"), "StartRandom");
            TestGame.Call(game, "FinishEnterGame");
        }
        Enter(host, "host", 0);
        var server = TestGame.Get<NetworkSession>(host, "_network").Server!;
        Enter(guest, "join", server.Port);

        var mobLock = Field(server, "_mobLock");
        int guestId = TestGame.Get<NetworkSession>(guest, "_network").Client!.PlayerId;
        var mover = TestGame.Get<PlayerMover>(guest, "_mover");
        var fighter = TestGame.Get<CombatSession>(guest, "_combat").Fighter;
        TestGame.Get<CombatSession>(host, "_combat").Fighter.ReviveInvincibleMs = 600000; // nothing hurts the host
        fighter.ReviveInvincibleMs = 600000;

        var clock = Stopwatch.StartNew();
        double last = 0;
        bool Frames(int ms, Func<bool>? until = null)
        {
            var end = clock.Elapsed.TotalMilliseconds + ms;
            while (clock.Elapsed.TotalMilliseconds < end)
            {
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (elapsed < 16.6) { Thread.Sleep(1); continue; }
                last = now;
                var time = new GameTime(TimeSpan.FromMilliseconds(now), TimeSpan.FromMilliseconds(elapsed));
                host.UpdateFrame(time, () => new KeyboardState(), () => _hostMouse);
                guest.UpdateFrame(time, () => keys, () => new MouseState());
                UnlockPreloadDraw(host);
                UnlockPreloadDraw(guest);
                if (until?.Invoke() == true) return true;
            }
            return false;
        }
        int HeldBy() => (int)Field(guest, "_heldBy");

        var world = EnterTogether(host, guest, Frames);
        object Boss(string method, params object?[] args) => Call(world, method, args)!;
        (TestGame.Get<PlayerMover>(host, "_mover").X, mover.X) = (-600, -230);
        Frames(500);
        lock (mobLock) world.SummonBossBody(Map);
        Frames(2500);
        lock (mobLock) world.ForceBossStage2(Map);
        Frames(500); // the first charge
        int uid;
        BossFight fight;
        lock (mobLock)
        {
            // arm 1 alone stands (which two arms a charge brings is drawn), with no charge to explode, no platforms to land on and no summons to die of
            fight = (BossFight)Boss("FightOf", Map);
            fight.CancelCharge();
            Boss("LowerPlatforms", Map);
            Boss("DespawnFightArms", fight);
            Boss("RegenArm", fight, 0, 1);
            var phase = (Phase)Field(world, "_mobs");
            foreach (var m in phase.Live<Mob>().Where(m => m.MobId is >= 8800111 and <= 8800116).ToList()) Boss("RemoveFightMob", m);
            uid = fight.ArmUidOf(0);
        }
        Frames(4000);
        Assert.AreEqual(0, HeldBy(), "an invincible player is not taken");

        fighter.ReviveInvincibleMs = 0;
        Assert.IsTrue(Frames(8000, until: () => HeldBy() == uid), "taken");
        Frames(1500);
        var arm = TestGame.Get<Dictionary<int, MobArt>>(guest, "_mobs")[uid];
        Assert.AreEqual("05_Arm_arm_hold_stand", arm.Spine!.AnimationName);
        Assert.AreEqual("05_Arm_arm_hold_stand", TestGame.Get<Dictionary<int, MobArt>>(host, "_mobs")[uid].Spine!.AnimationName, "the host sees the arm hold");
        float FromHand()
        {
            var (x, y) = ((float, float))typeof(MushTownGame).GetMethod("HeldFeet", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { arm })!;
            return Vector2.Distance(new Vector2(mover.X, mover.Y), new Vector2(x, y));
        }
        Assert.IsTrue(FromHand() < 5, $"in the hand: {mover.X},{mover.Y}");
        Assert.IsTrue(mover.Y < 0, $"up in the air: {mover.Y}");
        var seen = TestGame.Get<Dictionary<int, PeerArt>>(host, "_remotes")[guestId];
        Assert.IsTrue(Vector2.Distance(new Vector2(seen.X, seen.Y), new Vector2(mover.X, mover.Y)) < 10, $"the host sees him there: {seen.X},{seen.Y}");

        keys = new KeyboardState(Keys.Left, Keys.LeftAlt); // he can neither walk nor jump
        Frames(500);
        Assert.IsTrue(FromHand() < 5, $"still in the hand: {mover.X},{mover.Y}");
        keys = new KeyboardState();

        var body = ((Phase)Field(world, "_mobs")).Live<Mob>().Single(m => m.Uid == uid);
        long armHp = body.Hp;
        (float Left, float Top, float Right, float Bottom) box;
        lock (mobLock) box = body.Bounds!.Value;
        float boxX = (box.Left + box.Right) / 2, boxY = (box.Top + box.Bottom) / 2;
        // the held one's own swing (from the hand it does not reach the arm, so it is put on the arm, in his name): it hits and does not count
        lock (mobLock) world.Strike(Map, boxX, boxY, body.X >= 10, new Random(7), Progression.Beginner, attacker: guestId);
        Assert.IsTrue(body.Hp < armHp, "his swing hit the arm");
        Frames(500);
        Assert.AreEqual(uid, HeldBy(), "and he stays in its hand");

        // A swing reaches 60 px up and down and the arm's box is high over the floor: the host is kept in the air in the middle of it while the server hears where he stands.
        var hostMover = TestGame.Get<PlayerMover>(host, "_mover");
        Frames(500, until: () =>
        {
            (hostMover.X, hostMover.Y, hostMover.FacingRight) = (boxX, boxY, false);
            (hostMover.Ground, hostMover.Vy) = (null, 0); // off the floor, or a step puts him back on it
            return false;
        });
        armHp = body.Hp;
        TestGame.Get<NetworkSession>(host, "_network").SendAttack();
        Assert.IsTrue(Frames(2000, until: () => HeldBy() == 0), "a teammate's swing on the arm lets him go");
        Assert.IsTrue(body.Hp < armHp);
        Assert.IsTrue(Frames(3000, until: () => mover.Y == 86), $"he falls to the floor: {mover.X},{mover.Y}");
        Frames(300);
        Assert.IsTrue(Math.Abs(seen.Y - 86) < 1, "and the host sees that");
        Assert.IsFalse(TestGame.Get<CombatSession>(guest, "_combat").Death.Dead);

        (mover.X, mover.Y) = (-230, 86);
        lock (mobLock) fight.TickClock(BossFight.GrabCooldownMs);
        Assert.IsTrue(Frames(8000, until: () => HeldBy() == uid), "taken again after the cooldown");
        lock (mobLock) fight.TickClock(BossFight.GrabHoldMs);
        Assert.IsTrue(Frames(2000, until: () => TestGame.Get<CombatSession>(guest, "_combat").Death.Dead), "held too long");
        Assert.AreEqual(0, HeldBy());
    }

    // A real host and a second client: a Cuzco's attack1 reaches the guest (T-20261222220539). He loses 10 % of his max HP and is slowed, its picture is on
    // him, both see it attack (a flinch does not cut that) and go back to its flight, and the host sees him slowed. Its Reverse sibling crosses the State flag too.
    [TestMethod]
    public void Hosted_TwoPlayers_ACuzcoAttacksTheGuest_BothSeeIt()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "effect", "minionattack8800114.json"))) Assert.Inconclusive("no exported assets");

        UiWindow.List.Clear();
        using var host = new MushTownGame(new ShotOptions(), false, null, false, false, 0, NewTempDir(), quiet: true);
        using var guest = new MushTownGame(new ShotOptions(), false, null, false, false, 0, NewTempDir(), quiet: true);
        TestGame.EmptyInput(host);
        TestGame.EmptyInput(guest);
        host.RunOneFrame();
        guest.RunOneFrame();

        void Enter(MushTownGame game, string mode, int port)
        {
            var session = TestGame.Get<CharaSession>(game, "_session");
            session.Save = new SaveData();
            session.Save.Slots[0] = new CharaSlot { Name = mode };
            session.Slot = 0;
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", Lobby);
            TestGame.Call(game, "Spawn");
            TestGame.Get<NetworkSession>(game, "_network").Start(mode == "host", "127.0.0.1", _ => { }, assets, port);
            TestGame.Call(game, "PushBuild");
            TestGame.Call(game, "PushName");
            TestGame.Call(game, "PushAppearance");
            session.PendingMode = mode;
            Call(Field(game, "_loading"), "StartRandom");
            TestGame.Call(game, "FinishEnterGame");
        }
        Enter(host, "host", 0);
        var server = TestGame.Get<NetworkSession>(host, "_network").Server!;
        Enter(guest, "join", server.Port);

        var mobLock = Field(server, "_mobLock");
        int guestId = TestGame.Get<NetworkSession>(guest, "_network").Client!.PlayerId;
        var combat = TestGame.Get<CombatSession>(guest, "_combat");
        var chara = TestGame.Get<CharaSession>(guest, "_session").Save!.Slots[0]!;
        TestGame.Get<CombatSession>(host, "_combat").Fighter.ReviveInvincibleMs = 600000;
        combat.Fighter.ReviveInvincibleMs = 600000;

        var clock = Stopwatch.StartNew();
        double last = 0;
        bool Frames(int ms, Func<bool>? until = null)
        {
            var end = clock.Elapsed.TotalMilliseconds + ms;
            while (clock.Elapsed.TotalMilliseconds < end)
            {
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (elapsed < 16.6) { Thread.Sleep(1); continue; }
                last = now;
                var time = new GameTime(TimeSpan.FromMilliseconds(now), TimeSpan.FromMilliseconds(elapsed));
                host.UpdateFrame(time, () => new KeyboardState(), () => _hostMouse);
                guest.UpdateFrame(time, () => new KeyboardState(), () => new MouseState());
                UnlockPreloadDraw(host);
                UnlockPreloadDraw(guest);
                if (until?.Invoke() == true) return true;
            }
            return false;
        }

        var world = EnterTogether(host, guest, Frames);
        (TestGame.Get<PlayerMover>(host, "_mover").X, TestGame.Get<PlayerMover>(guest, "_mover").X) = (-900, -230);
        Frames(500);
        lock (mobLock) world.SummonBossBody(Map);
        Frames(2500);
        lock (mobLock) world.ForceBossStage2(Map);
        Frames(500);
        int uid;
        lock (mobLock)
        {
            var fight = (BossFight)Call(world, "FightOf", Map)!;
            fight.CancelCharge();
            Call(world, "LowerPlatforms", Map);
            Call(world, "DespawnFightArms", fight);
            var phase = (Phase)Field(world, "_mobs");
            foreach (var m in phase.Live<Mob>().Where(m => m.MobId is >= 8800111 and <= 8800116).ToList()) Call(world, "RemoveFightMob", m);
            Call(world, "PlantStatue", fight, 8800114, -230f, -14f);
            var cuzco = phase.Live<Mob>().Single(m => m.MobId == 8800114 && !m.Owner.Dead);
            cuzco.Touch = 0; // its touch would start the passive second, which blocks the attack
            uid = cuzco.Uid;
        }
        Frames(3000);
        TestGame.Call(guest, "RefreshStats");
        long max = (long)TestGame.Call(guest, "MaxHpNow")!;
        chara.Hp = max;
        Assert.IsFalse(combat.Fighter.Slowed, "invincible until now");

        combat.Fighter.ReviveInvincibleMs = 0;
        Assert.IsTrue(Frames(8000, until: () => combat.Fighter.Slowed), "slowed by the attack");
        Assert.AreEqual(max - max * 10 / 100, chara.Hp);
        Assert.IsTrue(TestGame.Get<List<AreaWarningArt>>(guest, "_areaWarnings").Any(a => a.FadesOut), "the hit picture");
        var seen = TestGame.Get<Dictionary<int, MobArt>>(guest, "_mobs")[uid];
        Assert.AreEqual("attack1", seen.Action);
        Assert.AreEqual("attack1", TestGame.Get<Dictionary<int, MobArt>>(host, "_mobs")[uid].Action, "the host sees it attack");
        TestGame.Call(guest, "ApplyHit", uid, 1L, seen.Hp - 1, false, 0L, 0, false, true, 0, false);
        Assert.AreEqual("attack1", seen.Action, "a flinch does not cut it");
        Assert.IsTrue(Frames(2000, until: () => seen.Action == "fly"), "once, then its flight");
        var peer = TestGame.Get<Dictionary<int, PeerArt>>(host, "_remotes")[guestId];
        Assert.IsTrue(Frames(1000, until: () => peer.Slowed), "the host sees him slowed");

        combat.Fighter.ReverseLeftMs = Fighter.ReverseMs;
        Assert.IsTrue(Frames(1000, until: () => peer.Reversed), "and reversed, when he is");
    }
}
