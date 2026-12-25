using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261222220531: Zakum's Stun and Slow, and the battle map's potion cooldown, run through the real casts, frame step and the three
// ways a potion is drunk (quick slot key, pet, double click in the bag). Needs the exported skills and maps.
[TestClass]
public class PlayerStatusTests
{
    private const float FrameMs = 1000f / 60;
    private const int Red = ItemData.RedPotion, Blue = ItemData.BluePotion;

    private static MushTownGame Game(string shot)
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage, Hp = 30000, Mp = 100000 };
        var game = TestGame.Loaded(shot, chara);
        try
        {
            var map = new MapData
            {
                Info = new MapInfo { VrLeft = -1000, VrTop = -1000, VrRight = 1000, VrBottom = 500 },
                Footholds = { new FootholdItem { X1 = -900, Y1 = 0, X2 = 900, Y2 = 0 }, new FootholdItem { X1 = -900, Y1 = -300, X2 = 900, Y2 = -300 } },
            };
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000, map);
            TestGame.Call(game, "LoadDollAssets", new List<int>());
            TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "RefreshStats");
            var mover = TestGame.Get<PlayerMover>(game, "_mover");
            mover.Map = map;
            mover.X = 0;
            mover.Y = 0;
            mover.Ground = map.Footholds[0];
            foreach (int id in new[] { WzSkillData.Teleport, WzSkillData.Blink, WzSkillData.RopeLift })
                TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills")[id].VSkill = false; // a V skill would need a node
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static Fighter FighterOf(MushTownGame game) => TestGame.Get<CombatSession>(game, "_combat").Fighter;

    // How long a status of baseMs lasts on this character: cut by the share the stat panel shows for his status resistance.
    private static float Cut(MushTownGame game, int baseMs) =>
        baseMs * (100 - StatDisplay.StatusReductionPct((int)TestGame.Get<StatSnapshot>(game, "_stats").Additive(StatKey.STATUS_RESISTANCE))) / 100;

    private static void Step(MushTownGame game, params Keys[] held) =>
        TestGame.Call(game, "UpdateWorld", FrameMs / 1000, FrameMs, new KeyboardState(held), false);

    // The four movement skills, with Right held (Teleport): what moved, rose or was paid.
    private static (float X, float Y, long Hp, long Mp, bool Rising) CastTheFour(MushTownGame game)
    {
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        TestGame.Set(game, "_dirNow", 1);
        TestGame.Call(game, "CastSkill", WzSkillData.Teleport);
        TestGame.Call(game, "CastSkill", WzSkillData.Blink);
        TestGame.Call(game, "UpdateManaWave", true, true);
        TestGame.Call(game, "CastSkill", WzSkillData.RopeLift);
        return (mover.X, mover.Y, chara.Hp, chara.Mp, TestGame.Get<bool>(game, "_ropeLift"));
    }

    [TestMethod]
    public void Slow_StopsTeleportBlinkManaWaveAndRopeLift_AndWalksAtHalfTheBaseSpeed()
    {
        using var game = Game("status-slow.png");
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        float walk = (float)TestGame.Call(game, "OwnWalk")!;
        game.ApplyPlayerStatus(PlayerStatus.Slow);
        Assert.AreEqual(Cut(game, 4000), FighterOf(game).SlowLeftMs, "4 s, cut by the character's status resistance");
        Assert.AreEqual(PlayerMover.WalkSpeed / 2f, (float)TestGame.Call(game, "OwnWalk")!);

        Assert.AreEqual((0f, 0f, chara.Hp, chara.Mp, false), CastTheFour(game), "nothing moves, nothing is paid");

        FighterOf(game).Tick(4000);
        Assert.IsFalse(FighterOf(game).Slowed);
        Assert.AreEqual(walk, (float)TestGame.Call(game, "OwnWalk")!);
        long hp = chara.Hp;
        TestGame.Set(game, "_dirNow", 1);
        TestGame.Call(game, "CastSkill", WzSkillData.Teleport);
        Assert.IsTrue(TestGame.Get<PlayerMover>(game, "_mover").X > 0, "the Teleport works again");
        TestGame.Call(game, "CastSkill", WzSkillData.Blink);
        Assert.IsTrue(chara.Hp < hp, "Blink is paid again");
        long afterBlink = chara.Mp;
        TestGame.Call(game, "UpdateManaWave", true, true);
        Assert.IsTrue(chara.Mp < afterBlink, "Mana Wave is paid again");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 0;
        mover.Y = 0;
        mover.Ground = TestGame.Get<MapSession>(game, "_mapSession").Map.Footholds[0];
        TestGame.Call(game, "CastSkill", WzSkillData.RopeLift);
        Assert.IsTrue(TestGame.Get<bool>(game, "_ropeLift"), "Rope Lift rises again");
    }

    [TestMethod]
    public void Stun_StopsWalkTurnJumpAttackAndSkills_ButAPotionIsDrunk()
    {
        using var game = Game("status-stun.png");
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        Assert.IsTrue(Inventory.Add(chara, "use", Red, 5));
        game.Input.Install(KeyDefaults.Table());
        chara.Gear = new() { new EquipPiece { ItemId = ItemData.StarterWand } }; // without a weapon the attack key swings nothing
        TestGame.Call(game, "RefreshStats");
        void Hold(params Keys[] keys) => game.Input.Poll(new KeyboardState(keys), Point.Zero, false, false, 0);
        mover.FacingRight = false;
        game.ApplyPlayerStatus(PlayerStatus.Stun);
        Assert.AreEqual(Cut(game, 3000), FighterOf(game).StunLeftMs, "3 s, cut by the character's status resistance");

        Hold(Keys.LeftAlt, Keys.LeftControl); // the jump and attack keys
        for (int i = 0; i < 30; i++) Step(game, Keys.Right);
        Assert.AreEqual(0f, mover.X, "no walk");
        Assert.AreEqual(0f, mover.Y, "no jump");
        Assert.AreEqual(0f, FighterOf(game).AttackLock, "no attack");
        Assert.IsFalse(mover.FacingRight, "no turn");
        Hold();
        long hp = chara.Hp, mp = chara.Mp;
        TestGame.Set(game, "_dirNow", 1);
        TestGame.Call(game, "CastSkill", WzSkillData.Teleport);
        TestGame.Call(game, "CastSkill", WzSkillData.Blink);
        Assert.AreEqual((0f, hp, mp), (mover.X, chara.Hp, chara.Mp), "no skill");

        chara.Hp = 1;
        TestGame.Call(game, "DrinkItem", Red);
        Assert.IsTrue(chara.Hp > 1, "the potion is drunk");

        for (int i = 0; i < 180; i++) Step(game);
        Assert.IsFalse(FighterOf(game).Stunned, "3 s later");
        for (int i = 0; i < 30; i++) Step(game, Keys.Right);
        Assert.IsTrue(mover.X > 0, "walks again");
        Hold(Keys.LeftAlt);
        Step(game);
        Step(game);
        Assert.IsTrue(mover.Y < 0, "jumps again");
        Hold(Keys.LeftControl);
        Step(game);
        Assert.IsTrue(FighterOf(game).AttackLock > 0, "attacks again");
    }

    // The exported battle map carries consumeItemCoolTime = 10; the lobby does not.
    [TestMethod]
    public void BattleMap_OnePotionIn10Seconds_ByKeyPetAndBag_AndLeavingLiftsIt()
    {
        using var game = BossRoomClientTests.GameInBattleMap();
        TestGame.Call(game, "RefreshStats");
        var chara = game.Chara!;
        var fighter = FighterOf(game);
        Assert.IsTrue(Inventory.Add(chara, "use", Red, 10));
        Assert.IsTrue(Inventory.Add(chara, "use", Blue, 10));
        (int, int) Left() => (Inventory.Count(chara, "use", Red), Inventory.Count(chara, "use", Blue));
        chara.Hp = chara.Mp = 1;

        TestGame.Call(game, "DrinkItem", Red);
        Assert.AreEqual((9, 10), Left());
        Assert.AreEqual(10000f, fighter.PotionLeftMs);
        Assert.IsTrue(game.PotionTimer(Red).Active && game.PotionTimer(Blue).Active, "the countdown is on every potion");
        TestGame.Call(game, "DrinkItem", Red);
        TestGame.Call(game, "DrinkItem", Blue); // HP and MP potions share it
        chara.PetMpPotion = Blue;
        chara.PetMpThreshold = 90;
        TestGame.Call(game, "DrinkPetPotion", chara, false, 10000L, 10000L);
        var hand = TestGame.Get<CarryHand>(game, "_hand");
        hand.Click(chara, "use", Red, game.Items, 10000, 10000, 0, 0);
        Assert.AreEqual(HandAct.Drank, hand.Click(chara, "use", Red, game.Items, 10000, 10000, 100, 0), "the double click is taken");
        Assert.AreEqual((9, 10), Left(), "the second potion is refused by every way");

        fighter.Tick(9999);
        TestGame.Call(game, "DrinkItem", Red);
        Assert.AreEqual((9, 10), Left(), "9.999 s: still waiting");
        fighter.Tick(1);
        TestGame.Call(game, "DrinkPetPotion", chara, false, 10000L, 10000L);
        Assert.AreEqual((9, 9), Left(), "10 s: the pet drinks");

        game.LeaveBossRoom();
        Assert.AreEqual(0f, fighter.PotionLeftMs, "leaving lifts it at once");
        chara.Hp = 1;
        TestGame.Call(game, "DrinkItem", Red);
        chara.Hp = 1;
        TestGame.Call(game, "DrinkItem", Red);
        Assert.AreEqual((7, 9), Left(), "no cooldown in the lobby");
        Assert.IsFalse(game.PotionTimer(Red).Active);
    }
}
