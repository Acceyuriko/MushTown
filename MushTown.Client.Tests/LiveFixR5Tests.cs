using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class LiveFixR5Tests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string assets = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(assets) && File.Exists(Path.Combine(assets, "maps", "105200520.json")))
                return assets;
        }
        Assert.Inconclusive("exported assets not found");
        return "";
    }

    [TestMethod]
    public void CraPiecePopup_UsesDefaultTalkDlgFrame_AndAttachesItemTipOnlyToIcon()
    {
        _ = RepoAssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var chara = new CharaSlot { Name = "hero", Job = StatTables.FirePoisonMage, Level = 200 };
        Inventory.Ensure(chara);
        Inventory.Add(chara, "use", CraData.PieceDestruction, 15);
        var save = new SaveData();
        save.Slots[0] = chara;
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = save;
        session.Slot = 0;

        TestGame.Call(game, "OpenCraPiece", CraData.PieceDestruction);
        var root = (GameObject)TestGame.Call(game, "CraPiecePopup")!;
        var popup = root.Children.Last();

        // Must use default "talk_dlg" frame (left grey NPC column, right white pane), NOT reversed "talk_dlgi".
        var frame = popup.Get<TalkFrame>()!;
        var prefix = (string)typeof(TalkFrame).GetField("_prefix", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(frame)!;
        Assert.AreEqual("talk_dlg", prefix, "CraPiecePopup must use left-grey/right-white talk_dlg frame");

        // ItemTip must live ONLY on the icon child, NOT on the full reward row Button.
        var rows = popup.Children.Where(c => c.Get<Button>()?.LegacyId.StartsWith("crapiece_13", StringComparison.Ordinal) == true).ToList();
        Assert.AreEqual(2, rows.Count);
        foreach (var row in rows)
        {
            Assert.IsNull(row.Get<ItemTip>(), "reward row must not trigger ItemTip across the entire width");
            var iconWithTip = row.Children.Where(ch => ch.Get<ItemTip>() != null).ToList();
            Assert.AreEqual(1, iconWithTip.Count, "exactly one icon child must carry ItemTip");
            Assert.IsFalse(iconWithTip[0].NoHit, "icon child carrying ItemTip must be hittable");
        }
    }

    [TestMethod]
    public void ShouldDrawBlindness_TruthTable_IsDecViewKeptWhenDead_OrdinaryBlindCleared()
    {
        Assert.IsTrue(MushTownGame.ShouldDrawBlindness(isDecView: true, blinded: false, dead: false), "IsDecView alive keeps dark circle");
        Assert.IsTrue(MushTownGame.ShouldDrawBlindness(isDecView: true, blinded: false, dead: true), "IsDecView dead keeps dark circle");
        Assert.IsTrue(MushTownGame.ShouldDrawBlindness(isDecView: false, blinded: true, dead: false), "normal map blinded alive draws dark circle");
        Assert.IsFalse(MushTownGame.ShouldDrawBlindness(isDecView: false, blinded: true, dead: true), "normal map blinded dead clears dark circle");
        Assert.IsFalse(MushTownGame.ShouldDrawBlindness(isDecView: false, blinded: false, dead: false), "normal map unblinded draws no mask");
    }
}
