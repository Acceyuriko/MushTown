using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The live performance overlay (start with --perf): frame time, FPS, the Update/Draw/AssetLoader.Pump parts and the
// loader's backlog. It is a measuring view only: it changes no game logic, and with --perf it also records one line a
// second (the same numbers) to logs/perf-<start time>.log. A --shot never shows or logs it (there is no window and no
// live frame). Two timestamps (Update top, Draw end) are always taken even without --perf: they are how the in-game pump
// fills each frame up to 60fps. With no --perf the overlay drawing returns at once.
public partial class MushTownGame
{
    private readonly bool _perf; // --perf was given: draw the overlay
    private static readonly PanelLayout _perfLay = PanelLayout.Load(Path.Combine(LayoutsDir, "panel-perf.json"));

    private long _perfUpdateTop; // tick at the top of Update (always taken: the next frame's upload budget needs it)
    private long _perfDrawTop; // tick at the top of this frame's Draw
    private long _perfPrevDrawTop; // tick at the previous frame's Draw: the frame time is now - this
    private long _perfMaxStartTicks; // when the "max over ~1 s" window began
    private double _perfFrameMs; // the frame time: the gap between two Draws (1000/FPS)
    private double _perfMaxFrameMs; // the biggest frame time in the last ~1 s
    private double _perfUpdateMs;
    private double _perfDrawMs;
    private double _perfBusyMs = FrameBudgetMs; // last frame's pure busy time (Update + Draw, pump excluded); start "busy" so frame one uses the floor

    // The upload budget: each frame fills up to 60fps, but keeps a margin so a spike or one big texture cannot push a frame
    // past 16.7ms (fixed step: a little over drops straight to ~33ms). The 5ms margin leaves it at most about 11ms; the
    // floor is the old 2ms.
    private const double FrameBudgetMs = 16.0;
    private const double UploadMarginMs = 5.0;
    private const double UploadMinMs = 2.0;

    private string[] _perfLines = Array.Empty<string>(); // the baked strings, rebuilt a few times a second
    private double _perfLinesAtMs; // when they are rebuilt next

    private StreamWriter? _perfLog; // --perf: the run's perf log in logs/, one line a second
    private double _perfLogAtMs; // when the next log line is due

    // One entry spans the input poll that opens the shop, OnShown, Build, Draw and the next input poll.
    private sealed class ShopEntry
    {
        public long Start, Shown, Built, Drawn, MusicTicks;
        public int Loads, Misses;
    }

    private ShopEntry? _shopEntry;
    private long _inputAt;
    private int _shopVisits;

    internal void PerfShopStart()
    {
        if (_perfLog != null) _shopEntry = new ShopEntry { Start = _inputAt, Loads = _resources.SyncLoads };
    }

    internal void PerfShopBuilt()
    {
        if (_shopEntry is { Built: 0 } entry) entry.Built = Stopwatch.GetTimestamp();
    }

    private void PerfInputPoll()
    {
        _inputAt = Stopwatch.GetTimestamp();
        if (_shopEntry is not { Drawn: > 0 } entry) return;
        _shopEntry = null;
        double SinceStart(long at) => PerfTicksToMs(at - entry.Start);
        _perfLog!.WriteLine(FormattableString.Invariant(
            $"# cashshop visit={++_shopVisits} shown_ms={SinceStart(entry.Shown):F2} music_ms={PerfTicksToMs(entry.MusicTicks):F2} built_ms={SinceStart(entry.Built):F2} draw_ms={SinceStart(entry.Drawn):F2} input_ms={SinceStart(_inputAt):F2} sync_misses={entry.Misses}"));
    }

    private const double PerfTextRefreshMs = 100; // re-bake the numbers this often (a per-frame bake would skew the Draw ms it shows)

    private static double PerfTicksToMs(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    // Top of Update: start the Update clock (and the frame is timed in Draw). Always taken, not only with --perf: the
    // upload budget is computed from the frame's busy time, which normal play needs too.
    private void PerfUpdateStart()
    {
        _perfUpdateTop = Stopwatch.GetTimestamp();
    }

    // Top of Update: a new frame, so zero the loader's per-frame sums, then its one Pump. Every other Pump of the frame
    // (the on-demand one in LoadFramesNow) adds to the same sums, and Draw reads them: the Pump ms and upload/frame are
    // the whole frame's. The ?. keeps the --perf --shot --show case (Run with no loader) working.
    private void PerfPump()
    {
        _resources.Loader?.BeginFrame();
        // No upload budget on the loading screen: it uploads everything decoded so far every frame, which is what the
        // wait needs. Everywhere else fill what is left of this frame after the last frame's busy time (see NextUploadBudgetMs).
        _resources.Loader?.Pump(GraphicsDevice, _screen == Screen.Loading ? double.PositiveInfinity : NextUploadBudgetMs());
    }

    // The in-game upload budget for this frame: 16ms minus the previous frame's pure busy time (Update + Draw, pump
    // excluded so it cannot shrink its own budget and oscillate), minus a 5ms margin; never below 2ms. With ~1ms busy that
    // is about 10ms, so the Pump stays where it is and the pictures it uploads still show this frame.
    private double NextUploadBudgetMs() => Math.Max(UploadMinMs, FrameBudgetMs - _perfBusyMs - UploadMarginMs);

    // Top of Draw: the frame time (since the last Draw), the max over ~1 s and the Update duration (Update top -> here).
    private void PerfFrameTop()
    {
        if (!_perf) return;
        long now = Stopwatch.GetTimestamp();
        if (_perfPrevDrawTop != 0)
        {
            _perfFrameMs = PerfTicksToMs(now - _perfPrevDrawTop);
            if (PerfTicksToMs(now - _perfMaxStartTicks) > 1000)
            {
                _perfMaxStartTicks = now;
                _perfMaxFrameMs = _perfFrameMs;
            }
            else
            {
                _perfMaxFrameMs = Math.Max(_perfMaxFrameMs, _perfFrameMs);
            }
        }
        else
        {
            _perfMaxStartTicks = now;
        }
        _perfPrevDrawTop = now;
        if (_perfUpdateTop != 0) _perfUpdateMs = PerfTicksToMs(now - _perfUpdateTop);
        _perfDrawTop = now;
    }

    // End of Draw (live), after the blit and before the present: so the gap from the top of Update is only Update + Draw,
    // with no vsync wait in it. Always measured (not only with --perf): this is next frame's busy time for the budget.
    private void PerfDrawDone()
    {
        long now = Stopwatch.GetTimestamp();
        if (_perf)
        {
            _perfDrawMs = PerfTicksToMs(now - _perfDrawTop);
            if (!_firstFrameDrawn)
            {
                using var process = Process.GetCurrentProcess();
                _perfLog!.WriteLine(FormattableString.Invariant($"# startup first_draw_ms={(DateTime.Now - process.StartTime).TotalMilliseconds:F2} quiet={_quiet}"));
            }
            if (_shopEntry is { Built: > 0, Drawn: 0 } entry)
            {
                entry.Drawn = now;
                entry.Misses = _resources.SyncLoads - entry.Loads;
            }
        }
        // Pure busy time = Update + Draw minus the upload time (Pump runs inside Update): counting the upload would shrink
        // the next frame's budget, then grow it back, and the budget would swing frame to frame.
        _perfBusyMs = PerfTicksToMs(now - _perfUpdateTop) - _resources.Loader!.PumpMs;
    }

    // --perf: open the run's log now, so its name is the start time and it exists before the first game frame.
    // A --shot never opens it (shot mode never draws the overlay); with no --perf this does nothing.
    private void OpenPerfLog()
    {
        if (!_perf || _shot.Path != null) return;
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "logs");
        Directory.CreateDirectory(dir);
        _perfLog = new StreamWriter(Path.Combine(dir, $"perf-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}.log")) { AutoFlush = true };
        _perfLog.WriteLine("time\tfps\tframe_ms\tframe_max_1s_ms\tupdate_ms\tdraw_ms\tpump_ms\tdecode_q\tupload_q\tloaded\tupload_frame");
    }

    // --perf: one log line a second from the same numbers the overlay shows (no second measurement).
    private void LogPerf()
    {
        if (_timeMs < _perfLogAtMs) return;
        _perfLogAtMs = _timeMs + 1000;
        var a = _resources.Loader!; // the overlay only draws live, where the loader exists
        double fps = _perfFrameMs > 0 ? 1000.0 / _perfFrameMs : 0;
        _perfLog!.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{fps:0.0}\t{_perfFrameMs:0.0}\t{_perfMaxFrameMs:0.0}\t{_perfUpdateMs:0.00}\t{_perfDrawMs:0.00}\t{a.PumpMs:0.00}\t{a.PendingDecode}\t{a.PendingUpload}\t{a.TotalLoaded}\t{a.FrameUploadCount}");
    }

    // The overlay: a black panel and its lines, drawn after the HUD so nothing covers it. Live only.
    private void DrawPerfOverlay()
    {
        if (_timeMs >= _perfLinesAtMs)
        {
            _perfLinesAtMs = _timeMs + PerfTextRefreshMs;
            _perfLines = PerfText();
        }
        LogPerf(); // one log line a second, beside the text bake

        int x = _perfLay.Get("x", 12), y = _perfLay.Get("y", 300);
        int lineH = _perfLay.Get("lineH", 18), fontPx = _perfLay.Get("fontPx", 14);
        int pad = _perfLay.Get("pad", 6);
        var bg = new Color(0, 0, 0, _perfLay.Get("bgAlpha", 180));

        var tex = new Texture2D[_perfLines.Length];
        int w = 0;
        for (int i = 0; i < _perfLines.Length; i++)
        {
            tex[i] = _ui.GetSized(_perfLines[i], fontPx);
            if (tex[i].Width > w) w = tex[i].Width;
        }
        _spriteBatch.Draw(_pixel, new Rectangle(x - pad, y - pad, w + pad * 2, _perfLines.Length * lineH + pad * 2), bg);
        for (int i = 0; i < _perfLines.Length; i++)
            _spriteBatch.Draw(tex[i], new Vector2(x, y + i * lineH), Color.White);
    }

    // The numbers. FPS and the frame time share one source: the gap between two Draws.
    private string[] PerfText()
    {
        double fps = _perfFrameMs > 0 ? 1000.0 / _perfFrameMs : 0;
        var a = _resources.Loader!; // DrawPerfOverlay only runs live, where the loader exists
        return
        [
            $"FPS {fps:0.0}",
            $"Frame {_perfFrameMs:0.0} ms  max {_perfMaxFrameMs:0.0} ms",
            $"Update {_perfUpdateMs:0.00} ms",
            $"Draw {_perfDrawMs:0.00} ms",
            $"Pump {a.PumpMs:0.00} ms",
            $"Loader  decodeQ {a.PendingDecode}  uploadQ {a.PendingUpload}",
            $"loaded {a.TotalLoaded}  upload/frame {a.FrameUploadCount}",
        ];
    }
}
