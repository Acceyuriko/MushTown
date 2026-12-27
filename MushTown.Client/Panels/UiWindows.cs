using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The windows that use the UiWindow base class: the game opens them with
// a key, and their hosts ride the one UI scene. A click moves the window to
// the end of the raise row (the panels ride it too), so draw, hit and Esc
// all read that one order.
public partial class MushTownGame
{
    // The key window, whenever one is open.
    private KeyConfigWindow? KeyWindow => WindowFor(HotkeyAction.KeyConfig) as KeyConfigWindow;

    // The window a key opens, or null.
    // A loop, not LINQ: the strip asks for the key window up to twice per cell per frame.
    private UiWindow? WindowFor(HotkeyAction action)
    {
        foreach (var w in UiWindow.List)
            if (w.Action == action) return w;
        return null;
    }

    // A key or a menu icon opens a window, raises it when it is behind, closes it when it is in front.
    internal void ToggleWindow(HotkeyAction action)
    {
        var w = WindowFor(action);
        if (w == null) return;
        if (!w.Show) { ShowWindow(action); return; } // fresh content, on top of the ones already open
        if (FrontHost() == w.Host) { w.Hide(); return; }
        if (!Pinned(w)) Raise(w);
    }

    // Open a window (the options window opens the key settings). The content
    // is built by the next SyncWindows call, not here.
    internal void ShowWindow(HotkeyAction action)
    {
        // No cash shop on a boss battle map (user 2026-12-23): the shop takes the player off the map, and a room with nobody on it closes, fight and all.
        if (action == HotkeyAction.CashShop && IsBossBattleMap(_mapSession.Map.Info, _mapSession.Id)) return;
        var w = WindowFor(action);
        if (w == null) return;
        bool wasOpen = w.Show;
        w.Show = true;
        if (!wasOpen) w.OnShown(); // an open window keeps what the player typed
        w.Dirty = true; // the window opens with fresh content
        if (!Pinned(w)) Raise(w); // on top of the ones already open
    }

    // Move a window that its title is dragging. Saves once when released after moving.
    private void DragWindows(bool held, int gx, int gy)
    {
        foreach (var w in UiWindow.List)
        {
            if (!w.Show) { w.Drag = null; _dragStartWin.Remove(w); continue; }
            w.DragPart(held, gx, gy); // a part that drags on its own (the Hyper Stats popup)
            if (!w.Drag.HasValue) { _dragStartWin.Remove(w); continue; }
            if (!held)
            {
                bool hadStart = _dragStartWin.Remove(w, out var start);
                w.Drag = null;
                if (hadStart && w.Pos != start && IsDraggableWindow(w))
                    SavePanelPosition(w.Action.ToString(), w.Pos);
                continue;
            }
            if (!_dragStartWin.ContainsKey(w)) _dragStartWin[w] = w.Pos;
            // the box bottom, not the height: a window whose rect starts under its own top (the folded chat) stays on the screen
            w.Pos = w.ClampPos(new Point(gx - w.Drag.Value.X, gy - w.Drag.Value.Y));
        }
    }

    // Build the visible windows (the Z is the raise row's, see RenumberRow).
    private bool SyncWindows()
    {
        bool built = false;
        foreach (var w in UiWindow.List)
        {
            w.Host.Enabled = w.Show;
            if (w.Show) built |= w.Sync();
        }
        return built;
    }

    // A click brings the window to the front: the same row the panels ride.
    private void Raise(UiWindow w) => RaiseHost(w.Host);

    // The chat and the minimap are the HUD itself: they never come to the
    // front and Esc never closes them. The constructor puts them at the
    // bottom of the raise row, so every window and panel opens above them.
    private bool Pinned(UiWindow w) => w == _chatWindow || w.Action == HotkeyAction.Minimap;

    // The window a hit object belongs to, or null (a panel, the HUD). The hit
    // is usually a child: every window box has a click catcher, so the root is
    // what identifies the window.
    private UiWindow? WindowOf(GameObject? o)
    {
        var host = RootOf(o);
        return host == null ? null : UiWindow.List.FirstOrDefault(w => w.Host == host);
    }

    // Esc closes one layer: the top of the raise row, a panel or a window.
    // The official client closes the topmost thing, not everything.
    private bool EscCloseFront()
    {
        var host = FrontHost(); // the top of the screen, the same lookup the quick icons use
        if (host == null) return false;
        if (WindowOf(host) is UiWindow w)
        {
            if (Pinned(w)) return false; // only pinned windows are open: nothing to close
            w.Hide(); return true;
        }
        HidePanel(PanelOf(host));
        return true;
    }
}
