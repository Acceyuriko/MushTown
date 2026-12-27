using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Persists the screen positions and expand/collapse/sidebar states of all 27
// draggable windows and panels in local GameSettings (data/settings.json).
// Saves only on drag release (when moved) or on state toggle; --shot is isolated.
public partial class MushTownGame
{
    internal const string InvPanelKey = "Inventory";
    internal const string StatPanelKey = "Stat";
    internal const string SkillPanelKey = "Skill";
    internal const string QuestPanelKey = "Quest";
    internal const string SettingsPanelKey = "Settings";
    internal const string ShopPanelKey = "Shop";
    internal const string QuestHelperPanelKey = "QuestHelper";

    internal const string StateChatMinimised = "ChatMinimised";
    internal const string StateInventoryWide = "InventoryWide";
    internal const string StateMinimapBig = "MinimapBig";
    internal const string StateMinimapNpcList = "MinimapNpcList";
    internal const string StateMinimapFilter = "MinimapFilter";
    internal const string StateQuestHelperListOpen = "QuestHelperListOpen";
    internal const string StateEquipTotemOpen = "EquipTotemOpen";
    internal static string QuestGroupStateKey(int group) => $"QuestGroup{group}Open";

    private Point? _dragStartInv, _dragStartStat, _dragStartSkill, _dragStartQuest, _dragStartSettings, _dragStartShop, _dragStartQh;
    private readonly Dictionary<UiWindow, Point> _dragStartWin = new();

    private bool PanelPersistEnabled => _shot.Path == null;

    internal static bool IsDraggableWindow(UiWindow w) =>
        w.Action is not (HotkeyAction.CashShop or HotkeyAction.PartyAsk or HotkeyAction.VStone or HotkeyAction.VPointTransform);

    internal bool HasSavedPanelPosition(string key) =>
        PanelPersistEnabled && TryGetSavedPanelPos(key, out _);

    internal bool HasSavedPanelState(string key) =>
        PanelPersistEnabled && _settings.PanelStates?.ContainsKey(key) == true;

    private bool TryGetSavedPanelPos(string key, out Point pos)
    {
        if (_settings.PanelPositions != null &&
            _settings.PanelPositions.TryGetValue(key, out var arr) &&
            arr is { Length: 2 })
        {
            pos = new Point(arr[0], arr[1]);
            return true;
        }
        pos = Point.Zero;
        return false;
    }

    private bool? SavedPanelState(string key) =>
        _settings.PanelStates != null && _settings.PanelStates.TryGetValue(key, out bool val) ? val : null;

    internal void SavePanelPosition(string key, Point pos)
    {
        if (!PanelPersistEnabled) return;
        try
        {
            _settings = GameSettings.Save(_settingsPath, settings =>
            {
                settings.PanelPositions ??= new Dictionary<string, int[]>();
                settings.PanelPositions[key] = new[] { pos.X, pos.Y };
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GameLog($"panel position save failed ({key}): {ex.Message}");
        }
    }

    internal void SavePanelState(string key, bool value)
    {
        if (!PanelPersistEnabled) return;
        try
        {
            _settings = GameSettings.Save(_settingsPath, settings =>
            {
                settings.PanelStates ??= new Dictionary<string, bool>();
                settings.PanelStates[key] = value;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GameLog($"panel state save failed ({key}): {ex.Message}");
        }
    }

    private void ClearPanelDrags()
    {
        _dragInv = null; _dragStartInv = null;
        _dragStat = null; _dragStartStat = null;
        _dragSkill = null; _dragStartSkill = null;
        _dragQuest = null; _dragStartQuest = null;
        _dragSettings = null; _dragStartSettings = null;
        _dragShop = null; _dragStartShop = null;
        _qhDrag = null; _dragStartQh = null;
        _dragStartWin.Clear();
        foreach (var w in UiWindow.List) w.Drag = null;
    }

    private void UpdateLegacyDrag(
        string key,
        ref Point? drag,
        ref Point? dragStart,
        ref Point pos,
        bool held,
        int gx,
        int gy,
        int w,
        int h,
        Action? onMove = null)
    {
        if (!drag.HasValue)
        {
            dragStart = null;
            return;
        }
        if (!held)
        {
            var start = dragStart;
            drag = null;
            dragStart = null;
            if (start.HasValue && pos != start.Value)
                SavePanelPosition(key, pos);
            return;
        }
        dragStart ??= pos;
        pos = ClampPanel(new Point(gx - drag.Value.X, gy - drag.Value.Y), w, h);
        onMove?.Invoke();
    }

    private int QuestHelperClampH() =>
        _qhListOpen && _qhCount > 0 && _textures.ContainsKey("ui/qhelper_bottom.png")
            ? QuestHelperBodyH(_qhLay, _qhCount, Tex("qhelper_bottom.png").Height)
            : HelperBarH;

    // Restores saved states first (so sizing is accurate), then restores and
    // clamps saved positions. Skipped entirely in --shot mode.
    internal void ApplySavedPanelStatesAndPositions()
    {
        if (!PanelPersistEnabled) return;

        // 1. Expand / collapse / zoom / sidebar states.
        if (SavedPanelState(StateChatMinimised) is bool chatMin)
            _chatWindow.ApplyMinimised(chatMin);

        if (SavedPanelState(StateInventoryWide) is bool invWide)
        {
            _invWide = invWide;
            _invBuilt = false;
        }

        var miniBig = SavedPanelState(StateMinimapBig);
        var miniNpc = SavedPanelState(StateMinimapNpcList);
        var miniFilter = SavedPanelState(StateMinimapFilter);
        if (miniBig.HasValue || miniNpc.HasValue || miniFilter.HasValue)
            _minimap.ApplyStates(miniBig, miniNpc, miniFilter);

        if (SavedPanelState(StateQuestHelperListOpen) is bool qhOpen)
        {
            _qhListOpen = qhOpen;
            if (_qhChevron != null) MoveChevron();
        }

        if (SavedPanelState(StateEquipTotemOpen) is bool totemOpen && WindowFor(HotkeyAction.Equip) is EquipWindow equip)
            equip.ApplyTotemOpen(totemOpen);

        for (int g = 0; g < _questGroupOpen.Length; g++)
        {
            if (SavedPanelState(QuestGroupStateKey(g)) is bool grpOpen)
            {
                _questGroupOpen[g] = grpOpen;
                _questBuilt = false;
                _questKey = "";
            }
        }

        // 2. Positions (with immediate clamping for the restored sizes/states).
        if (TryGetSavedPanelPos(InvPanelKey, out var invPos))
        {
            if (!_invPlaced && !HasSavedPanelState(StateInventoryWide))
                _invWide = _invLay.Get("wide", 0) == 1;
            _invPlaced = true;
            _invPos = ClampPanel(invPos, InvW, InvH);
            _invBuilt = false;
        }
        else if (_invPlaced && HasSavedPanelState(StateInventoryWide))
        {
            _invPos = ClampPanel(_invPos, InvW, InvH);
        }

        if (TryGetSavedPanelPos(StatPanelKey, out var statPos))
        {
            _statPlaced = true;
            _statPos = ClampPanel(statPos, StatW, StatH);
            _statBuilt = false;
        }

        if (TryGetSavedPanelPos(SkillPanelKey, out var skillPos))
        {
            _skillDragged = true;
            _skillPos = ClampPanel(skillPos, SkillW, SkillBodyH);
            _skillBuilt = false;
        }

        if (TryGetSavedPanelPos(QuestPanelKey, out var questPos))
        {
            _questDragged = true;
            _questPos = ClampPanel(questPos, QuestW, QuestH);
            _questBuilt = false;
            _questKey = "";
        }

        if (TryGetSavedPanelPos(SettingsPanelKey, out var settingsPos))
        {
            _settingsPos = ClampPanel(settingsPos, SettingsW, SettingsH);
            _settingsBuilt = false;
        }

        if (TryGetSavedPanelPos(ShopPanelKey, out var shopPos))
        {
            _shopPlaced = true;
            _shopPos = ClampPanel(shopPos, ShopW, ShopH);
            _shopBuilt = false;
        }

        if (TryGetSavedPanelPos(QuestHelperPanelKey, out var qhPos))
        {
            _qhPos = ClampPanel(qhPos, HelperBarW, QuestHelperClampH());
            if (_qhRoot != null) PlaceQuestHelper();
        }
        else if (HasSavedPanelState(StateQuestHelperListOpen))
        {
            _qhPos = ClampPanel(_qhPos, HelperBarW, QuestHelperClampH());
            if (_qhRoot != null) PlaceQuestHelper();
        }

        foreach (var w in UiWindow.List)
        {
            if (!IsDraggableWindow(w)) continue;
            string key = w.Action.ToString();
            if (TryGetSavedPanelPos(key, out var wp))
            {
                w.Pos = w == _minimap ? _minimap.ClampToCurrentMap(wp) : w.ClampPos(wp);
                w.Dirty = true;
            }
            else if (w == _minimap && (miniBig.HasValue || miniNpc.HasValue || miniFilter.HasValue))
            {
                w.Pos = _minimap.ClampToCurrentMap(w.Pos);
                w.Dirty = true;
            }
            else if (w == _chatWindow && HasSavedPanelState(StateChatMinimised))
            {
                w.Pos = w.ClampPos(w.Pos);
                w.Dirty = true;
            }
            else if (w.Action == HotkeyAction.Equip && HasSavedPanelState(StateEquipTotemOpen))
            {
                w.Pos = w.ClampPos(w.Pos);
                w.Dirty = true;
            }
            else if (w == _macroWindow)
            {
                // Unsaved macro window follows the (possibly restored) skill window spot.
                w.Pos = w.LayoutPos();
                w.Dirty = true;
            }
        }
    }
}
