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
    public void CraPiecePopup_TwoStep_NoBlueSelection_CenteredBottomBar_IconOnlyTip_OkGrantsAndNoReturns()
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

        // List view: NO pre-selected blue Fill background; dynamic dot + icon-only ItemTip; END CHAT centered in blue bar.
        int h = popup.Get<Rect>()!.Offset.Y >= 0 ? popup.Get<Rect>()!.Size.Y : popup.Get<Rect>()!.Size.Y;
        var rows = popup.Children.Where(c => c.Get<Button>()?.LegacyId.StartsWith("crapiece_13", StringComparison.Ordinal) == true).ToList();
        Assert.AreEqual(2, rows.Count);
        foreach (var row in rows)
        {
            Assert.IsNull(row.Get<Fill>(), "list rows must have NO blue selection background");
            Assert.IsNull(row.Get<ItemTip>(), "reward row must not trigger ItemTip across the entire width");
            var iconWithTip = row.Children.Where(ch => ch.Get<ItemTip>() != null).ToList();
            Assert.AreEqual(1, iconWithTip.Count, "exactly one icon child must carry ItemTip");
            Assert.IsFalse(iconWithTip[0].NoHit, "icon child carrying ItemTip must be hittable");
        }
        var closeBtn = popup.Children.Single(c => c.Get<Button>()?.LegacyId == "crapiece_close");
        Assert.AreEqual(popup.Get<Rect>()!.Size.Y - 16 - 7, closeBtn.Get<Rect>()!.Offset.Y, "END CHAT must align to HudQuest blue bar Y");

        // Clicking a row switches to Confirm view (NO exchanges yet!).
        rows[0].Get<Button>()!.OnClick!();
        Assert.AreEqual(15, Inventory.Count(chara, "use", CraData.PieceDestruction), "clicking list row must open confirm view before spending pieces");
        var confirmRoot = (GameObject)TestGame.Call(game, "CraPiecePopup")!;
        var confirmPopup = confirmRoot.Children.Last();
        var yesBtn = confirmPopup.Children.Single(c => c.Get<Button>()?.LegacyId == "crapiece_yes");
        var noBtn = confirmPopup.Children.Single(c => c.Get<Button>()?.LegacyId == "crapiece_no");
        int expectedBarY = confirmPopup.Get<Rect>()!.Size.Y - 16 - 7;
        Assert.AreEqual(expectedBarY, yesBtn.Get<Rect>()!.Offset.Y, "YES button must align to HudQuest blue bar Y");
        Assert.AreEqual(57, yesBtn.Get<Rect>()!.Size.X, "YES button must use TalkBtnWidth(\"Yes\") = 57px");
        Assert.AreEqual(expectedBarY, noBtn.Get<Rect>()!.Offset.Y, "NO button must align to HudQuest blue bar Y");
        Assert.AreEqual(1, confirmPopup.Children.SelectMany(c => c.Children).Count(ch => ch.Get<ItemTip>() != null), "confirm view icon must carry ItemTip");

        // NO returns to list view without spending pieces.
        noBtn.Get<Button>()!.OnClick!();
        Assert.AreEqual(0, TestGame.Get<int>(game, "_craPiecePicked"), "NO on confirm view must return to list view");
        Assert.AreEqual(15, Inventory.Count(chara, "use", CraData.PieceDestruction));

        // Re-pick & click YES grants the equipment and consumes pieces.
        game.PickCraPiece(1372177);
        var confirmAgain = ((GameObject)TestGame.Call(game, "CraPiecePopup")!).Children.Last();
        confirmAgain.Children.Single(c => c.Get<Button>()?.LegacyId == "crapiece_yes").Get<Button>()!.OnClick!();
        Assert.AreEqual(0, Inventory.Count(chara, "use", CraData.PieceDestruction));
        Assert.IsTrue(chara.GearBag!.Any(p => p?.ItemId == 1372177), "YES on confirm view must grant the exchanged weapon");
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
