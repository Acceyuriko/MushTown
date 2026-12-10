using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Hyper Stat levels through the game's own stat path (T-20261114000518): the snapshot the panel, the movement and the damage read
// carries the records of HyperStat.Modifiers, and a character with no levels carries none.
[TestClass]
public class HyperStatGameTests
{
    private static StatSnapshot SnapshotOf(CharaSlot chara)
    {
        using var game = TestGame.Loaded("hyper-stats.png", chara);
        TestGame.Call(game, "RefreshStats");
        return TestGame.Get<StatSnapshot>(game, "_stats");
    }

    [TestMethod]
    public void TheSnapshot_CarriesTheHyperStatRecords()
    {
        var chara = new CharaSlot { Name = "hero", Level = 250, Job = StatTables.FirePoisonMage };
        var before = SnapshotOf(chara);
        chara.Hyper = new Dictionary<int, int> { [80000402] = 5, [80000412] = 4, [80000419] = 3 };
        var snap = SnapshotOf(chara);
        Assert.AreEqual(4, snap.Modifiers.Count(m => m.Source == StatSource.HyperStat), "INT, Ignore Defense, ATT and MATT");
        Assert.AreEqual(before.IntValue(StatKey.INT) + 150, snap.IntValue(StatKey.INT), "INT +30 x 5");
        Assert.AreEqual(before.Multiplier(StatKey.IED_PCT) * 0.88, snap.Multiplier(StatKey.IED_PCT), 1e-9, "Ignore Defense level 4 multiplies the others by 1 - 3 x 4 / 100");
        Assert.AreEqual(before.FinalFlat(StatKey.MATT) + 9, snap.FinalFlat(StatKey.MATT), "MATT +3 x 3");
    }

    [TestMethod]
    public void NoLevels_NoHyperStatRecords()
    {
        var snap = SnapshotOf(new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage });
        Assert.AreEqual(0, snap.Modifiers.Count(m => m.Source == StatSource.HyperStat));
    }
}
