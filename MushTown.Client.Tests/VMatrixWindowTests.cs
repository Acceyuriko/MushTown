using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class VMatrixWindowTests
{
    // The slots of the WZ (VMatrixUI.img/main/slotPos): job 4 and boost 6 in one row each, common 19 in rows of 6.
    private static IEnumerable<(NodeKind Kind, int Slot, Point Wz)> WzSlots()
    {
        for (int i = 0; i < 4; i++) yield return (NodeKind.Job, i, new Point(63 + 78 * i, 172));
        for (int i = 0; i < 6; i++) yield return (NodeKind.Boost, i, new Point(63 + 78 * i, 302));
        for (int i = 0; i < 19; i++) yield return (NodeKind.Common, i, new Point(63 + 78 * (i % 6), 432 + 75 * (i / 6)));
    }

    // The shipped layout file puts every cell on its WZ slot (the cell art starts at the slot minus its anchor 34,39), and the 29 cells
    // (58x68) sit inside the 506x719 window and do not touch each other. A checkout check: it looks for the repo above the test output.
    [TestMethod]
    public void TheShippedLayout_PutsTheCellsOnTheWzSlots()
    {
        string? file = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "layouts", "panel-vmatrix.json"))) { file = Path.Combine(d.FullName, "layouts", "panel-vmatrix.json"); break; }
        if (file == null) { Assert.Inconclusive("no layouts folder above the test output: this check needs the repo"); return; }
        var lay = PanelLayout.Load(file);

        var cells = new List<Rectangle>();
        foreach (var (kind, slot, wz) in WzSlots())
        {
            var at = VMatrixWindow.SlotPos(lay, kind, slot);
            Assert.AreEqual(wz, new Point(at.X + 34, at.Y + 39), $"{kind} {slot}");
            cells.Add(new Rectangle(at.X, at.Y, 58, 68));
        }
        Assert.AreEqual(29, cells.Count);
        var window = new Rectangle(0, 0, 506, 719);
        foreach (var cell in cells) Assert.IsTrue(window.Contains(cell), cell.ToString());
        for (int i = 0; i < cells.Count; i++)
            for (int j = i + 1; j < cells.Count; j++)
                Assert.IsFalse(cells[i].Intersects(cells[j]), $"{i} and {j} overlap");
    }

    // The Convert box's shipped layout (panel-vtransform.json): its box is the WZ art (372x445) and the quantity field and the Convert/Cancel buttons sit inside it.
    // A checkout check: it looks for the repo above the test output.
    [TestMethod]
    public void TheConvertLayout_KeepsTheFieldAndButtonsInsideTheArt()
    {
        string? file = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "layouts", "panel-vtransform.json"))) { file = Path.Combine(d.FullName, "layouts", "panel-vtransform.json"); break; }
        if (file == null) { Assert.Inconclusive("no layouts folder above the test output: this check needs the repo"); return; }
        var lay = PanelLayout.Load(file);
        var box = new Rectangle(0, 0, lay.Get("openW", 0), lay.Get("openH", 0));
        Assert.AreEqual(new Point(372, 445), box.Size);
        foreach (var at in new[]
        {
            new Rectangle(lay.Get("fieldX", 0), lay.Get("fieldY", 0), lay.Get("fieldW", 0), lay.Get("fieldH", 0)),
            new Rectangle(lay.Get("confirmX", 0), lay.Get("confirmY", 0), lay.Get("confirmW", 0), lay.Get("confirmH", 0)),
            new Rectangle(lay.Get("closeX", 0), lay.Get("closeY", 0), lay.Get("closeW", 0), lay.Get("closeH", 0)),
        })
            Assert.IsTrue(box.Contains(at), at.ToString());
    }

    // A session with no save (--host, --join) has no character: the window shows 0 V points and every node at level 0, and reads nothing from a character.
    [TestMethod]
    public void NoChara_ShowsZeroPointsAndLevelZero_ACharaShowsItsOwn()
    {
        var job = new VNode { Id = 1, Kind = NodeKind.Job, MaxLevel = 30 };
        var boost = new VNode { Id = 2, Kind = NodeKind.Boost, MaxLevel = 60 };
        Assert.AreEqual(0, VMatrixWindow.PointsOf(null));
        Assert.AreEqual(0, VMatrixWindow.LevelOf(null, job));

        var chara = new CharaSlot { VPoints = 78 };
        chara.NodeLevels[boost.Id] = 12;
        Assert.AreEqual(78, VMatrixWindow.PointsOf(chara));
        Assert.AreEqual(1, VMatrixWindow.LevelOf(chara, job)); // a job node has its first level for free
        Assert.AreEqual(12, VMatrixWindow.LevelOf(chara, boost));
    }
}
