using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261221002830: the three pets of one player keep their own random timing. Each view has its own random source; a turn to the
// player's new facing and a jump or drop off an edge wait for a time drawn once, so the three do not move as one.
[TestClass]
public class PetRandomTests
{
    private static readonly PetArt Art = MakeArt();

    private static PetArt MakeArt()
    {
        var art = new PetArt { PetId = 1 };
        foreach (string action in PetView.Actions)
            art.Actions[action] = Enumerable.Range(0, action == "stand1" ? 6 : 1)
                .Select(_ => new PetArtFrame { Image = "x", Delay = 100 }).ToList();
        return art;
    }

    private static PetView View(int index, int uid, Func<PetOwner> master, MapData map, int randomOwnerId = 0)
    {
        var view = new PetView
        {
            Master = master,
            Map = () => map,
            Teleport = new PetTeleportFx(),
            Slot = 0,
            Index = index,
            Uid = uid,
            ItemId = 5002197 + index,
            RandomOwnerId = randomOwnerId,
            Data = Art,
        };
        view.Place(master(), false);
        return view;
    }

    // Three pets standing by the player: he turns, and each one starts its own turn on a different frame.
    [TestMethod]
    public void ThreeStandingPets_StartTurningOnTheirOwnFrames()
    {
        var ground = new FootholdItem { X1 = -1000, Y1 = 100, X2 = 1000, Y2 = 100 };
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -2000, VrRight = 2000, VrTop = -2000, VrBottom = 2000 },
            Footholds = new List<FootholdItem> { ground },
        };
        bool right = true;
        PetOwner Owner() => new(0, 100, right, ground, false);
        var views = Enumerable.Range(0, 3).Select(i => View(i, 101 + i, Owner, map)).ToArray();
        right = false;
        var firstTurn = new int[3];
        for (int frame = 1; frame <= 120; frame++)
        {
            foreach (var view in views) view.Update(1f / 60);
            for (int i = 0; i < views.Length; i++)
                if (firstTurn[i] == 0 && views[i].Action == "stand1") firstTurn[i] = frame;
        }
        Assert.IsTrue(firstTurn.All(f => f > 0), "all three turned within two seconds");
        Assert.AreEqual(3, firstTurn.Distinct().Count(), $"the turn waits are separate: {string.Join(",", firstTurn)}");
    }

    // Three pets on a ledge above the player: each one drops off the edge after its own wait.
    [TestMethod]
    public void ThreePetsCrossingToThePlayer_JumpOnTheirOwnFrames()
    {
        var ledge = new FootholdItem { X1 = 0, Y1 = 100, X2 = 200, Y2 = 100 };
        var floor = new FootholdItem { X1 = -1000, Y1 = 300, X2 = 1000, Y2 = 300 };
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -2000, VrRight = 2000, VrTop = -2000, VrBottom = 2000 },
            Footholds = new List<FootholdItem> { ledge, floor },
        };
        PetOwner Owner() => new(0, 300, true, floor, false);
        var views = Enumerable.Range(0, 3).Select(i => View(0, 201 + i, Owner, map)).ToArray();
        foreach (var view in views)
        {
            view.X = 0;
            view.Y = 100;
            view.Ground = ledge;
        }
        var firstJump = new int[3];
        for (int frame = 1; frame <= 120; frame++)
        {
            foreach (var view in views) view.Update(1f / 60);
            for (int i = 0; i < views.Length; i++)
                if (firstJump[i] == 0 && views[i].Action == "jump") firstJump[i] = frame;
        }
        Assert.IsTrue(firstJump.All(f => f > 0), "all three left the ledge within two seconds");
        Assert.AreEqual(3, firstJump.Distinct().Count(), $"the drop waits are separate: {string.Join(",", firstJump)}");
    }

    // Two different players have the same pet at the same index: their first turn still comes on different frames.
    [TestMethod]
    public void TwoPeerPets_SamePetAtTheSameIndex_StartTurningOnTheirOwnFrames()
    {
        var ground = new FootholdItem { X1 = -1000, Y1 = 100, X2 = 1000, Y2 = 100 };
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -2000, VrRight = 2000, VrTop = -2000, VrBottom = 2000 },
            Footholds = new List<FootholdItem> { ground },
        };
        bool right = true;
        PetOwner Owner() => new(0, 100, right, ground, false);
        var views = new[] { View(0, 0, Owner, map, 501), View(0, 0, Owner, map, 502) };
        right = false;
        var firstTurn = new int[views.Length];
        for (int frame = 1; frame <= 120; frame++)
        {
            foreach (var view in views) view.Update(1f / 60);
            for (int i = 0; i < views.Length; i++)
                if (firstTurn[i] == 0 && views[i].Action == "stand1") firstTurn[i] = frame;
        }
        Assert.IsTrue(firstTurn.All(f => f > 0), "both turned within two seconds");
        Assert.AreNotEqual(firstTurn[0], firstTurn[1], $"the two players' turn waits are separate: {string.Join(",", firstTurn)}");
    }

    // Two different players have the same pet at the same index: each leaves the ledge after its own wait.
    [TestMethod]
    public void TwoPeerPets_SamePetAtTheSameIndex_JumpOnTheirOwnFrames()
    {
        var ledge = new FootholdItem { X1 = 0, Y1 = 100, X2 = 200, Y2 = 100 };
        var floor = new FootholdItem { X1 = -1000, Y1 = 300, X2 = 1000, Y2 = 300 };
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -2000, VrRight = 2000, VrTop = -2000, VrBottom = 2000 },
            Footholds = new List<FootholdItem> { ledge, floor },
        };
        PetOwner Owner() => new(0, 300, true, floor, false);
        var views = new[] { View(0, 0, Owner, map, 501), View(0, 0, Owner, map, 502) };
        foreach (var view in views)
        {
            view.X = 0;
            view.Y = 100;
            view.Ground = ledge;
        }
        var firstJump = new int[views.Length];
        for (int frame = 1; frame <= 120; frame++)
        {
            foreach (var view in views) view.Update(1f / 60);
            for (int i = 0; i < views.Length; i++)
                if (firstJump[i] == 0 && views[i].Action == "jump") firstJump[i] = frame;
        }
        Assert.IsTrue(firstJump.All(f => f > 0), "both left the ledge within two seconds");
        Assert.AreNotEqual(firstJump[0], firstJump[1], $"the two players' drop waits are separate: {string.Join(",", firstJump)}");
    }
}
