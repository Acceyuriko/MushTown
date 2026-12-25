using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The look and the numbers of pet equipment on the summoned pets (T-20261212142948): the equipment frames of the 18 pairs (nine pets, each with its
// own set's piece and the Luna Crystal Key) line up with the pet's own art, the equipment follows the Pet page at once (wear, swap, take-off,
// taking the pet back, a new map, a relog), and the stat panel and the Build carry the equipment's attack and the 8/18/36 set total once.
[TestClass]
public sealed class PetGearLookTests
{
    private const int PetMap = 1010100;
    private const int Key = 1802653; // the generic piece
    private static readonly (int Pet, int Gear)[] Pairs =
    [
        (5002197, 1802771), (5002198, 1802771), (5002199, 1802772),
        (5002561, 1802969), (5002562, 1802970), (5002563, 1802971),
        (5002665, 1803035), (5002666, 1803035), (5002667, 1803035),
    ];

    private static CharaSlot NewChara()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage };
        Inventory.Ensure(chara);
        return chara;
    }

    private static MushTownGame Game(CharaSlot chara)
    {
        var game = TestGame.Loaded("pet-gear-look.png", chara);
        try
        {
            TestGame.Call(game, "LoadMapData", PetMap);
            TestGame.Call(game, "Spawn");
            TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "SyncPets");
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static Dictionary<int, ItemData> Items(MushTownGame game) => TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
    private static List<PetView> Views(MushTownGame game) => TestGame.Get<List<PetView>>(game, "_pets");
    private static void Sync(MushTownGame game) => TestGame.Call(game, "SyncPets");

    private static void WearPet(CharaSlot chara, int petId)
    {
        Inventory.Add(chara, "cash", petId, 1);
        Assert.IsTrue(PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid));
    }

    private static void WearGear(MushTownGame game, CharaSlot chara, int slot, int gearId)
    {
        Inventory.Add(chara, "cash", gearId, 1);
        Assert.IsTrue(PetEquipment.WearGear(chara, slot, chara.CashPieces!.Last().Uid, Items(game)));
    }

    private static StatSnapshot Snapshot(MushTownGame game)
    {
        TestGame.Call(game, "RefreshStats");
        return TestGame.Get<StatSnapshot>(game, "_stats");
    }

    // What the pets put into the snapshot: the sum of their records (the panel shows ATT and Magic ATT of it).
    private static (double Att, double Mad) PetRecords(StatSnapshot snapshot) =>
        (snapshot.Modifiers.Where(m => m.Label == "Pet" && m.Key == StatKey.ATT).Sum(m => m.Value),
         snapshot.Modifiers.Where(m => m.Label == "Pet" && m.Key == StatKey.MATT).Sum(m => m.Value));

    private static Build BuildSent(MushTownGame game)
    {
        Assert.IsTrue(TestGame.Get<MapSession>(game, "_mapSession").Local!.Players.TryGetBuild(0, out var build));
        return build;
    }

    // The 18 pairs: each pet has the piece of its own set and the Luna Crystal Key. Every one has the five actions, the pet's own frame
    // count and delays (the equipment plays the frame the pet plays), its own origin per frame, and a real picture on disk.
    [TestMethod]
    public void EighteenGearArtGroups_LineUpFrameForFrameWithTheirPets()
    {
        using var game = Game(NewChara());
        string assets = TestGame.Get<string>(game, "_assetsDir");
        int groups = 0;
        foreach (var (petId, own) in Pairs)
        {
            var pet = (PetArt)TestGame.Call(game, "PetArtOf", petId)!;
            foreach (int gearId in new[] { own, Key })
            {
                var gear = (PetArt)TestGame.Call(game, "PetGearArtOf", gearId, petId)!;
                groups++;
                Assert.AreEqual(petId, gear.PetId);
                Assert.AreEqual(gearId, gear.EquipId);
                foreach (string action in PetView.Actions)
                {
                    Assert.AreEqual(pet.Actions[action].Count, gear.Actions[action].Count, $"{gearId} on {petId} {action}");
                    for (int i = 0; i < gear.Actions[action].Count; i++)
                    {
                        var frame = gear.Actions[action][i];
                        Assert.AreEqual(pet.Actions[action][i].Delay, frame.Delay, $"{gearId} on {petId} {action} {i}");
                        Assert.AreEqual($"pet/equip/{gearId}/{petId}/{action}/{i}.png", frame.Image);
                        Assert.IsTrue(new FileInfo(Path.Combine(assets, frame.Image)).Length > 0, frame.Image);
                    }
                }
                Assert.AreSame(gear, TestGame.Call(game, "PetGearArtOf", gearId, petId), "read once");
            }
        }
        Assert.AreEqual(18, groups);
    }

    [TestMethod]
    public void TheEquipmentFollowsThePetPage_WearSwapTakeOffAndTakeBack()
    {
        var chara = NewChara();
        using var game = Game(chara);
        WearPet(chara, 5002197);
        WearPet(chara, 5002197); // the same pet twice
        WearPet(chara, 5002561);
        Sync(game);
        var views = Views(game);
        Assert.AreEqual(3, views.Count);
        Assert.IsTrue(views.All(v => v.Gear == null && v.GearId == 0));

        WearGear(game, chara, 0, 1802771);
        WearGear(game, chara, 1, Key); // another piece on the second Dusk: the two views carry their own piece
        WearGear(game, chara, 2, 1802969);
        Sync(game);
        Assert.AreEqual(1802771, views[0].Gear!.EquipId);
        Assert.AreEqual(Key, views[1].Gear!.EquipId);
        Assert.AreEqual(1802969, views[2].Gear!.EquipId);
        Assert.AreEqual(5002561, views[2].Gear!.PetId);
        Assert.AreNotSame(views[0].Gear, views[1].Gear);

        // A swap shows the new piece at once on the same view (it keeps its place), the old one goes back to the bag.
        var first = views[0];
        first.X += 33;
        float placed = first.X;
        WearGear(game, chara, 0, Key);
        Sync(game);
        Assert.AreSame(first, Views(game)[0], "the pet stays where it walks");
        Assert.AreEqual(placed, first.X);
        Assert.AreEqual(Key, first.Gear!.EquipId);
        Assert.AreEqual(Key, first.GearId);

        // A take-off clears it at once.
        Assert.IsTrue(PetEquipment.TakeOffGear(chara, 2));
        Sync(game);
        Assert.IsNull(views[2].Gear);
        Assert.AreEqual(0, views[2].GearId);

        // Taking the pet back removes its view and its piece with it: nothing is left on the others.
        Assert.IsTrue(PetEquipment.TakeOff(chara, 1));
        Sync(game);
        Assert.AreEqual(2, Views(game).Count);
        Assert.AreSame(first, Views(game)[0]);
        Assert.AreEqual(Key, Views(game)[0].Gear!.EquipId);
        Assert.IsNull(Views(game)[1].Gear);

        // The same pet put on again comes with no piece (a pet in the bag carries none), and a new piece goes on it.
        WearPet(chara, 5002563);
        Sync(game);
        Assert.AreEqual(3, Views(game).Count);
        var liltime = Views(game).Single(v => v.Slot == 1); // it took the empty box 1
        Assert.AreEqual(5002563, liltime.ItemId);
        Assert.IsNull(liltime.Gear);
        WearGear(game, chara, 1, 1802971);
        Sync(game);
        Assert.AreEqual(1802971, liltime.Gear!.EquipId);
    }

    [TestMethod]
    public void AllThreeSets_ShowTheirOwnPiece_AndANewMapAndARelogKeepIt()
    {
        var chara = NewChara();
        using var game = Game(chara);
        int[] pets = [5002197, 5002561, 5002665];
        int[] gears = [1802771, 1802969, 1803035];
        for (int i = 0; i < 3; i++) WearPet(chara, pets[i]);
        for (int i = 0; i < 3; i++) WearGear(game, chara, i, gears[i]);
        Sync(game);
        for (int i = 0; i < 3; i++) Assert.AreEqual(gears[i], Views(game)[i].Gear!.EquipId, $"pet {pets[i]}");

        // A new map puts the pets beside the player again: the views, and what they wear, stay.
        TestGame.Call(game, "LoadMapData", 1000002);
        TestGame.Call(game, "Spawn");
        TestGame.Call(game, "RecoverPets");
        Sync(game);
        for (int i = 0; i < 3; i++) Assert.AreEqual(gears[i], Views(game)[i].Gear!.EquipId);

        // A relog: the save is read back and a new game shows the same pieces on the same pets.
        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        using var again = Game(loaded);
        Assert.AreEqual(3, Views(again).Count);
        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(pets[i], Views(again)[i].ItemId);
            Assert.AreEqual(gears[i], Views(again)[i].Gear!.EquipId);
        }
    }

    // A relog: a new session reads the save with three pets and their pieces, and its first SyncPetBuild sends a Build with their numbers.
    [TestMethod]
    public void ANewSessionWithPets_SendsTheBuildWithTheirNumbersOnItsFirstSync()
    {
        var chara = NewChara();
        using (var first = Game(chara))
        {
            int[] pets = [5002197, 5002561, 5002665];
            int[] gears = [1802771, 1802969, 1803035];
            for (int i = 0; i < 3; i++) WearPet(chara, pets[i]);
            for (int i = 0; i < 3; i++) WearGear(first, chara, i, gears[i]);
        }
        var loaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(chara))!;
        using var game = Game(loaded);
        TestGame.Call(game, "SyncPetBuild"); // the first sync of the session
        var sent = BuildSent(game);
        var panel = Snapshot(game);
        Assert.AreEqual((8.0 * 3 + 30, 8.0 * 3 + 30), PetRecords(panel));
        Assert.AreEqual((Build)TestGame.Call(game, "CurrentBuild")!, sent, "the Build carries the pets' numbers");
        Assert.AreEqual(DamageChain.TotalAttack(panel, magic: true), sent.WeaponAtk);

        var bare = NewChara();
        using var other = Game(bare);
        TestGame.Call(other, "PushBuild");
        Assert.IsTrue(sent.WeaponAtk > BuildSent(other).WeaponAtk, "more than the same character without pets");
    }

    // The real exported item data (the set ids come from the WZ): three different pets of one set give the 36 total, one gives 8 and two give 18.
    [TestMethod]
    public void ThreeRealPetsOfOneSet_GiveEightEighteenAndThirtySixInThePanel()
    {
        var chara = NewChara();
        using var game = Game(chara);
        Assert.AreEqual((0.0, 0.0), PetRecords(Snapshot(game)));
        double[] totals = [8, 18, 36];
        int[] pets = [5002197, 5002198, 5002199];
        for (int i = 0; i < pets.Length; i++)
        {
            WearPet(chara, pets[i]);
            Assert.AreEqual((totals[i], totals[i]), PetRecords(Snapshot(game)), $"{i + 1} pet(s) of the set");
        }
    }

    [TestMethod]
    public void ThePanelAndTheBuild_CarryTheEquipmentAndTheSetOnce()
    {
        var chara = NewChara();
        using var game = Game(chara);
        var none = Snapshot(game);
        Assert.AreEqual((0.0, 0.0), PetRecords(none));
        TestGame.Call(game, "PushBuild"); // the Build of the session start
        var buildNone = BuildSent(game);
        TestGame.Call(game, "SyncPetBuild");
        Assert.AreEqual(buildNone, BuildSent(game));

        WearPet(chara, 5002197);
        WearPet(chara, 5002198); // the same set: 18
        WearPet(chara, 5002561); // another set: 8
        WearGear(game, chara, 0, 1802771); // +10
        WearGear(game, chara, 2, Key); // +10
        Sync(game);
        for (int round = 0; round < 3; round++) // the panel asks every frame: the same numbers, never a running sum
            Assert.AreEqual((18.0 + 8 + 20, 18.0 + 8 + 20), PetRecords(Snapshot(game)));
        var panel = Snapshot(game);
        Assert.IsTrue(DamageChain.TotalAttack(none, magic: true) < DamageChain.TotalAttack(panel, magic: true));
        Assert.AreEqual(StatDisplay.Number(panel, 14), DamageChain.TotalAttack(panel, magic: true), "the panel's Magic ATT row");
        Assert.IsTrue(StatDisplay.Number(panel, 12) > StatDisplay.Number(none, 12), "the panel's ATT row");

        // The Build is sent when the pets' numbers change, and only then.
        TestGame.Call(game, "SyncPetBuild");
        var sent = BuildSent(game);
        Assert.AreEqual(DamageChain.TotalAttack(panel, magic: true), sent.WeaponAtk, "the judge's Build");
        Assert.IsTrue(sent.WeaponAtk > buildNone.WeaponAtk);
        TestGame.Get<MapSession>(game, "_mapSession").Local!.Players.SetBuild(0, buildNone); // a marker: a second sync must not send again
        TestGame.Call(game, "SyncPetBuild");
        Assert.AreEqual(buildNone, BuildSent(game), "nothing changed: nothing is sent");

        // The pieces come off and the pets go back: the numbers go back to nothing, and so does the Build.
        Assert.IsTrue(PetEquipment.TakeOffGear(chara, 0));
        Assert.IsTrue(PetEquipment.TakeOffGear(chara, 2));
        Sync(game);
        Assert.AreEqual((18.0 + 8, 18.0 + 8), PetRecords(Snapshot(game)));
        TestGame.Call(game, "SyncPetBuild");
        Assert.IsTrue(BuildSent(game).WeaponAtk < sent.WeaponAtk);
        for (int slot = 0; slot < 3; slot++) Assert.IsTrue(PetEquipment.TakeOff(chara, slot));
        Sync(game);
        Assert.AreEqual((0.0, 0.0), PetRecords(Snapshot(game)));
        TestGame.Call(game, "SyncPetBuild");
        Assert.AreEqual(buildNone, BuildSent(game));
    }
}
