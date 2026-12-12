using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The loading screen between the character screen and the world: one WorldSelect background set (a different official
// world per run) drawn full-screen; a set with several frames plays them in a loop, a one-frame set is a still. A progress
// bar rides on the background loader (AssetLoader.BatchDone / BatchTotal). Only the set ids live in memory; StartGame
// submits just the one set it picked.
public partial class MushTownGame
{
    private string? _pendingMode { get => _session.PendingMode; set => _session.PendingMode = value; }

    private void LoadLoadingSets() =>
        _loading.Sets = LoadJson<LoadingSetsData>(Path.Combine(_assetsDir, "ui", "loadbg", "sets.json"));

    private void UpdateLoading(float dtMs)
    {
        _hoverId = ""; // the chars screen's hover does not carry onto the loading screen
        _loading.Advance(dtMs, _resources.Loader!.BatchDone, _resources.Loader.BatchTotal, FinishEnterGame);
    }

    private void DrawLoading()
    {
        GraphicsDevice.Clear(new Color(20, 24, 48)); // behind a background that carries transparency
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        var frames = _loading.Current!.Frames;
        if (_textures.TryGet(frames[_loading.Frame % frames.Count], out var bg))
            _spriteBatch.Draw(bg, new Rectangle(0, 0, GameWidth, GameHeight), Color.White);
        int w = MenuLayout.LoadBarW, h = MenuLayout.LoadBarH, x = (GameWidth - w) / 2, y = MenuLayout.LoadBarY, b = MenuLayout.LoadBarBorder;
        _spriteBatch.Draw(_pixel, new Rectangle(x - b, y - b, w + b * 2, h + b * 2), new Color(0, 0, 0, 170));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, w, h), new Color(60, 60, 72));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, (int)(w * _loading.Progress), h), new Color(120, 200, 120));
        var text = _ui.Get($"Loading... {(int)System.Math.Round(_loading.Progress * 100)}%");
        _spriteBatch.Draw(text, new Vector2((GameWidth - text.Width) / 2, y - text.Height - MenuLayout.LoadTextGap), Color.White);
        _spriteBatch.End();
    }

}

// The flow component is explicitly advanced by Game, never by the world or UI trees.
internal sealed class LoadingScreen : Component
{
    internal LoadingSetsData Sets { get; set; } = new();
    internal LoadingSetData? Current { get; private set; }
    internal int Frame { get; private set; }
    internal float Progress { get; private set; }
    private float _elapsedMs;

    internal void Start(LoadingSetData set)
    {
        Current = set;
        Frame = 0;
        Progress = 0f;
        _elapsedMs = 0f;
    }

    internal void StartRandom() => Start(Sets.Sets[Random.Shared.Next(Sets.Sets.Count)]);

    internal void Advance(float dtMs, int done, int total, Action finish)
    {
        _elapsedMs += dtMs;
        Progress = total <= 0 ? 1f : Math.Min(1f, (float)done / total);
        if (Current is { Frames.Count: > 1 } set)
            Frame = (int)(_elapsedMs / Sets.FrameMs) % set.Frames.Count;
        if (done >= total && _elapsedMs >= 400f)
            finish();
    }

    internal void Clear() => Current = null;

    // The file name picks the longest matching set name and optional trailing frame.
    internal void Pose(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path) ?? "";
        Current = Sets.Sets.OrderByDescending(s => s.Name.Length)
            .FirstOrDefault(s => name.Contains(s.Name, StringComparison.OrdinalIgnoreCase)) ?? Sets.Sets[0];
        var match = System.Text.RegularExpressions.Regex.Match(name, @"_f(\d+)$");
        Frame = match.Success && int.TryParse(match.Groups[1].Value, out int f)
            ? Math.Min(f, Current.Frames.Count - 1) : 0;
        Progress = 0.53f;
    }
}
