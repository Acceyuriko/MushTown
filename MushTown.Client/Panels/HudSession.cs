using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// What the input step hands to the next steps of one frame.
internal struct FrameInput
{
    public KeyboardState Kb; // the keys the character may see: a typing mode or a modal has emptied it
    public MouseState Ms;
    public bool Click, Held;
    public int Mx, My; // the mouse in game pixels
    public bool Blocked; // a modal window or the death stops the keys and the swings
}

// The input of the HUD and the order of its layers: the key table, the edges of the mouse buttons and of Esc, and the raise row.
// The game calls it at the same points of the frame as before; the Esc layers, the typing modes, the panels and the black beat stay in the game.
internal sealed class HudSession : Component
{
    internal readonly InputController Input = new();

    // The edges the menu and the game frames share: the state of the last frame, so a held button is one click.
    internal bool MouseWasDown, RightWasDown, EscWasDown;

    // Every layer that can be raised (panels and windows), back to front. The row index is the whole Z of its band, so one list decides draw and hit.
    internal readonly List<GameObject> Row = new();

    internal bool ClickEdge(MouseState ms) => Edge(ms.LeftButton == ButtonState.Pressed, ref MouseWasDown);

    // The right click puts a held piece back.
    internal bool RightEdge(MouseState ms) => Edge(ms.RightButton == ButtonState.Pressed, ref RightWasDown);

    internal bool EscEdge(KeyboardState kb) => Edge(kb.IsKeyDown(Keys.Escape), ref EscWasDown);

    // One edge for a button or a key: the first frame it is down. The same rule serves the menu window's arrows.
    internal static bool Edge(bool down, ref bool was)
    {
        bool edge = down && !was;
        was = down;
        return edge;
    }

    // The enhancement show holds the frame: the physical edges are taken so a button held past the show is not a new click, and no key or click reaches the HUD or the world.
    internal FrameInput TakeLockedFrame(KeyboardState kb, MouseState ms)
    {
        EscEdge(kb);
        ClickEdge(ms);
        RightEdge(ms);
        Input.Capture = true;
        Input.Poll(kb, Input.Mouse, false, false, ms.ScrollWheelValue, discardWheel: true);
        return new FrameInput { Blocked = true };
    }

    // The top of the row that is on the screen, or null.
    internal GameObject? Front(Func<GameObject, bool> shown)
    {
        for (int i = Row.Count - 1; i >= 0; i--)
            if (shown(Row[i])) return Row[i];
        return null;
    }

    // Put a layer on top of the row (a click, a hotkey or a window opening).
    internal void Raise(GameObject host, int baseZ, Action<GameObject, int> setZ)
    {
        Row.Remove(host);
        Row.Add(host);
        Renumber(baseZ, setZ);
    }

    internal void Renumber(int baseZ, Action<GameObject, int> setZ)
    {
        for (int i = 0; i < Row.Count; i++) setZ(Row[i], baseZ + i);
    }
}
