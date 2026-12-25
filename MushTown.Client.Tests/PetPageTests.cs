using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Pet page's 12 empty-slot labels (3 PET, 3 PET ACC, 6 PET SKILL) and the two PET SKILL cells' fixed icons.
[TestClass]
public class PetPageTests
{
    private const int PetX = 31, GearX = 77, PetY = 114, SkillY = 200, Pitch = 108, Size = 42;

    private sealed record Rig(MushTownGame Game, EquipWindow Equip, Scene Scene, CharaSlot Chara, Dictionary<int, ItemData> Items) : IDisposable
    {
        public void Dispose() => Game.Dispose();
    }
    private sealed record Paint(string Art, Rectangle Box, int X, int Y);

    private static Rig Setup()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        var game = TestGame.Loaded("pet-page-tests.png", chara);
        try
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last();
            var scene = TestGame.Get<Scene>(game, "_uiScene");
            equip.Scene = scene;
            equip.Pos = new Point(500, 162);
            equip.Show = true;
            equip.ShowPet();
            scene.Add(equip.Host);
            equip.Sync();
            scene.Layout();
            return new Rig(game, equip, scene, chara, TestGame.Get<Dictionary<int, ItemData>>(game, "_items"));
        }
        catch { game.Dispose(); throw; }
    }

    private static void Rebuild(Rig rig)
    {
        rig.Equip.Dirty = true;
        rig.Equip.Sync();
        rig.Scene.Layout();
    }

    private static IEnumerable<GameObject> Nodes(GameObject o)
    {
        yield return o;
        foreach (var child in o.Children)
            foreach (var node in Nodes(child))
                yield return node;
    }

    // Every Picture's art and fixed-offset fields; the fields are private, so reflection reads them.
    private static List<Paint> Paints(Rig rig)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var list = new List<Paint>();
        foreach (var node in Nodes(rig.Equip.Host))
            foreach (var p in node.Components.OfType<Picture>())
            {
                string? art = (string?)typeof(Picture).GetField("_key", flags)!.GetValue(p);
                if (art == null) continue;
                int x = (int)typeof(Picture).GetField("_dx", flags)!.GetValue(p)!;
                int y = (int)typeof(Picture).GetField("_dy", flags)!.GetValue(p)!;
                var r = node.Get<Rect>()!;
                list.Add(new Paint(art, new Rectangle(r.Offset.X, r.Offset.Y, r.Size.X, r.Size.Y), x, y));
            }
        return list;
    }

    private static void AssertLabels(Rig rig, int pet, int acc, int skill)
    {
        var labels = Paints(rig).Where(p => p.Art.StartsWith("ui/equip_petlabel_", StringComparison.Ordinal)).ToList();
        Assert.AreEqual(pet, labels.Count(p => p.Art == "ui/equip_petlabel_pet.png"), "PET labels");
        Assert.AreEqual(acc, labels.Count(p => p.Art == "ui/equip_petlabel_acc.png"), "PET ACC labels");
        Assert.AreEqual(skill, labels.Count(p => p.Art == "ui/equip_petlabel_skill.png"), "PET SKILL labels");
    }

    private static string BoxKey(Paint p) => $"{p.Box.X},{p.Box.Y},{p.Box.Width},{p.Box.Height}";

    private static void AddPet(Rig rig)
    {
        Assert.IsTrue(Inventory.Add(rig.Chara, "cash", 5002197, 1));
        Assert.IsTrue(PetEquipment.Wear(rig.Chara, rig.Chara.CashPieces!.Last().Uid));
    }

    private static void AddGear(Rig rig)
    {
        Assert.IsTrue(Inventory.Add(rig.Chara, "cash", 1802771, 1));
        Assert.IsTrue(PetEquipment.WearGear(rig.Chara, 0, rig.Chara.CashPieces!.Last().Uid, rig.Items));
    }

    private static void ClickSkill(Rig rig, bool autoHp)
    {
        int x = autoHp ? PetX : GearX;
        rig.Scene.Click(rig.Equip.Pos.X + x + Size / 2, rig.Equip.Pos.Y + SkillY + Size / 2);
        Rebuild(rig);
    }

    [TestMethod]
    public void EmptyPetPageShowsTwelveLabelsAndNoPotionLabels()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            AssertLabels(rig, 3, 3, 6);
            var labels = Paints(rig).Where(p => p.Art.StartsWith("ui/equip_petlabel_", StringComparison.Ordinal)).ToList();
            Assert.IsTrue(labels.All(p => p.X == 0 && p.Y == 0), "the label art uses its WZ origin with no extra offset");
            var pet = labels.Where(p => p.Art == "ui/equip_petlabel_pet.png").Select(BoxKey).ToList();
            var acc = labels.Where(p => p.Art == "ui/equip_petlabel_acc.png").Select(BoxKey).ToList();
            var skill = labels.Where(p => p.Art == "ui/equip_petlabel_skill.png").Select(BoxKey).ToList();
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 3).Select(i => $"{PetX + i * Pitch},{PetY},{Size},{Size}").ToList(), pet);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 3).Select(i => $"{GearX + i * Pitch},{PetY},{Size},{Size}").ToList(), acc);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 3).SelectMany(i => new[]
            {
                $"{PetX + i * Pitch},{SkillY},{Size},{Size}",
                $"{GearX + i * Pitch},{SkillY},{Size},{Size}",
            }).ToList(), skill);
        }
    }

    [TestMethod]
    public void OccupiedBoxesHideOnlyTheirOwnLabelAndClearingRestoresIt()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            AddPet(rig);
            Rebuild(rig);
            AssertLabels(rig, 2, 3, 4); // the pet's two PET SKILL boxes hold their default icons
            AddGear(rig);
            Rebuild(rig);
            AssertLabels(rig, 2, 2, 4);

            Assert.IsTrue(PetEquipment.TakeOff(rig.Chara, 0));
            Rebuild(rig);
            AssertLabels(rig, 3, 3, 6);
        }
    }

    [TestMethod]
    public void RegisteredPotionBoxShowsTheGrabHandAndAnEmptyBoxDoesNot()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            AddPet(rig);
            Rebuild(rig);
            int x = rig.Equip.Pos.X + 12 + 224 + 10;
            int y = rig.Equip.Pos.Y + 61 + 245 + 10;
            Assert.IsNull(rig.Scene.TopAt(x, y)?.Get<Grab>(), "an empty potion box has nothing to grab");
            Assert.IsTrue(Inventory.Add(rig.Chara, "use", ItemData.RedPotion, 1));
            Assert.IsTrue(PetPotion.Register(rig.Chara, true, rig.Items[ItemData.RedPotion]));
            Rebuild(rig);
            Assert.IsTrue(rig.Scene.TopAt(x, y)?.Get<Grab>()?.Can == true, "a registered potion shows the grab hand");
        }
    }

    [TestMethod]
    public void PetSkillIconsShowByDefault_AClickHidesOrShowsOneAgain_AndTheChoiceStaysInTheSave()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            AddPet(rig);
            Rebuild(rig);
            // Both icons are there the moment the pet is on the page: no click, and no PET SKILL label for the pet's own two boxes.
            AssertLabels(rig, 2, 3, 4);
            var pet = PetEquipment.At(rig.Chara, 0)!;
            var autoIcons = Paints(rig).Where(p => p.Art == "ui/equip_petskill_autohp.png").ToList();
            Assert.AreEqual(1, autoIcons.Count);
            Assert.AreEqual(new Rectangle(PetX, SkillY, Size, Size), autoIcons[0].Box);
            Assert.AreEqual(5, autoIcons[0].X, "the 32x32 icon draws at +5 in the box");
            Assert.AreEqual(5, autoIcons[0].Y);
            var longIcons = Paints(rig).Where(p => p.Art == "ui/equip_petskill_longrange.png").ToList();
            Assert.AreEqual(1, longIcons.Count);
            Assert.AreEqual(new Rectangle(GearX, SkillY, Size, Size), longIcons[0].Box);
            Assert.AreEqual(5, longIcons[0].X);
            Assert.AreEqual(5, longIcons[0].Y);

            // A click hides one icon and brings back only that cell's label.
            ClickSkill(rig, autoHp: true);
            Assert.IsTrue(pet.PetSkillAutoHpHidden);
            Assert.IsFalse(pet.PetSkillLongRangeHidden);
            AssertLabels(rig, 2, 3, 5);
            Assert.AreEqual(0, Paints(rig).Count(p => p.Art == "ui/equip_petskill_autohp.png"));
            Assert.AreEqual(1, Paints(rig).Count(p => p.Art == "ui/equip_petskill_longrange.png"));

            // The choice saves and loads with the pet's own CASH piece.
            string path = Path.Combine(Path.GetTempPath(), $"mushtown-pet-skill-{Guid.NewGuid():N}.json");
            try
            {
                var store = new SaveStore();
                store.Saves[0]!.Slots[0] = rig.Chara;
                store.Save(path);
                var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
                Assert.IsTrue(loaded.PetSlots![0]!.PetSkillAutoHpHidden);
                Assert.IsFalse(loaded.PetSlots[0]!.PetSkillLongRangeHidden);
            }
            finally { File.Delete(path); }

            // A second click shows it again.
            ClickSkill(rig, autoHp: true);
            Assert.IsFalse(pet.PetSkillAutoHpHidden);
            AssertLabels(rig, 2, 3, 4);
            Assert.AreEqual(1, Paints(rig).Count(p => p.Art == "ui/equip_petskill_autohp.png"));

            // The other cell hides and shows on its own.
            ClickSkill(rig, autoHp: false);
            Assert.IsTrue(pet.PetSkillLongRangeHidden);
            Assert.IsFalse(pet.PetSkillAutoHpHidden);
            AssertLabels(rig, 2, 3, 5);
            ClickSkill(rig, autoHp: false);
            AssertLabels(rig, 2, 3, 4);
        }
    }

    [TestMethod]
    public void AnOldSaveThatWroteTheOldSkillKeys_ShowsBothIcons()
    {
        // Before T-20261216115107 a pet saved PetSkillAutoHp / PetSkillLongRange (false = no icon). The keys are gone: a pet read from such a save shows both icons.
        var pet = System.Text.Json.JsonSerializer.Deserialize<CashPiece>(
            "{\"Uid\":1,\"ItemId\":5002197,\"Cell\":-1,\"Gear\":null,\"PetSkillAutoHp\":false,\"PetSkillLongRange\":false}")!;
        Assert.IsFalse(pet.PetSkillAutoHpHidden);
        Assert.IsFalse(pet.PetSkillLongRangeHidden);
    }
}
