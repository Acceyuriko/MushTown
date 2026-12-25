using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client;

// The layouts/*.json files: read at start (and in a Debug build again on every save). The game puts its panels back on the file
// spots in `apply`, after the files are read. A file with a typo does not stop the rest: its error comes back in the list and
// goes to the log.
internal sealed class LayoutReloader : IDisposable
{
    private readonly string _dir;
    private readonly string _layoutPath;
    private readonly string _menuLayoutPath;
    private readonly string _charLayoutPath;
    private readonly string _jobLayoutPath;
    private readonly string _setupLayoutPath;
    private readonly string _bossLoadingLayoutPath;
    private readonly Action<string> _log;
    private readonly Action _apply;
#if DEBUG
    private FileSystemWatcher? _watcher;
    private volatile bool _dirty; // set by the watcher thread, consumed on the game thread
    private int _retry;           // ms to wait before a failed reload is tried again
    private volatile int _tries;  // failed tries of the current save (the watcher thread resets it)
#endif

    internal LayoutReloader(string dir, Action<string> log, Action apply)
    {
        _dir = dir;
        _layoutPath = Path.Combine(dir, "hud-layout.json");
        _menuLayoutPath = Path.Combine(dir, "menu-layout.json");
        _charLayoutPath = Path.Combine(dir, "charselect-layout.json");
        _jobLayoutPath = Path.Combine(dir, "jobselect-layout.json");
        _setupLayoutPath = Path.Combine(dir, "setup-layout.json");
        _bossLoadingLayoutPath = Path.Combine(dir, "boss-loading.json");
        _log = log;
        _apply = apply;
    }

    // Debug builds only: true while a FileSystemWatcher is actively listening.
    internal bool IsWatching
    {
        get
        {
#if DEBUG
            return _watcher != null;
#else
            return false;
#endif
        }
    }

    // Debug builds only: one watcher for the folder, every layout file reloads on save.
    internal void Watch()
    {
#if DEBUG
        if (_watcher != null) return;
        _watcher = new FileSystemWatcher(_dir, "*.json");
        _watcher.Changed += (_, _) => { _dirty = true; _tries = 0; }; // a new save gets a fresh retry budget
        _watcher.Renamed += (_, _) => { _dirty = true; _tries = 0; }; // some editors save by rename
        _watcher.Created += (_, _) => { _dirty = true; _tries = 0; }; // ...or delete-then-create
        _watcher.EnableRaisingEvents = true;
#endif
    }

    public void Dispose()
    {
#if DEBUG
        if (_watcher == null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _watcher = null;
#endif
    }

    // Every Update: a save the watcher saw is read again (Debug builds only).
    internal void Tick(int elapsedMs)
    {
#if DEBUG
        if (_dirty && (_retry -= elapsedMs) <= 0)
        {
            if (TryReload()) { _dirty = false; _retry = 0; _tries = 0; }
            else if (++_tries >= 5) { _dirty = false; _retry = 0; _tries = 0; } // the file stays bad: the log has the line, no loop
            else _retry = 300; // the editor still holds the file: try again, the reader only needs a free moment
        }
#endif
    }

    // True when the files were read: a save that lands while the editor still
    // holds the file fails here (IOException) and the caller tries again in a
    // moment. A file with a typo never reaches this: Guard and
    // PanelLayout.ReloadAll catch it per file and it comes back in the list.
    internal bool TryReload()
    {
        try
        {
            var errors = Load();
            _apply(); // File wins: the game snaps its panels back to the file spots
            foreach (string error in errors) _log($"layout: {error}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log($"layout: {ex.Message}");
            return false; // the editor still holds the file, or it is half written: try again in 300 ms
        }
    }

    private List<string> Load()
    {
        var errors = new List<string>();
        Guard(errors, _layoutPath, () => Layout.Load(_layoutPath));
        Guard(errors, _menuLayoutPath, () => MenuLayout.Load(_menuLayoutPath));
        Guard(errors, _charLayoutPath, () => CharLayout.Load(_charLayoutPath));
        Guard(errors, _jobLayoutPath, () => JobLayout.Load(_jobLayoutPath));
        Guard(errors, _setupLayoutPath, () => SetupLayout.Load(_setupLayoutPath));
        Guard(errors, _bossLoadingLayoutPath, () => BossLoadingLayout.Load(_bossLoadingLayoutPath));
        errors.AddRange(PanelLayout.ReloadAll()); // the panel files (layouts/panel-*.json)
        return errors;
    }

    // One file with a typo must not stop the rest of the reload: the error goes
    // back to the caller (one line in the log) and the other files still load.
    private static void Guard(List<string> errors, string path, Action load)
    {
        try { load(); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { errors.Add($"{path}: {ex.Message}"); }
    }
}
