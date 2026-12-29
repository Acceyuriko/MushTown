using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// The session of one run: the log file, the net (host or join), entering the game from the menu, leaving it to the character screen, the save of the character, and
// the end of the window (UnloadContent).
public partial class MushTownGame
{
    protected override void UnloadContent()
    {
        CleanupResources();
        base.UnloadContent();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) CleanupResources();
        base.Dispose(disposing);
    }

    // Runs once whether the game exits normally (UnloadContent) or a test disposes it without calling Run().
    private void CleanupResources()
    {
        if (_resourcesDisposed) return;
        _resourcesDisposed = true;
        if (Window != null) Window.ClientSizeChanged -= OnClientSizeChanged;
        _layouts.Dispose(); // release Debug FileSystemWatcher before dropping object graph
        _resources.Stop(); // stop decode workers before touching any textures
        _perfLog?.Dispose(); // --perf: flush and close the run's perf log
        _perfLog = null;
        ClearBossSpineRigs();
        _mapSpines?.Dispose();
        _mapSpines = null;
        _bossSpine?.Dispose();
        _bossSpine = null;
        _bossSpineAnimator = null;
        _spine?.Dispose();
        _spine = null;
        _spineId = -1;
        if (_ui != null) { _ui.Dispose(); _ui = null!; } // Initialize may have thrown before LoadMenuContent ran
        if (_pixel != null) { _pixel.Dispose(); _pixel = null!; }
        _cursorTex?.Dispose();
        _cursorTex = null;
        foreach (var t in _hoverSet.Tex) t.Dispose();
        _hoverSet.Tex.Clear();
        foreach (var t in _clickSet.Tex) t.Dispose();
        _clickSet.Tex.Clear();
        foreach (var t in _itemSet.Tex) t.Dispose();
        _itemSet.Tex.Clear();
        // WorldMapUi.* and WorldMapArt._masks hold pure managed read-only data / CPU bool masks (no unmanaged handles), left for M3.
        TraceIcon.Clear(GraphicsDevice);
        _resources.Dispose(); // disposes all cached Texture2D and the fallback placeholder
        _presenter.Dispose(); // disposes Scene, Blur and Fade render targets
        _spriteBatch?.Dispose();
        _spriteBatch = null!;
        DisposeAudio();
        _network.Clear();
        if (_windows != null)
        {
            foreach (var w in _windows) UiWindow.List.Remove(w);
            _windows.Clear();
        }
    }

    internal void ExitSession()
    {
        ClearPanelDrags();
        SaveChara();
        _resources.Stop();
        _network.Dispose();
    }

    // One sink for the log files. Socket threads call it too, so a dead disk
    // must never throw here: the write is best-effort.
    private void GameLog(string line)
    {
        try
        {
            _rollLog?.Write(line);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private string NetLogPath() =>
        Path.Combine(Path.GetDirectoryName(_assetsDir)!, "logs", $"net-{Environment.ProcessId}.log");

    private void StartNet(bool host, string? joinHost)
    {
        // net play often runs two instances on one PC; keep the unfocused one at full speed
        InactiveSleepTime = TimeSpan.Zero;
        _rollLog ??= new RollLog(NetLogPath());
        _network.Start(host, joinHost, GameLog, _assetsDir, finalRatio: _finalRatio);
        var chara = _save?.Slots[_slot];
        if (chara != null) { PushBuild(); PushName(); PushAppearance(); PushQuestSync(); } // CLI sessions skip: the server defaults them to beginner
    }

    // mode: "host" = host here, else join that IP. The menu path starts the "loading" screen here: the map data, the
    // position and the net come up now; the world art goes to the background loader and FinishEnterGame enters the game.
    private void StartGame(string mode)
    {
        var chara = _save!.Slots[_slot]!;
        _questLog.Sync(chara); // slot switches swap the chara: rebuild live states from the save
        if (chara.Map != _mapSession.Id) LoadMapData(chara.Map);
        if (IsBossBattleMap(_mapSession.Map.Info, _mapSession.Id)) // an older save that stands in a boss room or reward map
        {
            ToBossLobby(chara);
            LoadMapData(chara.Map);
        }
        if (IsBossMap(chara.Map) || (chara.BossReturnMap > 0 && IsBossMap(chara.BossReturnMap)))
            SanitizeBossReturnMap(chara);
        if (chara.X != null && chara.Y != null)
        {
            _mover.X = chara.X.Value;
            _mover.Y = chara.Y.Value;
            _mover.Ground = null; // falls onto whatever is below (or respawns from the void)
            ResetMotion();
        }
        else
        {
            Spawn();
        }
        SnapCamera();
        ClearPeers();
        _names.Clear(); // ids restart every server run: peer tags must not cross sessions
        try
        {
            StartNet(mode == "host", mode == "host" ? null : mode);
        }
        catch
        {
            _network.Clear(); // failed join/host must not leak a half server
            throw;
        }
        _pendingMode = mode;
        _loading.StartRandom();
        LoadTexture(_loading.Current!.Frames[0]); // the first frame now: the loading screen shows it as a still (the other frames would queue ahead of the world art)
        var need = EntryTextures();
        _resources.Loader!.BeginBatch(need); // the progress bar counts this batch (loader done / total)
        foreach (string image in need) SubmitTexture(image); // the world art decodes on the worker threads
        foreach (string image in HotkeySkillFrames()) SubmitTexture(image); // the skill frames load too, but the bar does not wait for them
        _bossPreload.Cancel();
        _loadBeat = 0; // a black map-change beat left over from the game must not black out the loading screen
        _screen = Screen.Loading;
    }

    // The loading screen finished (the entry batch is up): enter the world exactly as StartGame used to finish it.
    private void FinishEnterGame()
    {
        var chara = _save!.Slots[_slot]!;
        GameLog($"{chara.Name} entered the game ({_pendingMode})");
        _mapSession.StopLocal(); _localCashDrops.Clear(); ClearMobs(); ClearDrops(); DropNumbers(); DropFx(); _combat.Fighter.Reset(); _combat.HiddenSummons.Clear(); _combat.Hurt.Clear(); // net: the server pushes mobs
        var kb = _readKeyboard(); // menu trips don't track game keys: seed edges from live state
        _hud.Input.Seed(kb);
        SyncPortalPredicates(_mapSession.Id); // login straight into a boss lobby must enable script portals before Reseed
        ReseedPortalState(); // the arrival spot, not the old one
        RefreshStats(); // a new character's FullPool must be real before the first frame draws (Update only clamps one frame later)
        ClampPoolsToMax();
        if (chara.Hp == 0 && InBossField) // he quit lying dead in a boss room (the save has him in its lobby): that death is counted already, he is up again
        {
            chara.Hp = MaxHpNow();
            chara.Mp = MaxMpNow();
        }
        _pendingMode = null;
        // Free the loading background's frame 0 (the only frame loaded now).
        foreach (string f in _loading.Current!.Frames)
        {
            if (_textures.Remove(f, out var tex)) tex.Dispose();
        }
        _loading.Clear();
        _screen = Screen.Game;
        ApplySavedPanelStatesAndPositions();
        BuildGameScene();
        LoadMapSpines();
        _bgmAfterFrame = true; // the map's track plays after the first game frame: reading the whole wav now would hold the world back
        _gameFrameDrawn = false; // this entry's BGM has not seen a game frame yet (the flag may still be set from the last one)
        SubmitGameSkillTextures(); // every other skill frame: the background loader fills them in
    }

    private void ToChars()
    {
        try
        {
            SaveChara();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _error = ex.Message; } // disk full: say so on the menu, still step out
        _network.Clear();
        _chairId = 0; _chairElapsedMs = 0f; _chairRecoverMs = 0f;
        ClearPeers();
        ClearParty(); // the party dies with the session (the members, the ask and the chat target)
        _mapSession.StopLocal();
        _mapSession.SetPlatforms(false); // the flame dies with the session; the map stays loaded and is not reloaded on the next entry
        ClearPapulatusRoom();
        _bossRoom = null; // the boss room dies with the session
        _bossReadySentMap = 0;
        _bossPreload.Cancel();
        _localCashDrops.Clear();
        ClearMobs();
        ClearDrops();
        DropNumbers();
        DropPets(); // the pets go with the character: they stand beside whoever enters next, not where this one left
        _talkNpc = 0; _talkQuest = 0; _talkPage = 0; // modals never survive the exit (same map skips the reload that clears them)
        CloseQuestConfirm(); // a stale teleport/forfeit question must not follow the character out
        _showShop = false; // NPC-bound like talk
        _shopBuybacks.Clear(); // the next character must not see this one's sold items
        _shopQtyId = 0;
        _shopNotice = "";
        _petNotice = "";
        _petPotionAt.Clear(); // the next character starts with every potion ready
        _shopQtyField.Unfocus();
        _shopBuilt = false;
        // In-game windows never survive the exit: a map list left open would
        // keep its wheel baseline across the character screen.
        CloseAllWindows();
        ClearPanelDrags();
        ClearHeld(); // a target a click picked up does not follow the character out
        _combat.Macro.Stop(); // a running macro does not follow the character out
        _talkKey = ""; _questKey = ""; _qhBuiltKey = ""; _qhHidden = false; _qhCount = 0; _qhDrag = null; // cached helper rows die with the char; saved position/open state survive
        _questBuilt = false; _questBuiltKey = ""; _questSel = 0; _questDetail = null; _showQuest = false; // the next character starts with a closed, unselected window; saved position/group state survive
        DropFx();
        _combat.Fighter.Reset(); _combat.HiddenSummons.Clear();
        ZeroCamera(); // no map behind the select screen anymore
        var kb = _readKeyboard(); // held Enter/Back must not fall through as a fresh press
        _enterWasDown = kb.IsKeyDown(Keys.Enter);
        _backWasDown = kb.IsKeyDown(Keys.Back);
        _backTimer = 0;
        _focus = "";
        _hud.EscWasDown = true; // the held Esc must not fall through into menu nav
        _screen = Screen.Chars;
        BuildCharsScene();
        _scenes.Show(_menuScene);
        PlayScreenBgm(); // back to the login theme
    }

    // Leaving the game closes every window: the minimap and the chat log
    // re-show themselves in OnClosed.
    private void CloseAllWindows()
    {
        foreach (var w in UiWindow.List) { w.Show = false; w.OnClosed(); }
    }

    // Write the character snapshot at the current position. The key window's
    // Save uses it too: a preset cannot be written without the whole file.
    private void SaveChara() => SaveCharaState(returnHand: true);

    // The same save without putting down what the hand carries: a pet potion box that empties must not clear the hand.
    private void SaveCharaKeepHand() => SaveCharaState(returnHand: false);

    private void SaveCharaState(bool returnHand)
    {
        // CLI bypass has no save; menus never entered the game either:
        // saving menu-time coordinates would wipe the real saved position.
        // Shots never save: shot mode rides on a demo store, so saving
        // would wipe the player's real saves file.
        if (_shot.Path != null || _save == null || _screen != Screen.Game) return;
        var chara = _save.Slots[_slot]!;
        if (returnHand && !WornHeld) _hand.Return(); // the held cell preview clears (a worn piece in hand stays: its box keeps it, a save changes nothing about it); bag counts never moved (the hand is never saved)
        chara.Map = _mapSession.Id;
        chara.X = (int)Math.Floor(_mover.X);
        chara.Y = (int)Math.Floor(_mover.Y);
        if (IsBossBattleMap(_mapSession.Map.Info, _mapSession.Id)) ToBossLobby(chara);
        _store.Save(_savesPath);
        GameLog($"saved {chara.Name} at map {chara.Map} ({chara.X},{chara.Y})");
    }

    // No character is saved in a boss room (user 2026-12-24): its place is the lobby, the room map's returnMap
    // (or forcedReturn when returnMap points to itself, e.g. Gollux head 863010600 -> 863010000), at that map's spawn.
    private void ToBossLobby(CharaSlot chara)
    {
        chara.Map = BossLobbyTarget(_mapSession.Map.Info, _mapSession.Id);
        chara.X = chara.Y = null;
    }
}
