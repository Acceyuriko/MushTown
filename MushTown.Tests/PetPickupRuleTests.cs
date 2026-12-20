using MushTown.Shared;

namespace MushTown.Tests;

// The pets' pickup box, ownership and set count (T-20261215142552), shared by the client scan and the server's legal box.
[TestClass]
public sealed class PetPickupRuleTests
{
    [TestMethod]
    public void Interval_IsTheOld200msDividedByFive()
    {
        Assert.AreEqual(40, PetPickup.IntervalMs);
    }

    [TestMethod]
    public void AskWindow_StaysAtTheOld200ms()
    {
        Assert.AreEqual(200, PetPickup.AskWindowMs);
    }

    [TestMethod]
    public void Inside_IsThePetsOwnRectangle_AndTheBoxEdgesCount()
    {
        Assert.IsTrue(PetPickup.Inside(100, 100, 400, 100, false)); // 300 right
        Assert.IsTrue(PetPickup.Inside(100, 100, -200, 100, false)); // 300 left
        Assert.IsTrue(PetPickup.Inside(100, 100, 100, -100, false)); // 200 up
        Assert.IsTrue(PetPickup.Inside(100, 100, 100, 300, false)); // 200 down
        Assert.IsFalse(PetPickup.Inside(100, 100, 401, 100, false)); // one past X
        Assert.IsFalse(PetPickup.Inside(100, 100, -201, 100, false));
        Assert.IsFalse(PetPickup.Inside(100, 100, 100, -101, false)); // one past up
        Assert.IsFalse(PetPickup.Inside(100, 100, 100, 301, false)); // one past down
    }

    [TestMethod]
    public void Inside_ThreeSameSetPets_AddOnlyUpAndDown()
    {
        Assert.IsTrue(PetPickup.Inside(100, 100, 100, -135, true)); // 235 up
        Assert.IsTrue(PetPickup.Inside(100, 100, 100, 370, true)); // 270 down
        Assert.IsFalse(PetPickup.Inside(100, 100, 100, -136, true)); // 236 up: out
        Assert.IsFalse(PetPickup.Inside(100, 100, 100, 371, true)); // 271 down: out
        Assert.IsTrue(PetPickup.Inside(100, 100, 400, 100, true)); // X stays 300
        Assert.IsFalse(PetPickup.Inside(100, 100, 401, 100, true));
    }

    [TestMethod]
    public void Mine_OnlyTheOwner_AndPlayerDropsBelongToNobody()
    {
        Assert.IsTrue(PetPickup.Mine(0, 0)); // local play
        Assert.IsTrue(PetPickup.Mine(7, 7));
        Assert.IsFalse(PetPickup.Mine(7, 8));
        Assert.IsFalse(PetPickup.Mine(-1, -1));
        Assert.IsFalse(PetPickup.Mine(-1, 7));
        Assert.IsFalse(PetPickup.Mine(-1, 0));
    }

    [TestMethod]
    public void SetCount_CountsDistinctPetIdsOfOneSet()
    {
        var items = new Dictionary<int, ItemData>
        {
            [5002197] = new() { ItemId = 5002197, PetSetId = 812 },
            [5002198] = new() { ItemId = 5002198, PetSetId = 812 },
            [5002199] = new() { ItemId = 5002199, PetSetId = 812 },
            [5002561] = new() { ItemId = 5002561, PetSetId = 940 },
            [5000001] = new() { ItemId = 5000001 },
        };
        CharaSlot Pets(params int?[] ids) => new() { PetSlots = ids.Select(id => id == null ? null : new CashPiece { ItemId = id.Value }).ToList() };

        Assert.AreEqual(1, PetSetRule.Count(Pets(5002197, null, null), 812, items));
        Assert.AreEqual(2, PetSetRule.Count(Pets(5002197, 5002198, null), 812, items));
        Assert.AreEqual(3, PetSetRule.Count(Pets(5002197, 5002198, 5002199), 812, items));
        Assert.AreEqual(2, PetSetRule.Count(Pets(5002197, 5002197, 5002198), 812, items));
        Assert.AreEqual(2, PetSetRule.MaxCount(Pets(5002197, 5002198, 5002561), items));
        Assert.AreEqual(3, PetSetRule.MaxCount(Pets(5002197, 5002198, 5002199), items));
        Assert.AreEqual(1, PetSetRule.Count(Pets(5002197, 5002561, null), 812, items));
        Assert.AreEqual(0, PetSetRule.Count(Pets(5000001, null, null), 0, items));
        Assert.AreEqual(0, PetSetRule.Count(Pets(5000001, null, null), 812, items));
        Assert.AreEqual(0, PetSetRule.Count(Pets(9999999, null, null), 812, items));
    }
}
