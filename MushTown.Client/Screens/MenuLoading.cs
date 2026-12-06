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
    private LoadingSetsData _loadingSets = new(); // the candidate sets, read once at start (names only, no textures)
    private LoadingSetData? _loadingSet; // the one set this run picked
    private int _loadingBgFrame; // the frame of that set the loading screen shows now

    private string? _pendingMode; // "host" or the join IP, kept until the loading screen finishes
    private float _loadPct; // 0..1, the bar
    private float _loadElapsedMs; // so the bar is on screen for a moment even on a fast load
    private const float LoadMinMs = 400f;

    private void LoadLoadingSets() =>
        _loadingSets = LoadJson<LoadingSetsData>(Path.Combine(_assetsDir, "ui", "loadbg", "sets.json"));

    private LoadingSetData PickLoadingSet() => _loadingSets.Sets[Random.Shared.Next(_loadingSets.Sets.Count)];

    // The entry batch is done (and a short beat passed) when the loader has uploaded every queued png. A slow load keeps
    // the bar moving and the animation playing; a fast one still shows the bar briefly.
    private void UpdateLoading(float dtMs)
    {
        _hoverId = ""; // the chars screen's hover does not carry onto the loading screen
        _loadElapsedMs += dtMs;
        int total = _assetLoader!.BatchTotal;
        _loadPct = total <= 0 ? 1f : System.Math.Min(1f, (float)_assetLoader.BatchDone / total);
        if (_loadingSet is { Frames.Count: > 1 } set)
            _loadingBgFrame = (int)(_loadElapsedMs / _loadingSets.FrameMs) % set.Frames.Count;
        if (_assetLoader.BatchDone >= total && _loadElapsedMs >= LoadMinMs)
            FinishEnterGame();
    }

    private void DrawLoading()
    {
        GraphicsDevice.Clear(new Color(20, 24, 48)); // behind a background that carries transparency
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        var frames = _loadingSet!.Frames;
        if (_textures.TryGet(frames[_loadingBgFrame % frames.Count], out var bg))
            _spriteBatch.Draw(bg, new Rectangle(0, 0, GameWidth, GameHeight), Color.White);
        int w = MenuLayout.LoadBarW, h = MenuLayout.LoadBarH, x = (GameWidth - w) / 2, y = MenuLayout.LoadBarY, b = MenuLayout.LoadBarBorder;
        _spriteBatch.Draw(_pixel, new Rectangle(x - b, y - b, w + b * 2, h + b * 2), new Color(0, 0, 0, 170));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, w, h), new Color(60, 60, 72));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, (int)(w * _loadPct), h), new Color(120, 200, 120));
        var text = _ui.Get($"Loading... {(int)System.Math.Round(_loadPct * 100)}%");
        _spriteBatch.Draw(text, new Vector2((GameWidth - text.Width) / 2, y - text.Height - MenuLayout.LoadTextGap), Color.White);
        _spriteBatch.End();
    }

    // A loading shot picks its set by a world name in the file name (loading_2512_1_f8 -> 2512_1); no name -> the first set.
    // Longest name first: specialSundayMaple must win over its substring sundayMaple.
    private LoadingSetData PickLoadingSetForShot()
    {
        string name = Path.GetFileNameWithoutExtension(_shot.Path!) ?? "";
        foreach (var set in _loadingSets.Sets.OrderByDescending(s => s.Name.Length))
            if (name.Contains(set.Name, StringComparison.OrdinalIgnoreCase)) return set;
        return _loadingSets.Sets[0];
    }

    // A trailing _f<n> in the loading shot's file name picks the animation frame (loading_2512_1_f8 -> 8); else frame 0.
    private int LoadingShotFrame(int count)
    {
        var m = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(_shot.Path!) ?? "", @"_f(\d+)$");
        return m.Success && int.TryParse(m.Groups[1].Value, out int f) ? System.Math.Min(f, count - 1) : 0;
    }
}
