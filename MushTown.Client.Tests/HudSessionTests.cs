using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261212103423: the edges, the locked frame and the raise row of the HUD component, with no game.
[TestClass]
public class HudSessionTests
{
    private static MouseState Mouse(bool left, bool right = false) =>
        new(0, 0, 0, left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, right ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [TestMethod]
    public void Edges_ReportTheFirstFrameOfAPress_AndKeepTheStateBetweenFrames()
    {
        var hud = new HudSession();
        Assert.IsTrue(hud.ClickEdge(Mouse(true)));
        Assert.IsFalse(hud.ClickEdge(Mouse(true)), "a held button is one click");
        Assert.IsFalse(hud.ClickEdge(Mouse(false)));
        Assert.IsTrue(hud.ClickEdge(Mouse(true)));
        Assert.IsTrue(hud.RightEdge(Mouse(false, true)));
        Assert.IsFalse(hud.RightEdge(Mouse(false, true)));
        Assert.IsFalse(hud.ClickEdge(Mouse(false, true)), "the buttons keep their own state");

        hud.EscWasDown = true; // the menu sets it when the game hands the keys back: a held Esc is not a press
        Assert.IsFalse(hud.EscEdge(new KeyboardState(Keys.Escape)));
        Assert.IsFalse(hud.EscEdge(new KeyboardState()));
        Assert.IsTrue(hud.EscEdge(new KeyboardState(Keys.Escape)));
    }

    [TestMethod]
    public void TakeLockedFrame_TakesTheEdgesAndTheWheel_AndHandsOverNothing()
    {
        var hud = new HudSession();
        hud.Input.Install(new() { ["D1"] = "Item:2000000" });
        hud.Input.Poll(default, new Microsoft.Xna.Framework.Point(10, 20), false, false, 120);
        var ms = new MouseState(600, 500, 480, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Released);
        var frame = hud.TakeLockedFrame(new KeyboardState(Keys.Right, Keys.Escape, Keys.D1), ms);
        Assert.IsTrue(frame.Blocked);
        Assert.AreEqual(default, frame.Kb);
        Assert.IsTrue(hud.MouseWasDown && hud.RightWasDown && hud.EscWasDown, "a button held past the show is not a new click");
        Assert.IsTrue(hud.Input.Capture);
        Assert.IsFalse(hud.Input.Click);
        Assert.IsFalse(hud.Input.Actions.Single().Fire, "no bound key fires");
        Assert.AreEqual(120, hud.Input.Wheel, "the wheel of the show is thrown away");
        Assert.AreEqual(new Microsoft.Xna.Framework.Point(10, 20), hud.Input.Mouse);
    }

    [TestMethod]
    public void Raise_PutsTheLayerOnTop_AndNumbersTheRowFromTheBase()
    {
        var hud = new HudSession();
        GameObject a = new(), b = new(), c = new();
        hud.Row.AddRange(new[] { a, b, c });
        var zs = new Dictionary<GameObject, int>();
        hud.Renumber(200, (o, z) => zs[o] = z);
        Assert.AreEqual((200, 201, 202), (zs[a], zs[b], zs[c]));

        hud.Raise(a, 200, (o, z) => zs[o] = z);
        CollectionAssert.AreEqual(new[] { b, c, a }, hud.Row);
        Assert.AreEqual((200, 201, 202), (zs[b], zs[c], zs[a]));
        hud.Raise(a, 200, (o, z) => zs[o] = z);
        CollectionAssert.AreEqual(new[] { b, c, a }, hud.Row, "the front layer stays one entry");
    }

    [TestMethod]
    public void Front_IsTheLastLayerThatIsShown()
    {
        var hud = new HudSession();
        GameObject a = new(), b = new(), c = new();
        hud.Row.AddRange(new[] { a, b, c });
        Assert.AreSame(c, hud.Front(_ => true));
        Assert.AreSame(b, hud.Front(o => o != c));
        Assert.IsNull(hud.Front(_ => false));
    }
}
