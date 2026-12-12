using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Tests;

[TestClass]
public class PetArtExportTests
{
    [TestMethod]
    public void EveryPetAndEquipmentFrameMatchesWzAtTheSameAnchor()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) Assert.Inconclusive("needs the WZ data");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var character = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        (int Pet, int Equip)[] pairs =
        [
            (5002197, 1802771), (5002198, 1802771), (5002199, 1802772),
            (5002561, 1802969), (5002562, 1802970), (5002563, 1802971),
            (5002665, 1803035), (5002666, 1803035), (5002667, 1803035),
        ];
        string[] actions = ["stand0", "stand1", "move", "jump", "hang"];
        var output = Directory.CreateTempSubdirectory("mushtown-pet-art-");
        try
        {
            Assert.IsTrue(Export.ExportPetArt(item, character, output.FullName));
            foreach (var (petId, equipId) in pairs)
            {
                var pet = Check(item, "Item", $"Pet/{petId}.img", $"pet/{petId}", petId, 0);
                foreach (int id in new[] { equipId, 1802653 })
                {
                    var equip = Check(character, "Character", $"PetEquip/{id:D8}.img/{petId}", $"pet/equip/{id}/{petId}", petId, id);
                    foreach (string action in actions)
                    {
                        Assert.AreEqual(pet.Actions[action].Count, equip.Actions[action].Count, $"{petId}/{id}/{action}");
                        for (int i = 0; i < pet.Actions[action].Count; i++)
                        {
                            var p = pet.Actions[action][i];
                            var e = equip.Actions[action][i];
                            var petAction = WzNodeUtil.ResolveUol(item.Find($"Pet/{petId}.img/{action}"))!;
                            var equipAction = WzNodeUtil.ResolveUol(character.Find($"PetEquip/{id:D8}.img/{petId}/{action}"))!;
                            var petOrigin = (Wz_Vector)WzNodeUtil.ResolveUol(petAction.Nodes[i.ToString()])!.Nodes["origin"]!.Value!;
                            var equipOrigin = (Wz_Vector)WzNodeUtil.ResolveUol(equipAction.Nodes[i.ToString()])!.Nodes["origin"]!.Value!;
                            Assert.AreEqual(petOrigin.X - equipOrigin.X, p.OriginX - e.OriginX);
                            Assert.AreEqual(petOrigin.Y - equipOrigin.Y, p.OriginY - e.OriginY);
                        }
                    }
                }
            }
        }
        finally { output.Delete(recursive: true); }

        PetArt Check(WzRoot root, string category, string sourcePath, string targetPath, int pet, int equip)
        {
            var data = JsonSerializer.Deserialize<PetArt>(File.ReadAllText(Path.Combine(output.FullName, targetPath, "art.json")))!;
            Assert.AreEqual(pet, data.PetId);
            Assert.AreEqual(equip, data.EquipId);
            CollectionAssert.AreEquivalent(actions, data.Actions.Keys.ToArray());
            foreach (string action in actions)
            {
                var actionNode = WzNodeUtil.ResolveUol(root.Find($"{sourcePath}/{action}"))!;
                var sourceFrames = actionNode.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _))
                    .OrderBy(n => int.Parse(n.Text)).ToArray();
                var frames = data.Actions[action];
                Assert.AreEqual(sourceFrames.Length, frames.Count, $"{sourcePath}/{action}");
                for (int i = 0; i < sourceFrames.Length; i++)
                {
                    var source = WzNodeUtil.ResolveUol(sourceFrames[i])!;
                    Assert.IsTrue(UiPng.TryRead(root, category, source, out var png, out var origin));
                    Assert.IsNotNull(origin);
                    var frame = frames[i];
                    Assert.AreEqual(origin.X, frame.OriginX);
                    Assert.AreEqual(origin.Y, frame.OriginY);
                    Assert.AreEqual(source.Nodes["delay"]?.GetValueEx<int>(0), frame.Delay);
                    Assert.AreEqual($"{targetPath}/{action}/{sourceFrames[i].Text}.png", frame.Image);
                    string expected = Path.Combine(output.FullName, "expected.png");
                    WzNodeUtil.SavePng(png, expected);
                    CollectionAssert.AreEqual(File.ReadAllBytes(expected), File.ReadAllBytes(Path.Combine(output.FullName, frame.Image)), frame.Image);
                }
            }
            return data;
        }
    }
}
