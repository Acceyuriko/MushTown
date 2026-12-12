using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The owner's rect is the track's hit box. The knob stays inside it and shows the value.
// The object owns its own drag: pressed on the track, the knob follows the mouse
// until the button is let go. It reads the value every frame, so a move shows
// without a rebuild.
public sealed class Slider : Component, IDrawable
{
    public const int KnobW = 20; // room for the knob at each end of the track

    private readonly Func<int?> _volume; // the value, 0-100, or null before a read-only value arrives
    private readonly Action<int> _set;  // ask for a new value
    private readonly Action _released;  // the gesture changed the value: the game saves it once
    private readonly int _knobSize;
    private bool _dragging;
    private int? _startVolume; // the value when the drag started

    public Slider(Func<int?> volume, Action<int> set, Action released, int knobSize = KnobW)
    {
        _volume = volume;
        _set = set;
        _released = released;
        _knobSize = knobSize;
    }

    // How far the knob may move: the track minus the knob.
    private static int Travel(int trackW, int knobSize) => trackW - knobSize;

    // The knob's left edge for a volume (truncated, like the draw).
    public static int KnobX(int volume, int trackW, int knobSize = KnobW) => volume * Travel(trackW, knobSize) / 100;

    // The volume a click asks for, clickX counted from the track's left edge. The
    // knob is drawn with a truncated offset, so the click is read the same way: a
    // click on the knob's own center gives its own volume back, and the knob stays
    // put. Exact while the travel is wider than 100; a narrower track can put two
    // volumes on one knob spot.
    public static int VolumeAt(int clickX, int trackW, int knobSize = KnobW)
    {
        int left = clickX - knobSize / 2; // the knob's left edge under the click
        return Math.Clamp((left + 1) * 100 / Travel(trackW, knobSize), 0, 100); // the +1 undoes the truncated draw
    }

    // A press on the track: grab the knob and jump to the click.
    public void Grab(int gx)
    {
        _dragging = true;
        _startVolume = _volume();
        Follow(gx);
    }

    // Every frame while the button is held: only the grabbed slider moves. The
    // let-go frame still follows, or a fast drag stops a frame short.
    public void Drag(bool held, int gx)
    {
        if (!_dragging) return;
        Follow(gx);
        if (!held) Release();
    }

    // Let go where the knob is. The window closing calls this: the mouse may be
    // somewhere else, and the knob is not visible any more to show the jump.
    public void Release()
    {
        if (!_dragging) return;
        _dragging = false;
        if (_volume() != _startVolume) _released(); // nothing moved: nothing to save
    }

    private void Follow(int gx)
    {
        var s = Owner.Get<Rect>()!.Screen;
        int next = VolumeAt(gx - s.X, s.Width, _knobSize);
        // A short track shares one knob position between several values. Grabbing that position must not change the exact value set by +/-.
        if (_volume() is int current && gx - s.X == KnobX(current, s.Width, _knobSize) + _knobSize / 2) return;
        _set(next);
    }

    internal Rectangle KnobBounds(int volume)
    {
        var s = Owner.Get<Rect>()!.Screen;
        return new Rectangle(s.X + KnobX(volume, s.Width, _knobSize),
            s.Y + (s.Height - _knobSize) / 2, _knobSize, _knobSize);
    }

    public void Draw(UiGfx gfx)
    {
        if (_volume() is not int volume) return;
        Round.Fill(gfx, KnobBounds(volume), _knobSize / 2, new Color(45, 104, 77));
    }
}
