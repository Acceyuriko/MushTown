using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Familiar bonus (T-20261207161942) through the game's own paths: the stat snapshot that the panel, the Build, the Combat Power and the equipment compare
// all read (SnapshotOf), and the recovery payout.
[TestClass]
public class FamiliarGameTests
{
    private const int Glove = 1082609;

    private static T Call<T>(MushTownGame game, string method, params object[] args) =>
        (T)typeof(MushTownGame).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, args)!;

    private static (MushTownGame Game, CharaSlot Chara) Setup(int job = StatTables.FirePoisonMage)
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = job, Mesos = 1000 };
        var game = TestGame.Loaded("familiar.png", chara);
        try
        {
            TestGame.Call(game, "RefreshStats");
            return (game, chara);
        }
        catch { game.Dispose(); throw; }
    }

    private static StatSnapshot Snapshot(MushTownGame game, CharaSlot chara, IReadOnlyList<EquipPiece> gear) =>
        Call<StatSnapshot>(game, "SnapshotOf", chara, gear);

    [TestMethod]
    public void TheSnapshot_CarriesTheFamiliar_AndSoDoesTheCombatPower()
    {
        var (game, chara) = Setup();
        using (game)
        {
            var gear = new List<EquipPiece>();
            var snap = Snapshot(game, chara, gear);
            Assert.AreEqual(6, snap.Modifiers.Count(m => m.Label == "Familiar"), "the six records came through the game's one snapshot path");
            var stripped = StatAggregator.Aggregate(snap.Modifiers.Where(m => m.Label != "Familiar"));
            var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
            long with = CombatPower.OfGear(snap, chara.Job, gear, items);
            long without = CombatPower.OfGear(stripped, chara.Job, gear, items);
            Assert.IsTrue(with > without, $"Combat Power {with} must be above {without}");
        }
    }

    // The equipment compare reads the same snapshot: with the Familiar left out of the read, the power change of wearing a glove is another number.
    [TestMethod]
    public void TheEquipCompare_ReadsTheFamiliarToo()
    {
        var (game, chara) = Setup();
        using (game)
        {
            var piece = chara.NewPlainPiece(Glove);
            piece.Enhance = new EquipEnhance { Stars = 17 };
            var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
            var real = game.CompareEquip(piece)!;
            var stripped = EquipCompare.Of(new List<EquipPiece>(), piece, items, gear =>
            {
                var snap = Snapshot(game, chara, gear);
                var bare = StatAggregator.Aggregate(snap.Modifiers.Where(m => m.Label != "Familiar"));
                return new GearReading(bare, CombatPower.OfGear(bare, chara.Job, gear, items));
            });
            Assert.AreNotEqual(stripped.PowerDelta, real.PowerDelta, "the Familiar's attack percent changes what the glove is worth");
            Assert.IsTrue(real.PowerDelta > stripped.PowerDelta);
        }
    }

    [TestMethod]
    public void ThePayout_RestoresFifteenPercent_UpToTheMax_AndEveryJob()
    {
        var (game, chara) = Setup();
        using (game)
        {
            long maxHp = Call<long>(game, "MaxHpNow"), maxMp = Call<long>(game, "MaxMpNow");
            Assert.IsTrue(maxHp > 1000 && maxMp > 1000);
            chara.Hp = 0;
            chara.Mp = 0;
            Call<object?>(game, "PayoutFamiliar");
            Assert.AreEqual(maxHp * 15 / 100, chara.Hp);
            Assert.AreEqual(maxMp * 15 / 100, chara.Mp);
            chara.Hp = maxHp - 1;
            chara.Mp = maxMp;
            Call<object?>(game, "PayoutFamiliar");
            Assert.AreEqual(maxHp, chara.Hp, "capped");
            Assert.AreEqual(maxMp, chara.Mp);
        }
    }

    // The other recovery in the game is Infinity (a Fire/Poison Mage): both pay in the same tick and the two add up.
    [TestMethod]
    public void ThePayout_AddsToInfinity()
    {
        var (game, chara) = Setup();
        using (game)
        {
            long maxHp = Call<long>(game, "MaxHpNow");
            chara.Hp = 1;
            Call<object?>(game, "PayoutInfinity");
            long afterInfinity = chara.Hp;
            Assert.IsTrue(afterInfinity > 1, "Infinity pays");
            Call<object?>(game, "PayoutFamiliar");
            Assert.AreEqual(afterInfinity + maxHp * 15 / 100, chara.Hp, "the Familiar adds its own 15%");
        }
    }

    // The wiring: the world step pays it when the clock fires, not before. A test game has no map, so the step stops at the feet (PlayerMover has no ground)
    // after the recovery lines; that stop is expected here and is all the catch below swallows.
    private static void Step(MushTownGame game, float seconds)
    {
        var step = typeof(MushTownGame).GetMethod("UpdateWorld", BindingFlags.NonPublic | BindingFlags.Instance)!;
        try
        {
            step.Invoke(game, new object[] { seconds, seconds * 1000f, default(Microsoft.Xna.Framework.Input.KeyboardState), true });
        }
        catch (TargetInvocationException e) when (e.InnerException is NullReferenceException && e.InnerException.StackTrace!.Contains("PlayerMover.Update")) { }
    }

    // The test game already ran frames, so the clock is part way: step 0.5 s at a time until the first payout, then check one whole period from there.
    // A job without Infinity (a Hero here), so the Familiar is the only recovery in the step.
    [TestMethod]
    public void TheWorldStep_PaysItOnTheClock()
    {
        var (game, chara) = Setup(112);
        using (game)
        {
            long maxHp = Call<long>(game, "MaxHpNow");
            long paid = maxHp * 15 / 100;
            chara.Hp = 1;
            int steps = 0;
            while (chara.Hp == 1 && steps++ < 21) Step(game, 0.5f);
            Assert.AreEqual(1 + paid, chara.Hp, "the first payout came within one period");
            Step(game, 9.4f);
            Assert.AreEqual(1 + paid, chara.Hp, "9.4 s after a payout: not yet");
            Step(game, 0.7f);
            Assert.AreEqual(1 + 2 * paid, chara.Hp, "a period later: paid once more");
        }
    }
}
