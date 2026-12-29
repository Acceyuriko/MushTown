using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class SceneMathTests
{
    private const int ViewW = 1366;
    private const int ViewH = 768;

    [TestMethod]
    public void BackTileMode_MapsAllTypes()
    {
        (bool h, bool v, bool sh, bool sv)[] expected =
        [
            (false, false, false, false), // 0
            (true, false, false, false),  // 1
            (false, true, false, false),  // 2
            (true, true, false, false),   // 3
            (true, false, true, false),   // 4
            (false, true, false, true),   // 5
            (true, true, true, false),    // 6
            (true, true, false, true),    // 7
        ];
        for (int type = 0; type < 8; type++)
            Assert.AreEqual(expected[type], SceneMath.BackTileMode(type), $"type {type}");
        Assert.AreEqual((false, false, false, false), SceneMath.BackTileMode(99));
    }

    [TestMethod]
    public void BackLayout_RxMinus100_PinnedToMap()
    {
        var b = new BackItem { X = 50, Y = 60, Rx = -100, Ry = -100 };
        var a = SceneMath.BackLayout(b, 100, 100, 370, -203, ViewW, ViewH, 0);
        var c = SceneMath.BackLayout(b, 100, 100, 0, 0, ViewW, ViewH, 0);
        Assert.AreEqual(50, a.X);
        Assert.AreEqual(60, a.Y);
        Assert.AreEqual(a.X, c.X);
        Assert.AreEqual(a.Y, c.Y);
    }

    [TestMethod]
    public void BackLayout_RxZero_PinnedToScreen()
    {
        var b = new BackItem { X = 10, Y = 20, Rx = 0, Ry = 0 };
        var a = SceneMath.BackLayout(b, 100, 100, 370, -203, ViewW, ViewH, 0);
        var c = SceneMath.BackLayout(b, 100, 100, 0, 0, ViewW, ViewH, 0);
        // screen pos must not move when the camera moves
        Assert.AreEqual(a.X - 370, c.X - 0);
        Assert.AreEqual(a.Y - -203, c.Y - 0);
        Assert.AreEqual(10 + ViewW / 2, a.X - 370);
        Assert.AreEqual(20 + ViewH / 2, a.Y + 203);
    }

    [TestMethod]
    public void BackLayout_TilingCoversCameraRect()
    {
        var b = new BackItem { X = 0, Y = 0, Type = 3, Rx = -100, Ry = -100 };
        int imgW = 100, imgH = 50, camX = 370, camY = -203;
        var l = SceneMath.BackLayout(b, imgW, imgH, camX, camY, ViewW, ViewH, 0);
        Assert.IsTrue(l.X + l.Left * l.Cx <= camX);
        Assert.IsTrue(l.X + (l.Right - 1) * l.Cx + imgW >= camX + ViewW);
        Assert.IsTrue(l.Y + l.Top * l.Cy <= camY);
        Assert.IsTrue(l.Y + (l.Bottom - 1) * l.Cy + imgH >= camY + ViewH);
        Assert.AreEqual(1, l.Left);
        Assert.AreEqual(20, l.Right);
        Assert.AreEqual(-7, l.Top);
        Assert.AreEqual(14, l.Bottom);
    }

    [TestMethod]
    public void BackLayout_TilingWithZeroStep_FallsBackToImageSize()
    {
        var b = new BackItem { Type = 3 };
        var l = SceneMath.BackLayout(b, 100, 50, 0, 0, ViewW, ViewH, 0);
        Assert.AreEqual(100, l.Cx);
        Assert.AreEqual(50, l.Cy);
    }

    // A Spine rig's X/Y is its origin, so tiling reads the rig's own bounds
    // and not an image rectangle starting at X/Y.
    [TestMethod]
    public void BackLayout_SpineBoundsDriveTiling()
    {
        var b = new BackItem { Type = 1, Cx = 20, Rx = -100, Ry = -100 };
        var l = SceneMath.BackLayout(b, -50, -10, 100, 20, 370, -203, ViewW, ViewH, 0);
        Assert.AreEqual(0, l.X);
        Assert.AreEqual(0, l.Y);
        Assert.AreEqual(20, l.Cx);
        Assert.AreEqual(20, l.Cy); // the bounds height fills the unset vertical step
        Assert.AreEqual(15, l.Left);
        Assert.AreEqual(92, l.Right);
        Assert.AreEqual(0, l.Top);
        Assert.AreEqual(1, l.Bottom);
    }

    [TestMethod]
    public void BackLayout_NoTiling_DrawsOnce()
    {
        var b = new BackItem { Type = 0 };
        var l = SceneMath.BackLayout(b, 100, 50, 370, -203, ViewW, ViewH, 0);
        Assert.AreEqual(0, l.Left);
        Assert.AreEqual(1, l.Right);
        Assert.AreEqual(0, l.Top);
        Assert.AreEqual(1, l.Bottom);
        Assert.AreEqual(0, l.Cx);
        Assert.AreEqual(0, l.Cy);
    }

    [TestMethod]
    public void BackLayout_ScrollAxis_HasNoParallax()
    {
        var h = new BackItem { X = 30, Type = 4, Rx = 0 };
        var v = new BackItem { Y = 40, Type = 5, Ry = 0 };
        var hl = SceneMath.BackLayout(h, 100, 50, 370, -203, ViewW, ViewH, 0);
        var vl = SceneMath.BackLayout(v, 100, 50, 370, -203, ViewW, ViewH, 0);
        Assert.AreEqual(30, hl.X);
        Assert.AreEqual(40, vl.Y);
        // the other axis still has parallax: screen pos = own offset + half view
        Assert.AreEqual(0 + ViewH / 2, hl.Y + 203);
        Assert.AreEqual(0 + ViewW / 2, vl.X - 370);
    }

    [TestMethod]
    public void ScrollOffset_MovesWithTimeAndWrapsByTile()
    {
        Assert.AreEqual(0f, SceneMath.ScrollOffset(-2, 100, 0));
        Assert.AreEqual(-10f, SceneMath.ScrollOffset(-2, 100, 1000)); // -2*100*1000/20000
        Assert.AreEqual(-10f, SceneMath.ScrollOffset(-2, 100, 11000)); // wraps by 100
        Assert.AreEqual(0f, SceneMath.ScrollOffset(-2, 0, 1000)); // no tile, no drift
    }

    [TestMethod]
    public void BackLayout_ScrollAxis_DriftsWithTime()
    {
        var b = new BackItem { X = 0, Type = 4, Rx = -2, Cx = 100 };
        var a = SceneMath.BackLayout(b, 100, 50, 370, -203, ViewW, ViewH, 0);
        var c = SceneMath.BackLayout(b, 100, 50, 370, -203, ViewW, ViewH, 1000);
        Assert.AreEqual(0, a.X);
        Assert.AreEqual(-10, c.X);
    }

    [TestMethod]
    public void FindPortal_SkipsDeadPortals_PicksNearestInRange()
    {
        var portals = new List<PortalItem>
        {
            new() { Pn = "dead", X = 100, Y = 200, Tm = PortalRules.NoTarget, Tn = "" },
            new() { Pn = "far", X = 200, Y = 200, Tm = 1, Tn = "x" },
            new() { Pn = "near", X = 110, Y = 205, Tm = 1, Tn = "y" },
        };
        Assert.AreEqual("near", SceneMath.FindPortal(portals, 100, 200)?.Pn);
        Assert.IsNull(SceneMath.FindPortal(portals, 1000, 2000));
        Assert.IsNotNull(SceneMath.FindPortal(portals, 135, 205)); // dx 25, edge in
        Assert.IsNull(SceneMath.FindPortal(portals, 136, 205)); // dx 26, out
        Assert.IsNotNull(SceneMath.FindPortal(portals, 110, 235)); // dy 30, edge in
        Assert.IsNull(SceneMath.FindPortal(portals, 110, 236)); // dy 31, out
    }

    // A boss return door has no tm either, but its Return flag lets Up find it; other NoTarget doors stay dead.
    [TestMethod]
    public void FindPortal_ReturnDoor_IsUsable_OtherNoTargetStaysDead()
    {
        var portals = new List<PortalItem>
        {
            new() { Pn = "enter", X = 100, Y = 200, Tm = PortalRules.NoTarget, Tn = "" },
            new() { Pn = "return", X = 100, Y = 200, Tm = PortalRules.NoTarget, Tn = "", Return = true },
        };
        Assert.AreEqual("return", SceneMath.FindPortal(portals, 100, 200)?.Pn);
        Assert.AreEqual("return", SceneMath.FindPortal(new List<PortalItem> { portals[1] }, 100, 200)?.Pn);
        Assert.IsNull(SceneMath.FindPortal(new List<PortalItem> { portals[0] }, 100, 200));
    }

    // A pt=3 contact portal is never an Up portal: the same point finds it on
    // entering the rectangle only, not with the Up selector.
    [TestMethod]
    public void FindPortal_SkipsContactPortals()
    {
        var contact = new PortalItem
        {
            Pn = "base",
            Pt = PortalRules.Contact,
            X = 100,
            Y = 200,
            Tm = 1,
            Tn = "x",
            HRange = 200,
            VRange = 100
        };
        Assert.IsNull(SceneMath.FindPortal(new List<PortalItem> { contact }, 100, 200));
        Assert.AreSame(contact, SceneMath.FindContactPortal(new List<PortalItem> { contact }, 100, 200));
    }

    // Contact rectangle = half of hRange/vRange (integer division) around the portal,
    // upper edges open; a dead contact door is skipped and the reverse order lets the
    // later portal win an overlap.
    [TestMethod]
    public void FindContactPortal_HalfRanges_ReverseOrder_DeadSkipped()
    {
        var dead = new PortalItem { Pn = "dead", Pt = PortalRules.Contact, X = 500, Y = 300, Tm = PortalRules.NoTarget, HRange = 100, VRange = 100 };
        var first = new PortalItem { Pn = "first", Pt = PortalRules.Contact, X = 500, Y = 300, Tm = 1, Tn = "a", HRange = 200, VRange = 100 };
        var last = new PortalItem { Pn = "last", Pt = PortalRules.Contact, X = 500, Y = 300, Tm = 2, Tn = "b", HRange = 400, VRange = 200 };
        var all = new List<PortalItem> { first, last, dead };
        Assert.AreSame(last, SceneMath.FindContactPortal(all, 500, 300));
        Assert.AreSame(last, SceneMath.FindContactPortal(all, 300, 200));
        Assert.AreSame(last, SceneMath.FindContactPortal(all, 699, 399));
        Assert.IsNull(SceneMath.FindContactPortal(all, 700, 300)); // right edge open
        Assert.IsNull(SceneMath.FindContactPortal(all, 500, 400)); // bottom edge open
        Assert.AreSame(first, SceneMath.FindContactPortal(new List<PortalItem> { first }, 400, 250));
        Assert.IsNull(SceneMath.FindContactPortal(new List<PortalItem> { first }, 600, 300));
        Assert.IsNull(SceneMath.FindContactPortal(new List<PortalItem> { first }, 500, 350));
        Assert.IsNull(SceneMath.FindContactPortal(new List<PortalItem> { dead }, 500, 300));
    }

    [TestMethod]
    public void FindLadder_CoversFootTopAndAir_PicksNearest()
    {
        var ladders = new List<LadderItem>
        {
            new() { X = 100, Y1 = 0, Y2 = 100, Ladder = true },
            new() { X = 500, Y1 = 0, Y2 = 100, Ladder = false },
        };
        var l = ladders[0];
        Assert.AreSame(l, SceneMath.FindLadder(ladders, 100, 102)); // at the foot
        Assert.AreSame(l, SceneMath.FindLadder(ladders, 100, -2)); // at the top
        Assert.AreSame(l, SceneMath.FindLadder(ladders, 105, 50)); // mid-air grab
        Assert.AreSame(l, SceneMath.FindLadder(ladders, 100, -10)); // 10 above top, edge in
        Assert.IsNull(SceneMath.FindLadder(ladders, 100, -11)); // 11 above top, out
        Assert.IsNull(SceneMath.FindLadder(ladders, 111, 50)); // dx 11, out
        Assert.IsNull(SceneMath.FindLadder(ladders, 100, 111)); // 11 below foot, out
    }

    [TestMethod]
    public void MountTop_MountsNearPlatform_IgnoresFarOrNone()
    {
        var near = new List<FootholdItem> { new() { X1 = 0, Y1 = 98, X2 = 200, Y2 = 98 } };
        Assert.IsNotNull(SceneMath.MountTop(near, 100, 100)); // platform at Y1-2
        var far = new List<FootholdItem> { new() { X1 = 0, Y1 = 150, X2 = 200, Y2 = 150 } };
        Assert.IsNull(SceneMath.MountTop(far, 100, 100)); // 50 below: no mount
        var above = new List<FootholdItem> { new() { X1 = 0, Y1 = 50, X2 = 200, Y2 = 50 } };
        Assert.IsNull(SceneMath.MountTop(above, 100, 100)); // 50 above: not below, no mount
        Assert.IsNull(SceneMath.MountTop(new List<FootholdItem>(), 100, 100)); // air: no mount
    }

    [TestMethod]
    public void StepTo_SlopeChain_PixelWalkNeverDetaches()
    {
        // chain-A shape (map 10000): 90px runs at 0.67, exact joints
        var fhs = new List<FootholdItem>
        {
            new() { X1 = 45, Y1 = 245, X2 = 135, Y2 = 305 },
            new() { X1 = 225, Y1 = 365, X2 = 135, Y2 = 305 }, // same line, reversed
            new() { X1 = 225, Y1 = 365, X2 = 315, Y2 = 425 },
        };
        var g = fhs[0];
        int py = 245;
        for (int x = 45; x <= 315; x++) // downhill, pixel by pixel like the client
        {
            if (x < Math.Min(g.X1, g.X2) || x > Math.Max(g.X1, g.X2))
            {
                var step = SceneMath.StepTo(fhs, x, py);
                Assert.IsNotNull(step, $"detach downhill at x={x}");
                g = step!;
            }
            py = SceneMath.FootholdY(g, x);
        }
        Assert.AreEqual(425, py);
        g = fhs[2];
        py = 425;
        for (int x = 315; x >= 45; x--) // back uphill
        {
            if (x < Math.Min(g.X1, g.X2) || x > Math.Max(g.X1, g.X2))
            {
                var step = SceneMath.StepTo(fhs, x, py);
                Assert.IsNotNull(step, $"detach uphill at x={x}");
                g = step!;
            }
            py = SceneMath.FootholdY(g, x);
        }
        Assert.AreEqual(245, py);
    }

    [TestMethod]
    public void ClampCamera_ClampsToMapBounds()
    {
        Assert.AreEqual(500, SceneMath.ClampCamera(500, 0, 2000, ViewW));
        Assert.AreEqual(0, SceneMath.ClampCamera(-50, 0, 2000, ViewW));
        Assert.AreEqual(2000 - ViewW, SceneMath.ClampCamera(9999, 0, 2000, ViewW));
    }

    [TestMethod]
    public void ClampCamera_MapSmallerThanView_PinsToMin()
    {
        Assert.AreEqual(100, SceneMath.ClampCamera(0, 100, 500, ViewW));
        Assert.AreEqual(100, SceneMath.ClampCamera(9999, 100, 500, ViewW));
    }

    [DataTestMethod]
    [DataRow(ViewW, ViewH, 0, 0, ViewW, ViewH, "same size fills the screen")]
    [DataRow(1920, 1080, 0, 0, 1920, 1079, "full hd leaves one pixel bottom bar")]
    [DataRow(3840, 2160, 0, 1, 3840, 2158, "4k centers the image")]
    [DataRow(2560, 1080, 320, 0, 1920, 1080, "ultrawide leaves side bars")]
    public void BlitRect_ScalesAndCenters(int screenW, int screenH, int x, int y, int w, int h, string label)
    {
        Assert.AreEqual((x, y, w, h), SceneMath.BlitRect(screenW, screenH, ViewW, ViewH), label);
    }

    [DataTestMethod]
    [DataRow(new[] { 0, -146, 1400, -146, 600, 334, 800, 334, 0, 500, 1400, 500 }, 698, 297, 334, "picks the covering foothold below the portal")]
    [DataRow(new[] { 0, 500, 100, 500 }, 698, 297, null, "no covering foothold returns null")]
    [DataRow(new[] { 0, 0, 100, 100 }, 25, -10, 25, "sloped foothold interpolates y")]
    [DataRow(new[] { 698, 0, 698, 500 }, 698, 297, null, "vertical foothold is ignored")]
    [DataRow(new[] { 600, 300, 698, 300 }, 698, 297, 300, "edge x counts as covering")]
    [DataRow(new[] { 600, 297, 800, 297 }, 698, 297, 297, "ground at the portal y counts as ground")]
    public void SpawnGroundY_PicksCoveringFoothold(int[] footholds, int x, int portalY, int? expected, string label)
    {
        List<FootholdItem> fs = Enumerable.Range(0, footholds.Length / 4)
            .Select(i => new FootholdItem
            {
                X1 = footholds[i * 4],
                Y1 = footholds[i * 4 + 1],
                X2 = footholds[i * 4 + 2],
                Y2 = footholds[i * 4 + 3],
            })
            .ToList();
        Assert.AreEqual(expected, SceneMath.SpawnGroundY(fs, x, portalY), label);
    }

    [TestMethod]
    public void PartVisible_EarRules()
    {
        // humanEar always draws; the other three follow EarType
        Assert.IsTrue(SceneMath.PartVisible("humanEar", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("humanEar", true, 2, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("ear", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("ear", true, 1, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("lefEar", true, 1, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("lefEar", true, 2, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("highlefEar", true, 3, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("highlefEar", true, 0, false, false, 0, false));
    }

    [TestMethod]
    public void PartVisible_HairRules()
    {
        // hair out: over-head layers draw, under-cap layers hide
        Assert.IsTrue(SceneMath.PartVisible("hairOverHead", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("backHair", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("backHairOverCape", true, 0, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("hair", true, 0, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("backHairBelowCap", true, 0, false, false, 0, false));
        // hair covered (hat): flipped
        Assert.IsFalse(SceneMath.PartVisible("hairOverHead", true, 0, true, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("backHairOverCape", true, 0, true, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("backHair", true, 0, true, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("backHairBelowCap", true, 0, true, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("hair", true, 0, true, false, 0, false));
        // shade follows its own flag
        Assert.IsFalse(SceneMath.PartVisible("hairShade", true, 0, false, false, 0, false));
        // true needs the hairShade/child-0 lookup before any caller may pass it
        Assert.IsTrue(SceneMath.PartVisible("hairShade", true, 0, false, true, 0, false));
    }

    [TestMethod]
    public void PartVisible_FaceWeaponAndPlainNames()
    {
        Assert.IsTrue(SceneMath.PartVisible("face", true, 0, false, false, 0, false));
        Assert.IsFalse(SceneMath.PartVisible("face", false, 0, false, false, 0, false));
        // single weapon: every weapon part draws
        Assert.IsTrue(SceneMath.PartVisible("weapon", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("weapon1", true, 0, false, false, 0, false));
        // multi weapon: only the picked index draws
        Assert.IsTrue(SceneMath.PartVisible("weapon", true, 0, false, false, 0, true));
        Assert.IsFalse(SceneMath.PartVisible("weapon1", true, 0, false, false, 0, true));
        Assert.IsFalse(SceneMath.PartVisible("weapon", true, 0, false, false, 1, true));
        Assert.IsTrue(SceneMath.PartVisible("weapon1", true, 0, false, false, 1, true));
        Assert.IsTrue(SceneMath.PartVisible("weapon2", true, 0, false, false, 2, true));
        Assert.IsFalse(SceneMath.PartVisible("weapon0", true, 0, false, false, 0, true));
        // anything else always draws
        Assert.IsTrue(SceneMath.PartVisible("body", true, 0, false, false, 0, false));
        Assert.IsTrue(SceneMath.PartVisible("mail", true, 0, false, false, 0, false));
    }

    [DataTestMethod]
    [DataRow(0, 100, 50, 100, 25, 100, "flat returns the line y")]
    [DataRow(0, 0, 10, 10, 3, 3, "slope interpolates at x 3")]
    [DataRow(0, 0, 10, 10, 5, 5, "slope interpolates at x 5")]
    [DataRow(0, 0, 4, 1, 2, 0, "half rounds to even, kept from the original")]
    public void FootholdY_LineAtX(int x1, int y1, int x2, int y2, int x, int expected, string label)
    {
        var f = new FootholdItem { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };
        Assert.AreEqual(expected, SceneMath.FootholdY(f, x), label);
    }

    [TestMethod]
    public void GroundBelow_PicksNearestBelow()
    {
        var low = new FootholdItem { X1 = 0, Y1 = 200, X2 = 100, Y2 = 200 };
        var high = new FootholdItem { X1 = 0, Y1 = 100, X2 = 100, Y2 = 100 };
        List<FootholdItem> fs = [low, high];
        Assert.AreSame(high, SceneMath.GroundBelow(fs, 50, 50));
    }

    [TestMethod]
    public void GroundBelow_SkipsAboveAndVertical()
    {
        List<FootholdItem> fs =
        [
            new() { X1 = 10, Y1 = 0, X2 = 10, Y2 = 100 }, // vertical: skip
            new() { X1 = 0, Y1 = 0, X2 = 100, Y2 = 0 },   // above: skip
        ];
        Assert.IsNull(SceneMath.GroundBelow(fs, 10, 50));
    }

    [TestMethod]
    public void GroundBelow_Tie_KeepsFirst()
    {
        var a = new FootholdItem { X1 = 0, Y1 = 60, X2 = 100, Y2 = 60 };
        var b = new FootholdItem { X1 = 0, Y1 = 60, X2 = 100, Y2 = 60 };
        List<FootholdItem> fs = [a, b];
        Assert.AreSame(a, SceneMath.GroundBelow(fs, 50, 50));
    }

    [DataTestMethod]
    [DataRow(0, 0, 100, new[] { 180, 180 }, 0, 100, "timer below the delay stays")]
    [DataRow(1, 170, 20, new[] { 180, 180 }, 0, 10, "timer past the delay advances and loops")]
    [DataRow(0, 0, 500, new[] { 180, 180, 180, 180 }, 2, 140, "big dt advances many frames")]
    public void AdvanceFrame_AddsTimeAndLoops(int frame, int timer, int dt, int[] delays, int expectedFrame, int expectedTimer, string label)
    {
        Assert.AreEqual((expectedFrame, (float)expectedTimer), SceneMath.AdvanceFrame(frame, timer, dt, delays.ToList()), label);
    }

    [TestMethod]
    public void FlipDrawX_MirrorsRectAroundFeet()
    {
        Assert.AreEqual(80, SceneMath.FlipDrawX(100, -10, 30)); // [90,120] -> [80,110]
        Assert.AreEqual(80, SceneMath.FlipDrawX(100, 0, 20));   // [100,120] -> [80,100]
    }

    [TestMethod]
    public void NpcAnchor_ReadsOnlyTheFirstFrame()
    {
        // Two stands share frame 0; the later frames differ in origin and size (the Legato case).
        Origin[] plain = [new(30, 80), new(30, 80)];
        Origin[] shaky = [new(30, 80), new(26, 83)];
        int[] plainW = [60, 60], shakyW = [60, 50];
        foreach (bool right in new[] { false, true })
        {
            var a = SceneMath.NpcAnchor(500, 300, right, plain, i => plainW[i]);
            var b = SceneMath.NpcAnchor(500, 300, right, shaky, i => shakyW[i]);
            Assert.AreEqual(a, b);
        }
        Assert.AreEqual((500, 220), SceneMath.NpcAnchor(500, 300, false, plain, i => plainW[i])); // 500-30+30
        Assert.AreEqual((500, 220), SceneMath.NpcAnchor(500, 300, true, plain, i => plainW[i])); // mirrored: 500-(-30)-60+30
    }

    [DataTestMethod]
    [DataRow(new[] { 100 }, 0, "same level picks it")]
    [DataRow(new[] { 99 }, 0, "one pixel rise picks it")]
    [DataRow(new[] { 98, 110 }, -1, "two pixel rise returns null")]
    [DataRow(new[] { 101 }, 0, "one pixel drop picks it")]
    [DataRow(new[] { 101, 100 }, 1, "same beats drop")]
    [DataRow(new[] { 101, 99 }, 1, "rise beats drop")]
    [DataRow(new[] { 99, 100 }, 1, "same beats rise")]
    [DataRow(new[] { 100, 100 }, 0, "tie keeps the first")]
    public void StepTo_NearbyRanks(int[] ys, int expected, string label)
    {
        List<FootholdItem> fs = ys.Select(y => new FootholdItem { X1 = 90, Y1 = y, X2 = 200, Y2 = y }).ToList();
        var step = SceneMath.StepTo(fs, 95, 100);
        if (expected < 0) Assert.IsNull(step, label);
        else Assert.AreSame(fs[expected], step, label);
    }

    [DataTestMethod]
    [DataRow(0, 0, 100, true, "first step moves toward the target")]
    [DataRow(100, 0, 100, false, "holds still at the target")]
    public void SpringStep_FirstStepOrStill(float x, float v, float target, bool moves, string label)
    {
        var (nx, nv) = SceneMath.SpringStep(x, v, target, 1f / 60);
        if (moves)
        {
            Assert.IsTrue(nx > 0 && nx < 100, label);
            Assert.IsTrue(nv > 0, label);
        }
        else
        {
            Assert.AreEqual(100, nx, label);
            Assert.AreEqual(0, nv, label);
        }
    }

    [DataTestMethod]
    [DataRow(100, 0L, 55L, 0, "empty: no fill drawn")]
    [DataRow(100, 55L, 55L, 100, "full")]
    [DataRow(100, 1L, 4L, 25, "quarter")]
    [DataRow(10, 1L, 3L, 3, "integer cut, not float round")]
    [DataRow(100, 6_000_000_000L, 10_000_000_000L, 60, "values above int max")]
    [DataRow(100, 10_000_000_000L, 10_000_000_000L, 100, "values above int max full")]
    public void BarWidth_Exact(int fillW, long value, long max, int expected, string label)
    {
        Assert.AreEqual(expected, SceneMath.BarWidth(fillW, value, max), label);
    }

    [TestMethod]
    public void SpringStep_ManySteps_SettlesNearTarget()
    {
        float x = 0, v = 0, prev = 0;
        for (int i = 0; i < 60 * 10; i++)
        {
            (x, v) = SceneMath.SpringStep(x, v, 100, 1f / 60);
            Assert.IsTrue(x >= prev && x <= 100.01f, $"step {i}: x={x}"); // no backtrack, no overshoot
            prev = x;
        }
        Assert.IsTrue(Math.Abs(x - 100) < 1);
        Assert.IsTrue(Math.Abs(v) < 5);
    }
}
