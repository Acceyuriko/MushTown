using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The loading screen between the character screen and the world: one random background plus a progress bar driven by the
// background loader (AssetLoader.BatchDone / BatchTotal). Only the candidate ids live in memory; StartGame loads just the one
// picked. A loaded texture stays transparent until its decode is up, so the bar is what shows the wait.
public partial class MushTownGame
{
    // Candidates for the loading background (already exported map art): ids only, never loaded as a set.
    private static readonly string[] LoadingBackgrounds =
    {
        "back/extinction/2.png", "back/extinction/3.png", "back/extinction/4.png", "back/extinction/5.png",
        "back/extinction/15.png", "back/extinction/19.png", "back/extinction/21.png",
        "back/2025Collabo/0.png", "back/2025Collabo/1.png", "back/2025Collabo/2.png",
        "back/mapleIsland/16.png", "back/halloween2/37.png",
    };

    private string? _loadingBg; // the one background this run picked
    private string? _pendingMode; // "host" or the join IP, kept until the loading screen finishes
    private float _loadPct; // 0..1, the bar
    private float _loadElapsedMs; // so the bar is on screen for a moment even on a fast load
    private const float LoadMinMs = 400f;

    private string PickLoadingBackground() => LoadingBackgrounds[Random.Shared.Next(LoadingBackgrounds.Length)];

    // The entry batch is done (and a short beat passed) when the loader has uploaded every queued png. A slow load keeps
    // the bar moving; a fast one still shows it briefly.
    private void UpdateLoading(float dtMs)
    {
        _hoverId = ""; // the chars screen's hover does not carry onto the loading screen
        _loadElapsedMs += dtMs;
        int total = _assetLoader!.BatchTotal;
        _loadPct = total <= 0 ? 1f : System.Math.Min(1f, (float)_assetLoader.BatchDone / total);
        if (_assetLoader.BatchDone >= total && _loadElapsedMs >= LoadMinMs)
            FinishEnterGame();
    }

    private void DrawLoading()
    {
        GraphicsDevice.Clear(new Color(20, 24, 48)); // behind a background that carries transparency
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        if (_textures.TryGet(_loadingBg!, out var bg))
            _spriteBatch.Draw(bg, new Rectangle(0, 0, GameWidth, GameHeight), Color.White);
        int w = MenuLayout.LoadBarW, h = MenuLayout.LoadBarH, x = (GameWidth - w) / 2, y = MenuLayout.LoadBarY, b = MenuLayout.LoadBarBorder;
        _spriteBatch.Draw(_pixel, new Rectangle(x - b, y - b, w + b * 2, h + b * 2), new Color(0, 0, 0, 170));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, w, h), new Color(60, 60, 72));
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, (int)(w * _loadPct), h), new Color(120, 200, 120));
        var text = _ui.Get($"Loading... {(int)System.Math.Round(_loadPct * 100)}%");
        _spriteBatch.Draw(text, new Vector2((GameWidth - text.Width) / 2, y - text.Height - MenuLayout.LoadTextGap), Color.White);
        _spriteBatch.End();
    }
}
