using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261220103746: Chaos Zakum's battle map 280030000, Amon's official talk and Leave row, and the trip's
// return map from the lobby to the battle map and back.
[TestClass]
public sealed class BossRoomClientTests
{
    private const int Town = 10000, Lobby = 211042300, Battle = 280030000;
    private const int Amon = 2030010, Adobis = 2030008;

    private static BossFamily Zakum(MushTownGame game) => game.BossParty.Family(1)!;
    private static BossDifficulty Chaos(MushTownGame game) => MushTownGame.DefaultDifficulty(Zakum(game))!;
    private static int MapId(MushTownGame game) => TestGame.Get<MapSession>(game, "_mapSession").Id;

    private static Button? TalkButton(MushTownGame game, string id)
    {
        Button? found = null;
        void Walk(GameObject o)
        {
            if (o.Get<Button>() is { } button && button.LegacyId == id) found = button;
            foreach (var child in o.Children) Walk(child);
        }
        Walk(TestGame.Get<GameObject>(game, "_talkHost"));
        return found;
    }

    // There is no graphics device in a test: an uninitialized Texture2D stands in, its size written by hand (as LentoShopTests does).
    private static Texture2D FakeTexture(int width, int height)
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        typeof(Texture2D).GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, width);
        typeof(Texture2D).GetField("height", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, height);
        return texture;
    }

    // The talk scene needs the UI text measure and the two textures it sizes itself from.
    private static UiText TalkSceneSetup(MushTownGame game, int npc)
    {
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        textures["ui/talk_dlg_nameplate.png"] = FakeTexture(100, 20);
        textures[$"npc/{npc}.png"] = FakeTexture(80, 120);
        var ui = new UiText(null!, "no-fonts");
        TestGame.Set(game, "_ui", ui);
        return ui;
    }

    private static MushTownGame GameAtTown()
    {
        var game = TestGame.Loaded("boss-room.png", new CharaSlot { Level = 100 });
        try
        {
            TestGame.Call(game, "LoadQuestData");
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", Town);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    internal static MushTownGame GameInBattleMap()
    {
        var game = GameAtTown();
        try
        {
            game.EnterBossLobby(Zakum(game));
            game.EnterBossRoom(Zakum(game), Chaos(game));
            Assert.AreEqual(Battle, MapId(game));
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    // The timer and death boxes (T-20261221183116) draw _bossRoomNumbers: the world's numbers on the battle map, none elsewhere.
    [TestMethod]
    public void BossRoomBoxes_ShowTheWorldsNumbersOnTheBattleMapOnly()
    {
        using var game = GameInBattleMap();
        (int LeftMs, int Deaths)? Numbers() => TestGame.Get<(int, int)?>(game, "_bossRoomNumbers");
        if (TestGame.Get<MapSession>(game, "_mapSession").Local == null) TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;

        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.AreEqual((1_199_000, 5), Numbers());
        world.JoinRoom(Battle, 0)!.Deaths[0] = 3;
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.AreEqual((1_198_000, 3), Numbers());

        game.LeaveBossRoom();
        Assert.IsNull(Numbers(), "the lobby has no boxes");
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.IsNull(Numbers());
    }

    // The cash shop takes the player off the map, which would close the room: it does not open on the battle map, by key or by menu (user 2026-12-23).
    [TestMethod]
    public void CashShop_DoesNotOpenOnTheBattleMap_ButOpensInTheLobby()
    {
        using var game = GameInBattleMap();
        bool InShop() => TestGame.Get<bool>(game, "_cashShopScene");

        TestGame.Call(game, "ToggleWindow", HotkeyAction.CashShop); // the key
        Assert.IsFalse(InShop());
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop); // the menu
        Assert.IsFalse(InShop());

        game.LeaveBossRoom();
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop);
        Assert.IsTrue(InShop(), "the lobby still has the shop");
    }

    // A 60 Hz frame is not a whole number of milliseconds: the single player world adds the parts up, so the room's time is not slow.
    [TestMethod]
    public void LocalWorld_KeepsTheFractionsOfAFrame()
    {
        using var game = GameInBattleMap();
        if (TestGame.Get<MapSession>(game, "_mapSession").Local == null) TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;

        for (int i = 0; i < 4; i++) TestGame.Call(game, "TickLocalWorld", 16.75f, true);
        Assert.AreEqual(20 * 60 * 1000 - 67, world.JoinRoom(Battle, 0)!.LeftMs, "4 x 16.75 ms; whole frames only would give 64");
    }

    // The lobby and the battle map are boss areas; the town is not. EnterBossRoom sets the room, the lobby does not.
    [TestMethod]
    public void BossField_IsTheLobbyAndTheBattleMap_NotTheTown()
    {
        using var game = GameAtTown();
        Assert.IsFalse(game.InBossField, "the town is not a boss area");
        Assert.IsNull(game.BossRoom);

        game.EnterBossLobby(Zakum(game));
        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsTrue(game.InBossField, "the lobby is a boss area");
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara!.BossReturnMap, "the lobby keeps the town the trip started from");

        game.EnterBossRoom(Zakum(game), Chaos(game));
        Assert.AreEqual(Battle, MapId(game));
        Assert.IsTrue(game.InBossField, "the battle map is a boss area");
        Assert.AreEqual(new BossRoom(1, 3, Battle), game.BossRoom);
        Assert.AreEqual(Town, game.Chara.BossReturnMap, "the battle map keeps the town the trip started from");
    }

    // The link is lost while the flame stands: the fresh local world has no flame, so the side platforms go, and a player on one falls (T-20261223194333).
    [TestMethod]
    public void LinkLost_TakesTheSidePlatformsAway()
    {
        using var game = GameInBattleMap();
        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        TestGame.Call(game, "ApplyBossPlatforms", new BossPlatformsEvent(Battle, true)); // the flame stands
        mover.Ground = session.Map.Footholds.First(f => f.Layer == ZakumPlatforms.Layer);
        using var lost = new NetClient(_ => { }); // not connected
        TestGame.Get<NetworkSession>(game, "_network").Client = lost;

        TestGame.Call(game, "PumpNet");

        Assert.IsNotNull(session.Local, "the local world took over");
        Assert.AreEqual(0, session.Map.Footholds.Count(f => f.Layer == ZakumPlatforms.Layer));
        Assert.IsNull(mover.Ground);
    }

    // The one implemented boss table names the battle map; BossParty keeps its own entry map.
    [TestMethod]
    public void ImplementedBoss_ZakumChaos_HasTheBattleMap_AndBossPartyIsUnchanged()
    {
        using var game = GameAtTown();
        var chaos = Chaos(game);

        Assert.AreEqual(3, chaos.Difficulty);
        Assert.AreEqual(Lobby, chaos.EnterFieldId, "BossParty still names the lobby as the entry map");
        Assert.AreEqual(Battle, MushTownGame.BattleMap(Zakum(game), chaos));
    }

    // The battle map carries Amon where the WZ puts him: x=569, cy=86, facing left.
    [TestMethod]
    public void BattleMap_HasAmonAtTheWzSpot()
    {
        using var game = GameInBattleMap();
        var amon = TestGame.Get<MapSession>(game, "_mapSession").Map.Npcs.Single(n => n.NpcId == Amon);

        Assert.AreEqual(569, amon.X);
        Assert.AreEqual(86, amon.Cy);
        Assert.IsFalse(amon.FacingRight);
    }

    // The return map survives entering the lobby, entering the battle map and Amon's Leave back to the lobby;
    // the lobby's west00 clears it and returns to town.
    [TestMethod]
    public void BossTrip_KeepsTheTown_UntilWest00LeavesTheLobby()
    {
        using var game = GameInBattleMap();
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);

        game.LeaveBossRoom();
        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara.BossReturnMap, "Amon's Leave keeps the trip's town");
        Assert.IsTrue(game.InBossField, "the lobby is a boss area");

        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Travel = TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(Town, MapId(game));
        Assert.AreEqual(0, game.Chara.BossReturnMap);
        Assert.IsFalse(game.InBossField);
    }

    // Direct --map 280030000 has no town in the trip: Amon's Leave goes to the lobby and leaves no fake
    // return map pointing back at the battle map.
    [TestMethod]
    public void BossTrip_DirectBattleMap_LeavesNoReturnMap()
    {
        using var game = GameAtTown();
        TestGame.Call(game, "LoadMapData", Battle);
        Assert.AreEqual(Battle, MapId(game));
        Assert.IsTrue(game.InBossField);

        game.LeaveBossRoom();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(0, game.Chara!.BossReturnMap);
        Assert.IsTrue(game.InBossField);
    }

    // The battle map with its local world running (the room's numbers told), the popups built.
    private static MushTownGame GameInTheFightRoom()
    {
        var game = GameInBattleMap();
        try
        {
            TestGame.Set(game, "_ui", new UiText(null!, "no-fonts"));
            TestGame.Call(game, "BuildDeathScene");
            if (TestGame.Get<MapSession>(game, "_mapSession").Local == null) TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "RefreshStats");
            Tick(game);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static void Tick(MushTownGame game) => TestGame.Call(game, "TickLocalWorld", 100f, true);

    // HP 0, the world's next step, and the popup follows the count it told.
    private static void DieAndCount(MushTownGame game)
    {
        game.Chara!.Hp = 0;
        TestGame.Call(game, "Die");
        Tick(game);
        TestGame.Call(game, "SyncDeathPopup");
    }

    // Which of the three popups stands: town, count left, none left.
    private static (bool, bool, bool) Popups(MushTownGame game) =>
        (TestGame.Get<GameObject>(game, "_deathTown").Enabled, TestGame.Get<GameObject>(game, "_deathExist").Enabled, TestGame.Get<GameObject>(game, "_deathBanish").Enabled);

    private static bool Dead(MushTownGame game) => TestGame.Get<CombatSession>(game, "_combat").Death.Dead;

    private static int DeathsLeft(MushTownGame game) => TestGame.Get<(int LeftMs, int Deaths)?>(game, "_bossRoomNumbers")!.Value.Deaths;

    // T-20261220213450: death in the battle map takes a count; OK revives at the map's revive spot, full, with 2 s of active invincibility.
    [TestMethod]
    public void BattleMap_Death_RevivesInPlace_WithActiveInvincibility()
    {
        using var game = GameInTheFightRoom();
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        DieAndCount(game);
        Assert.AreEqual(4, DeathsLeft(game));
        Assert.AreEqual((false, true, false), Popups(game));

        TestGame.Call(game, "Revive");

        Assert.AreEqual(Battle, MapId(game));
        Assert.IsNotNull(game.BossRoom);
        Assert.IsFalse(Dead(game));
        Assert.AreEqual(-332f, TestGame.Get<PlayerMover>(game, "_mover").X, "info/ReviveCurFieldOfNoTransferPoint");
        Assert.IsTrue(game.Chara!.Hp > 0);
        Assert.AreEqual(2000f, fighter.ReviveInvincibleMs);
        Assert.IsFalse(fighter.BuffInvincible, "not drawn see-through");
        long hp = game.Chara.Hp;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 100)); // an arm slam
        Assert.AreEqual(hp, game.Chara.Hp);
        Assert.AreEqual(false, TestGame.Call(game, "ApplyHurt", 100000L, 1, 8800102, (double?)null, (PlayerStatus?)null, 0)); // a touch
        Assert.AreEqual(hp, game.Chara.Hp);
    }

    // The Area Explosion's share hit stuns (T-20261222220536; WZ: Stun 3 s); the other share hits do not, and active invincibility takes neither.
    [TestMethod]
    public void FixedHurt_WithStun_StunsTheLiving()
    {
        using var game = GameInTheFightRoom();
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        TestGame.Call(game, "RefreshStats");
        game.Chara!.Hp = (long)TestGame.Call(game, "MaxHpNow")!;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10));
        Assert.AreEqual(0f, fighter.StunLeftMs);
        fighter.ReviveInvincibleMs = 2000;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 99, Stun: true));
        Assert.AreEqual(0f, fighter.StunLeftMs);
        fighter.ReviveInvincibleMs = 0;
        long hp = game.Chara.Hp;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 50, Stun: true));
        Assert.IsTrue(game.Chara.Hp < hp);
        Assert.IsTrue(fighter.Stunned); // how long: the status rules (PlayerStatusTests)
    }

    // In an arm's hand he cannot attack: a toggle that is on (Inferno Aura) pulses nothing; let go, it pulses again (T-20261222220539).
    [TestMethod]
    public void Held_ATogglesPulse_IsNotSent()
    {
        using var game = GameInTheFightRoom();
        var aura = TestGame.Get<IReadOnlyDictionary<int, WzSkillData>>(game, "_wzSkills")[WzSkillData.InfernoAura];
        var drawn = TestGame.Get<SkillEffects>(game, "_effects").Fx;
        TestGame.Call(game, "ApplyGrab", new GrabEvent(Battle, 1, 1));
        int before = drawn.Count;
        TestGame.Call(game, "PulseToggle", aura);
        Assert.AreEqual(before, drawn.Count, "held: no burst, no judge");
        TestGame.Call(game, "ApplyGrab", new GrabEvent(Battle, 0, 1));
        TestGame.Call(game, "PulseToggle", aura);
        Assert.IsTrue(drawn.Count > before, "free again");
    }

    // In an arm's hand he cannot leave by himself: the world map, the Boss UI's move and a quest's teleport do nothing. The room sending him out still does (T-20261222220539).
    [TestMethod]
    public void Held_HeCannotTravel_ButTheRoomStillSendsHimOut()
    {
        using var game = GameInTheFightRoom();
        var worldMap = TestGame.Get<WorldMapWindow>(game, "_worldMapWindow");
        void WorldMapGo()
        {
            typeof(WorldMapWindow).GetField("_confirmMapId", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(worldMap, Town);
            TestGame.Call(worldMap, "Go");
        }
        var quests = TestGame.Get<Dictionary<int, QuestData>>(game, "_quests");
        var log = TestGame.Get<QuestLog>(game, "_questLog");
        int quest = quests.Keys.Order().First(q => log.CanAccept(game.Chara!, q));

        TestGame.Call(game, "ApplyGrab", new GrabEvent(Battle, 1, 1));
        WorldMapGo();
        game.EnterBossLobby(Zakum(game));
        TestGame.Call(game, "TravelToQuestNpc", quest);
        Assert.AreEqual(Battle, MapId(game), "held: none of the three takes him out");

        TestGame.Call(game, "LeaveBossBattle");
        Assert.AreEqual(Lobby, MapId(game), "the room's word");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_heldBy"));

        WorldMapGo();
        Assert.AreEqual(Town, MapId(game), "free: the world map travels");
        game.EnterBossLobby(Zakum(game));
        Assert.AreEqual(Lobby, MapId(game), "free: the Boss UI's move travels");
        TestGame.Call(game, "TravelToQuestNpc", quest);
        Assert.AreNotEqual(Lobby, MapId(game), "free: the quest teleports");
    }

    // A summon's attack1 (NormalMob) is a normal attack: it takes its share and puts its status, and starts the passive second, which blocks the next one whole
    // (damage and status). A boss attack or skill still goes through that second (T-20261222220539, user 2026-12-24).
    [TestMethod]
    public void FixedHurt_ASummonsAttack_IsANormalAttack()
    {
        using var game = GameInTheFightRoom();
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        var fighter = combat.Fighter;
        TestGame.Call(game, "RefreshStats");
        long max = (long)TestGame.Call(game, "MaxHpNow")!;
        game.Chara!.Hp = max;
        fighter.ReviveInvincibleMs = 2000; // active invincibility: nothing, no status
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10, Status: PlayerStatus.Slow, NormalMob: 8800114));
        Assert.AreEqual(max, game.Chara.Hp);
        Assert.IsFalse(fighter.Slowed);
        fighter.ReviveInvincibleMs = 0;

        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10, Status: PlayerStatus.Slow, NormalMob: 8800114));
        long after = game.Chara.Hp;
        Assert.AreEqual(max - max * 10 / 100, after);
        Assert.IsTrue(fighter.Slowed);
        Assert.IsTrue(combat.Hurt.Invincible, "the passive second");

        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10, Status: PlayerStatus.Reverse, NormalMob: 8800115));
        Assert.AreEqual(after, game.Chara.Hp);
        Assert.IsFalse(fighter.Reversed);

        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 0, Status: PlayerStatus.Stun)); // the Boogie's cast is a skill
        Assert.IsTrue(fighter.Stunned);
        Assert.AreEqual(after, game.Chara.Hp);
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10));
        Assert.IsTrue(game.Chara.Hp < after, "a boss attack goes through");

        combat.Hurt.Clear();
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10, Status: PlayerStatus.Reverse, NormalMob: 8800115));
        Assert.IsTrue(fighter.Reversed);
        Assert.IsTrue(fighter.ReverseLeftMs <= Fighter.ReverseMs); // status resistance shortens it
    }

    // T-20261224201227: the Punco's Poison takes 100 a second but never the last HP; the active invincibility blocks a bite, the passive second does not.
    [TestMethod]
    public void Poison_Takes100_ButNeverTheLastHp()
    {
        using var game = GameInTheFightRoom();
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        TestGame.Call(game, "RefreshStats");
        game.Chara!.Hp = 250;
        TestGame.Call(game, "PoisonHurts");
        Assert.AreEqual(150, game.Chara.Hp);
        combat.Fighter.ReviveInvincibleMs = 2000;
        TestGame.Call(game, "PoisonHurts");
        Assert.AreEqual(150, game.Chara.Hp, "active invincibility");
        combat.Fighter.ReviveInvincibleMs = 0;
        combat.Hurt.Apply(game.Chara, 1); // the passive second
        TestGame.Call(game, "PoisonHurts");
        Assert.AreEqual(49, game.Chara.Hp);
        TestGame.Call(game, "PoisonHurts");
        TestGame.Call(game, "PoisonHurts");
        Assert.AreEqual(1, game.Chara.Hp);
        Assert.IsFalse(combat.Death.Dead);
    }

    // T-20261224201227: the single player world is told that he lies down, so its hurts are judged with the prone box.
    [TestMethod]
    public void LocalWorld_IsToldThatHeLiesDown()
    {
        using var game = GameInTheFightRoom();
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        Assert.IsFalse(world.Players.IsProne(0));
        TestGame.Get<PlayerMover>(game, "_mover").Action = "prone";
        Tick(game);
        Assert.IsTrue(world.Players.IsProne(0));
    }

    // T-20261224201227: the game's own step takes the poison's 100 once a second has run.
    [TestMethod]
    public void Poisoned_AnUpdateOfASecond_Takes100()
    {
        using var game = GameInTheFightRoom();
        TestGame.Call(game, "LoadDollAssets", new List<int>()); // the frame step reads the body actions' times
        TestGame.Call(game, "RefreshStats");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        game.Chara!.Hp = 250;
        fighter.SetStatus(PlayerStatus.Poison, Fighter.PoisonMs);
        TestGame.Call(game, "UpdateWorld", 1f, 1000f, default(Microsoft.Xna.Framework.Input.KeyboardState), false);
        Assert.AreEqual(150, game.Chara.Hp);
    }

    // The Pachu's blow blinds for 3 s whatever the status resistance (WZ ignoreResist), and the State's second byte tells the others whose hit plays on him.
    [TestMethod]
    public void Blind_IgnoresResistance_AndTheStateSaysIt()
    {
        using var game = GameInTheFightRoom();
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        byte More() => (byte)typeof(MushTownGame).GetProperty("OwnStateMore", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        TestGame.Call(game, "RefreshStats");
        game.Chara!.Hp = (long)TestGame.Call(game, "MaxHpNow")!;
        Assert.AreEqual(0, More());

        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(Battle, 10, Status: PlayerStatus.Blind, NormalMob: 8800116));
        Assert.AreEqual((float)Fighter.BlindMs, fighter.BlindLeftMs);
        Assert.AreEqual((byte)(Net.StateBlind | 4 << Net.StateHitShift), More());

        foreach (var picture in TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings")) picture.Update(1f);
        TestGame.Call(game, "CollectDeadAreaWarnings");
        Assert.AreEqual(Net.StateBlind, More(), "the hit picture is over");

        fighter.SetStatus(PlayerStatus.Poison, Fighter.PoisonMs);
        Assert.AreEqual((byte)(Net.StateBlind | Net.StatePoison), More());
    }

    // A teammate a summon hit shows its picture here, once per hit; his State's statuses are drawn on him.
    [TestMethod]
    public void Peer_HitBySummon_PlaysItsPictureOnce()
    {
        using var game = GameInTheFightRoom();
        var pictures = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings");
        int before = pictures.Count;
        void State(int hit, bool blinded = false) => TestGame.Call(game, "ApplyRemote",
            new RemoteEvent(false, 7, Battle, 100, 86, Net.ActStand, 0, true, Poisoned: true, Blinded: blinded, MinionHit: hit));

        State(8800114);
        State(8800114);
        Assert.AreEqual(before + 1, pictures.Count);
        Assert.AreEqual((100f, 86f), pictures[^1].Place, "at his feet");
        State(0, blinded: true);
        State(8800114, blinded: true);
        Assert.AreEqual(before + 2, pictures.Count, "a new hit");

        var peer = ((System.Collections.IDictionary)typeof(MushTownGame).GetField("_remotes", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!)[7];
        var art = (PeerArt)peer!;
        Assert.IsTrue(art.Poisoned && art.BlindSince != null);
    }

    // The power-up on this screen: the icon's time on the mob, and on the caster the effect.
    [TestMethod]
    public void MobPower_MarksTheMob_AndPlaysTheCastersEffect()
    {
        using var game = GameInTheFightRoom();
        TestGame.Call(game, "PoseFightExtra", 900090, 8800112, 0, 86);
        var mob = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[900090];
        var pictures = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings");
        int before = pictures.Count;

        TestGame.Call(game, "ApplyMobPower", new MobPowerEvent(900090, 30000, false));
        Assert.AreEqual((30000f, before), (mob.PowerLeftMs, pictures.Count));
        TestGame.Call(game, "ApplyMobPower", new MobPowerEvent(900090, 30000, true));
        Assert.AreEqual(before + 1, pictures.Count);
        TestGame.Call(game, "ApplyMobPower", new MobPowerEvent(123456, 30000, true)); // a mob of another map: nothing
        Assert.AreEqual(before + 1, pictures.Count);
    }

    // Reversed (the Opachu): the Right key walks him left.
    [TestMethod]
    public void Reverse_SwapsTheLeftAndRightKeys()
    {
        using var game = GameInTheFightRoom();
        TestGame.Call(game, "LoadDollAssets", new List<int>()); // the frame step reads the body actions' times
        TestGame.Call(game, "RefreshStats");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var right = new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.Right);
        float Walk()
        {
            float from = mover.X;
            for (int i = 0; i < 30; i++) TestGame.Call(game, "UpdateWorld", 1f / 60, 1000f / 60, right, false);
            return mover.X - from;
        }
        Assert.IsTrue(Walk() > 0);
        fighter.ReverseLeftMs = Fighter.ReverseMs;
        Assert.IsTrue(Walk() < 0);
        Assert.IsFalse(mover.FacingRight);
    }

    // The last count: the other popup, and its OK goes to the lobby.
    [TestMethod]
    public void BattleMap_LastCount_OkGoesToTheLobby()
    {
        using var game = GameInTheFightRoom();
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        world.JoinRoom(Battle, 0)!.Deaths[0] = 1;
        Tick(game);
        world.JoinRoom(Battle, 0)!.LeftMs -= 1000;
        Tick(game);

        DieAndCount(game);
        Assert.AreEqual(0, DeathsLeft(game));
        Assert.AreEqual((false, false, true), Popups(game));
        Tick(game);
        Assert.IsTrue(Dead(game), "he lies there until OK");
        Assert.AreEqual(Battle, MapId(game));

        TestGame.Call(game, "Revive");

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsFalse(Dead(game));
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara!.BossReturnMap, "the trip's town stays for west00");
    }

    // The room's time is up: the game frame takes the player to the lobby, a dead one stands up first.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BattleMap_TimeUp_TheFrameSendsHimToTheLobby(bool dead)
    {
        using var game = GameInTheFightRoom();
        TestGame.Call(game, "LoadDollAssets", new List<int>()); // the frame step reads the body actions' times
        if (dead) DieAndCount(game);
        TestGame.Get<MapSession>(game, "_mapSession").Local!.JoinRoom(Battle, 0)!.LeftMs = 1;

        TestGame.Call(game, "UpdateWorld", 1f / 60, 1000f / 60, new Microsoft.Xna.Framework.Input.KeyboardState(), false);

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsFalse(Dead(game));
        Assert.IsTrue(game.Chara!.Hp > 0);
        Assert.IsNull(game.BossRoom);
    }

    // The link drops while he lies dead: the local world's new room tells 5 counts, and a popup must still stand (or the blocker holds him for good).
    [TestMethod]
    public void BattleMap_NewRoomWhileDead_APopupStillStands()
    {
        using var game = GameInTheFightRoom();
        DieAndCount(game);

        TestGame.Call(game, "StartLocalWorld");
        Tick(game);
        TestGame.Call(game, "SyncDeathPopup");

        Assert.AreEqual(5, DeathsLeft(game));
        Assert.AreEqual((false, true, false), Popups(game));
        TestGame.Call(game, "Revive");
        Assert.IsFalse(Dead(game));
        Assert.AreEqual(Battle, MapId(game));
    }

    // He quit lying dead (the save says HP 0): in a boss field (the save has him in the lobby) he enters the game full, so the death is not counted a second time.
    [TestMethod]
    [DataRow(Battle, true)]
    [DataRow(40000, false)] // a map without NPCs: their minimap icons need a graphics device
    public void EnterGame_AtZeroHp_IsFullInABossFieldOnly(int map, bool full)
    {
        using var game = GameAtTown();
        TestGame.Call(game, "LoadMapData", map);
        game.Chara!.Hp = 0;
        game.Chara.Mp = 0;
        TestGame.Set(game, "_ui", new UiText(null!, "no-fonts")); // entering builds the HUD scene
        TestGame.Get<LoadingScreen>(game, "_loading").Start(new LoadingSetData()); // the loading screen it leaves

        TestGame.Call(game, "FinishEnterGame");

        Assert.AreEqual(full, game.Chara.Hp > 0);
        Assert.AreEqual(full, game.Chara.Mp > 0);
    }

    // A map that is no boss battle map keeps the town popup.
    [TestMethod]
    public void NormalMap_Death_KeepsTheTownPopup()
    {
        using var game = GameAtTown();
        TestGame.Set(game, "_ui", new UiText(null!, "no-fonts"));
        TestGame.Call(game, "BuildDeathScene");
        TestGame.Call(game, "Die");
        TestGame.Call(game, "SyncDeathPopup");
        Assert.AreEqual((true, false, false), Popups(game));
    }

    // Opening Amon's talk shows his two official lines together and does not change the map.
    [TestMethod]
    public void AmonTalk_ShowsBothOfficialLines_AndDoesNotTravel()
    {
        using var game = GameInBattleMap();
        CollectionAssert.AreEqual(
            new[]
            {
                "Talk to me anytime if you want to drop out.",
                "It won't get any easier up ahead..."
            },
            game.NpcLines(Amon), "the exported info/speak lines");

        TestGame.Call(game, "OpenTalk", Amon, true);

        Assert.AreEqual(Amon, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game), "opening the talk never leaves the battle map");
        var pages = (List<string>)TestGame.Call(game, "TalkPages")!;
        Assert.AreEqual(1, pages.Count);
        StringAssert.Contains(pages[0], "Talk to me anytime if you want to drop out.");
        StringAssert.Contains(pages[0], "It won't get any easier up ahead...");
    }

    // Clicking Amon in the battle map goes through the real click entry: the talk opens and the map does not change.
    [TestMethod]
    public void NpcClick_Amon_OpensTheTalk_AndStaysInTheBattleMap()
    {
        using var game = GameInBattleMap();
        TestGame.Get<TextureResources>(game, "_resources").Textures[$"npc/{Amon}.png"] = FakeTexture(32, 32);
        var amon = TestGame.Get<MapSession>(game, "_mapSession").NpcArts.Single(a => a.Spawn.NpcId == Amon);
        var frame = ((Point, string))TestGame.Call(game, "NpcFrame", amon)!;
        var camera = TestGame.Get<CameraComp>(game, "_camera");

        TestGame.Call(game, "NpcClick", frame.Item1.X - camera.X + 16, frame.Item1.Y - camera.Y + 16);

        Assert.AreEqual(Amon, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game));
    }

    // Amon's Leave row is there for him only, and only its action goes back to the lobby.
    [TestMethod]
    public void AmonTalk_HasTheLeaveRow_OtherNpcsDoNot()
    {
        using var game = GameInBattleMap();
        Assert.IsTrue(game.NpcHasLeave(Amon));
        Assert.IsFalse(game.NpcHasLeave(Adobis));
    }

    // The Amon dialogue scene carries the talkleave button, and pressing it goes to the lobby.
    [TestMethod]
    public void AmonTalk_Scene_LeaveButton_GoesToTheLobby()
    {
        using var game = GameInBattleMap();
        using var ui = TalkSceneSetup(game, Amon);
        TestGame.Call(game, "OpenTalk", Amon, true);
        TestGame.Call(game, "BuildTalkScene");
        var leave = TalkButton(game, "talkleave");
        Assert.IsNotNull(leave, "Amon's dialogue has the Leave row");

        leave!.Press();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsNull(game.BossRoom);
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // The Adobis dialogue scene has no talkleave button.
    [TestMethod]
    public void OtherNpcTalk_Scene_HasNoLeaveButton()
    {
        using var game = GameInBattleMap();
        using var ui = TalkSceneSetup(game, Adobis);
        TestGame.Call(game, "OpenTalk", Adobis, true);
        TestGame.Call(game, "BuildTalkScene");
        Assert.IsTrue(TestGame.Get<GameObject>(game, "_talkHost").Children.Count > 0, "the dialogue scene is built");
        Assert.IsNull(TalkButton(game, "talkleave"), "Adobis's dialogue has no Leave row");
    }

    [TestMethod]
    public void AmonLeave_ReturnsToTheLobby_NotTheTown()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "OpenTalk", Amon, true);

        game.LeaveBossRoom();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "the talk closes with the map change");
        Assert.IsNull(game.BossRoom);
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // Closing Amon's talk keeps the battle map and the trip's town.
    [TestMethod]
    public void AmonTalk_EndChat_DoesNotChangeTheMap()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "OpenTalk", Amon, true);

        TestGame.Call(game, "TalkAction", "End Chat");

        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
        Assert.IsTrue(game.InBossField);
    }

    // The exporter's map list keeps the battle map.
    [TestMethod]
    public void BattleMap_IsInTheExportedMapList()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string path = Path.Combine(root, "MushTown.Exporter", "Export", "lists", "maps.json");
        Assert.IsTrue(File.Exists(path), $"missing {path}");
        var ids = JsonSerializer.Deserialize<int[]>(File.ReadAllText(path))!;
        CollectionAssert.Contains(ids, Battle);
    }
}
