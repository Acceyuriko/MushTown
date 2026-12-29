using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PanelPositionSaveTests
{
    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "MushTown.PanelPosTest." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static MushTownGame MakeGame(string dataDir, ShotOptions? shot = null)
    {
        UiWindow.List.Clear();
        var game = new MushTownGame(shot ?? new ShotOptions(), false, null, false, false, 0, dataDir, quiet: true);
        TestGame.EmptyInput(game);
        TestGame.Call(game, "LoadSettings");
        return game;
    }

    private static T Field<T>(object o, string name) =>
        (T)o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;

    private static UiWindow Win(MushTownGame game, HotkeyAction action) =>
        TestGame.Get<List<UiWindow>>(game, "_windows").Single(w => w.Action == action);

    private static string SettingsPath(string dataDir) => Path.Combine(dataDir, "settings.json");

    [TestMethod]
    public void DragAndReleaseSavesOnceForLegacyPanelsAndQuestHelper()
    {
        string dir = TempDir();
        try
        {
            using var game = MakeGame(dir);
            string path = SettingsPath(dir);
            // Mark legacy panels built so headless UpdateHud exercises drag/save without loading GPU textures.
            TestGame.Set(game, "_invBuilt", true);
            TestGame.Set(game, "_invBuiltTab", TestGame.Get<int>(game, "_invTab"));
            TestGame.Set(game, "_statBuilt", true);
            TestGame.Set(game, "_skillBuilt", true);
            TestGame.Set(game, "_skillBuiltTab", TestGame.Get<int>(game, "_skillTab"));
            TestGame.Set(game, "_questBuilt", true);
            TestGame.Set(game, "_settingsBuilt", true);
            TestGame.Set(game, "_shopBuilt", true);
            Win(game, HotkeyAction.Chat).Show = false;
            Win(game, HotkeyAction.Minimap).Show = false;

            // Inventory: drag moves without writing, release writes once (and clamps with full InvH).
            TestGame.Set(game, "_invPos", new Point(100, 120));
            TestGame.Set(game, "_dragInv", new Point(10, 10));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, true, 260, 180, 16f);
            Assert.IsFalse(File.Exists(path), "must not write while dragging Inventory");
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, false, 260, 180, 16f);
            var saved = GameSettings.Load(path);
            CollectionAssert.AreEqual(new[] { 250, 170 }, saved.PanelPositions!["Inventory"]);

            // Skill: drag clamps with full SkillBodyH and saves on release.
            TestGame.Set(game, "_skillPos", new Point(200, 100));
            TestGame.Set(game, "_dragSkill", new Point(0, 0));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, true, 260, 999, 16f);
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, false, 260, 999, 16f);
            var skillPos = GameSettings.Load(path).PanelPositions!["Skill"];
            Assert.AreEqual(260, skillPos[0]);
            Assert.IsTrue(skillPos[1] <= 768 - 361, $"Skill bottom must stay on screen, got y={skillPos[1]}");

            // Drag and release without moving does not rewrite the file.
            TestGame.Set(game, "_dragStat", new Point(5, 5));
            TestGame.Set(game, "_statPos", new Point(300, 40));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, true, 305, 45, 16f);
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, false, 305, 45, 16f);
            Assert.IsFalse(GameSettings.Load(path).PanelPositions!.ContainsKey("Stat"), "unchanged drag must not save");

            // Stat: moved drag saves on release (clamped to StatH=709 -> max y = 59).
            TestGame.Set(game, "_dragStat", new Point(5, 5));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, true, 405, 55, 16f);
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, false, 405, 55, 16f);
            CollectionAssert.AreEqual(new[] { 400, 50 }, GameSettings.Load(path).PanelPositions!["Stat"]);

            // Settings: moved drag saves on release with full height clamp.
            TestGame.Set(game, "_settingsPos", new Point(200, 200));
            TestGame.Set(game, "_dragSettings", new Point(0, 0));
            TestGame.Call(game, "UpdateSettingsDrag", true, 350, 999);
            TestGame.Call(game, "UpdateSettingsDrag", false, 350, 999);
            var settingsPos = GameSettings.Load(path).PanelPositions!["Settings"];
            Assert.AreEqual(350, settingsPos[0]);
            Assert.IsTrue(settingsPos[1] <= 768 - 344, $"Settings bottom must stay on screen, got y={settingsPos[1]}");

            // QuestHelper: moved drag saves on release.
            TestGame.Set(game, "_qhRoot", new GameObject());
            TestGame.Get<GameObject>(game, "_qhRoot").Add(new Rect(new Rectangle(0, 0, MushTownGame.HelperBarW, MushTownGame.HelperBarH)));
            TestGame.Set(game, "_qhPos", new Point(900, 50));
            TestGame.Set(game, "_qhDrag", new Point(10, 10));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, true, 710, 110, 16f);
            Assert.AreEqual(new Point(700, 100), TestGame.Get<Point>(game, "_qhPos"));
            TestGame.Call(game, "UpdateHud", new KeyboardState(), false, false, 710, 110, 16f);
            CollectionAssert.AreEqual(new[] { 700, 100 }, GameSettings.Load(path).PanelPositions!["QuestHelper"]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void DragAndReleaseSavesOnceForUiWindowsAndMacroKeepsPosition()
    {
        string dir = TempDir();
        try
        {
            using var game = MakeGame(dir);
            string path = SettingsPath(dir);

            var equip = Win(game, HotkeyAction.Equip);
            var chat = Win(game, HotkeyAction.Chat);
            var mini = Win(game, HotkeyAction.Minimap);
            var macro = Win(game, HotkeyAction.MacroList);

            equip.Show = true;
            equip.Pos = new Point(200, 100);
            equip.Drag = new Point(10, 10);
            TestGame.Call(game, "DragWindows", true, 360, 190);
            Assert.IsFalse(File.Exists(path), "must not write while dragging Equip");
            TestGame.Call(game, "DragWindows", false, 360, 190);
            CollectionAssert.AreEqual(new[] { 350, 180 }, GameSettings.Load(path).PanelPositions!["Equip"]);

            chat.Show = true;
            chat.Pos = new Point(10, 500);
            chat.Drag = new Point(0, 0);
            TestGame.Call(game, "DragWindows", true, 80, 480);
            TestGame.Call(game, "DragWindows", false, 80, 480);
            CollectionAssert.AreEqual(new[] { 80, 480 }, GameSettings.Load(path).PanelPositions!["Chat"]);

            mini.Show = true;
            mini.Pos = new Point(0, 0);
            mini.Drag = new Point(0, 0);
            TestGame.Call(game, "DragWindows", true, 120, 40);
            TestGame.Call(game, "DragWindows", false, 120, 40);
            CollectionAssert.AreEqual(new[] { 120, 40 }, GameSettings.Load(path).PanelPositions!["Minimap"]);

            // MacroWindow: drag & release saves, reopening must NOT reset beside skill window.
            macro.Show = true;
            macro.Pos = new Point(500, 100);
            macro.Drag = new Point(0, 0);
            TestGame.Call(game, "DragWindows", true, 720, 210);
            TestGame.Call(game, "DragWindows", false, 720, 210);
            CollectionAssert.AreEqual(new[] { 720, 210 }, GameSettings.Load(path).PanelPositions!["MacroList"]);
            macro.Show = false;
            macro.OnShown();
            Assert.AreEqual(new Point(720, 210), macro.Pos, "MacroWindow must keep saved position on reopen");

            // Fresh game restores all four windows.
            using var reloaded = MakeGame(dir);
            reloaded.ApplySavedPanelStatesAndPositions();
            Assert.AreEqual(new Point(350, 180), Win(reloaded, HotkeyAction.Equip).Pos);
            Assert.AreEqual(new Point(80, 480), Win(reloaded, HotkeyAction.Chat).Pos);
            Assert.AreEqual(new Point(120, 40), Win(reloaded, HotkeyAction.Minimap).Pos);
            var reloadedMacro = Win(reloaded, HotkeyAction.MacroList);
            reloadedMacro.OnShown();
            Assert.AreEqual(new Point(720, 210), reloadedMacro.Pos);

            // KeyConfigWindow.Open() must preserve saved position instead of resetting to LayoutPos().
            reloaded.SavePanelPosition(HotkeyAction.KeyConfig.ToString(), new Point(123, 88));
            reloaded.ApplySavedPanelStatesAndPositions();
            var keyCfg = (KeyConfigWindow)Win(reloaded, HotkeyAction.KeyConfig);
            keyCfg.Open();
            Assert.AreEqual(new Point(123, 88), keyCfg.Pos, "KeyConfigWindow.Open() must keep saved position");
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void StateTogglesSaveImmediatelyAndRestoreInNewGame()
    {
        string dir = TempDir();
        try
        {
            using (var game = MakeGame(dir))
            {
                var chat = (ChatWindow)Win(game, HotkeyAction.Chat);
                var mini = (MinimapWindow)Win(game, HotkeyAction.Minimap);
                var equip = (EquipWindow)Win(game, HotkeyAction.Equip);

                TestGame.Call(chat, "Minimise");
                TestGame.Call(mini, "SwitchLayout", true);
                TestGame.Call(mini, "SetNpcListOpen", true);
                TestGame.Call(mini, "SetFilterOpen", true);
                equip.ToggleTotem();
                TestGame.Call(game, "ToggleQuestGroup", 1);
                TestGame.Set(game, "_qhRoot", new GameObject());
                TestGame.Get<GameObject>(game, "_qhRoot").Add(new Rect(new Rectangle(0, 0, MushTownGame.HelperBarW, MushTownGame.HelperBarH)));
                TestGame.Set(game, "_qhChevron", new GameObject());
                TestGame.Get<GameObject>(game, "_qhChevron").Add(new Rect(new Rectangle(0, 0, 11, 11)));
                TestGame.Call(game, "ToggleQuestHelperList");
                game.SavePanelState(MushTownGame.StateInventoryWide, true);

                var states = GameSettings.Load(SettingsPath(dir)).PanelStates!;
                Assert.IsTrue(states[MushTownGame.StateChatMinimised]);
                Assert.IsTrue(states[MushTownGame.StateInventoryWide]);
                Assert.IsTrue(states[MushTownGame.StateMinimapBig]);
                Assert.IsTrue(states[MushTownGame.StateMinimapNpcList]);
                Assert.IsTrue(states[MushTownGame.StateMinimapFilter]);
                Assert.IsTrue(states[MushTownGame.StateEquipTotemOpen]);
                Assert.IsFalse(states[MushTownGame.QuestGroupStateKey(1)]);
                Assert.IsFalse(states[MushTownGame.StateQuestHelperListOpen]);
            }

            using (var reloaded = MakeGame(dir))
            {
                reloaded.ApplySavedPanelStatesAndPositions();

                var chat = (ChatWindow)Win(reloaded, HotkeyAction.Chat);
                var mini = (MinimapWindow)Win(reloaded, HotkeyAction.Minimap);
                var equip = (EquipWindow)Win(reloaded, HotkeyAction.Equip);
                var miniState = Field<MinimapState>(mini, "_state");

                Assert.IsTrue(Field<bool>(chat, "_minimised"));
                Assert.IsTrue(TestGame.Get<bool>(reloaded, "_invWide"));
                Assert.IsTrue(miniState.Big);
                Assert.IsTrue(miniState.NpcList);
                Assert.IsTrue(miniState.Filter);
                Assert.IsTrue(equip.TotemShown);
                Assert.IsFalse(TestGame.Get<bool[]>(reloaded, "_questGroupOpen")[1]);
                Assert.IsTrue(TestGame.Get<bool[]>(reloaded, "_questGroupOpen")[0]);
                Assert.IsFalse(TestGame.Get<bool>(reloaded, "_qhListOpen"));

                // InvPlaceFirst must not overwrite restored _invWide when Inventory position wasn't saved.
                TestGame.Call(reloaded, "InvPlaceFirst");
                Assert.IsTrue(TestGame.Get<bool>(reloaded, "_invWide"));
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void OffScreenSavedPositionsClampToVisibleBounds()
    {
        string dir = TempDir();
        try
        {
            string[] keys =
            {
                "Inventory", "Stat", "Skill", "Quest", "Settings", "Shop", "QuestHelper",
                "Chat", "Minimap", "WorldMap", "Equip", "PartyHp"
            };

            foreach (var (x, y) in new[] { (-9999, -9999), (9999, 9999) })
            {
                GameSettings.Save(SettingsPath(dir), s =>
                {
                    s.PanelPositions = keys.ToDictionary(k => k, _ => new[] { x, y });
                });

                using var game = MakeGame(dir);
                var minimapWin = (MinimapWindow)Win(game, HotkeyAction.Minimap);
                // Unmeasured minimap (menu/chars screen) must preserve X=0 instead of clamping against width 0.
                Assert.AreEqual(new Point(0, 0), TestGame.Call(minimapWin, "ClampToCurrentMap", new Point(0, 0)));
                // Provide a measured box to verify off-screen clamping once map size is known.
                typeof(MinimapWindow).GetField("_box", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .SetValue(minimapWin, new Rectangle(0, 0, 185, 90));
                game.ApplySavedPanelStatesAndPositions();

                var inv = TestGame.Get<Point>(game, "_invPos");
                var skill = TestGame.Get<Point>(game, "_skillPos");
                var settings = TestGame.Get<Point>(game, "_settingsPos");
                var qh = TestGame.Get<Point>(game, "_qhPos");
                var chat = Win(game, HotkeyAction.Chat);
                var mini = Win(game, HotkeyAction.Minimap);
                var wm = Win(game, HotkeyAction.WorldMap);
                var equip = Win(game, HotkeyAction.Equip);
                var partyHp = Win(game, HotkeyAction.PartyHp);

                Assert.IsTrue(inv.X is >= -162 and <= 1286 && inv.Y is >= 0 and <= 768 - 593, $"inv={inv}");
                Assert.IsTrue(skill.X is >= -238 and <= 1286 && skill.Y is >= 0 and <= 768 - 361, $"skill={skill}");
                Assert.IsTrue(settings.X is >= -450 and <= 1286 && settings.Y is >= 0 and <= 768 - 344, $"settings={settings}");
                Assert.IsTrue(qh.X is >= -142 and <= 1286 && qh.Y is >= 0 and <= 768 - 28, $"qh={qh}");
                Assert.IsTrue(chat.Pos.X >= -chat.Rect().Width + 80 && chat.Pos.X <= 1286 && chat.Pos.Y >= 0 && chat.Pos.Y <= 768 - chat.Rect().Bottom, $"chat={chat.Pos}");
                Assert.IsTrue(mini.Pos.X >= -mini.Rect().Width + 80 && mini.Pos.X <= 1286 && mini.Pos.Y >= 0 && mini.Pos.Y <= 768 - mini.Rect().Bottom, $"mini={mini.Pos}");
                Assert.IsTrue(wm.Pos.X >= -wm.Rect().Width + 80 && wm.Pos.X <= 1286 - (wm.Rect().Width - 1) && wm.Pos.Y >= 0 && wm.Pos.Y <= 768 - wm.Rect().Bottom, $"wm={wm.Pos}");
                Assert.IsTrue(equip.Pos.X >= -equip.Rect().Width + 80 && equip.Pos.X <= 1286 && equip.Pos.Y >= 0 && equip.Pos.Y <= 768 - equip.Rect().Bottom, $"equip={equip.Pos}");
                Assert.IsTrue(partyHp.Pos.X >= 0 && partyHp.Pos.X <= 1366 - partyHp.Rect().Width && partyHp.Pos.Y >= 0 && partyHp.Pos.Y <= 768 - partyHp.Rect().Bottom, $"partyHp={partyHp.Pos}");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void ApplyLayoutKeepsSavedPositionsAndStatesWithoutWritingFile()
    {
        string dir = TempDir();
        try
        {
            string path = SettingsPath(dir);
            GameSettings.Save(path, s =>
            {
                s.PanelPositions = new Dictionary<string, int[]>
                {
                    ["Inventory"] = new[] { 150, 90 },
                    ["Equip"] = new[] { 420, 140 },
                    ["Skill"] = new[] { 220, 80 },
                };
                s.PanelStates = new Dictionary<string, bool>
                {
                    [MushTownGame.StateChatMinimised] = true,
                    [MushTownGame.StateInventoryWide] = true,
                };
            });
            string originalJson = File.ReadAllText(path);

            using var game = MakeGame(dir);
            game.ApplySavedPanelStatesAndPositions();
            TestGame.Call(game, "ApplyLayout");

            Assert.AreEqual(new Point(150, 90), TestGame.Get<Point>(game, "_invPos"));
            Assert.IsTrue(TestGame.Get<bool>(game, "_invPlaced"));
            Assert.IsTrue(TestGame.Get<bool>(game, "_invWide"));
            Assert.AreEqual(new Point(420, 140), Win(game, HotkeyAction.Equip).Pos);
            Assert.IsTrue(Field<bool>(Win(game, HotkeyAction.Chat), "_minimised"));
            // Unsaved Stat stays at layout default (placed=false).
            Assert.IsFalse(TestGame.Get<bool>(game, "_statPlaced"));
            // Unsaved MacroList follows restored Skill spot.
            var expectedMacro = Win(game, HotkeyAction.MacroList).LayoutPos();
            Assert.AreEqual(expectedMacro, Win(game, HotkeyAction.MacroList).Pos);
            Assert.AreEqual(originalJson, File.ReadAllText(path), "ApplyLayout must not overwrite settings.json");
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void ToCharsPreservesShopQuestAndQuestHelperState()
    {
        string dir = TempDir();
        try
        {
            string path = SettingsPath(dir);
            GameSettings.Save(path, s =>
            {
                s.PanelPositions = new Dictionary<string, int[]>
                {
                    ["Shop"] = new[] { 180, 60 },
                    ["Quest"] = new[] { 210, 70 },
                    ["QuestHelper"] = new[] { 950, 120 },
                };
                s.PanelStates = new Dictionary<string, bool>
                {
                    [MushTownGame.StateQuestHelperListOpen] = false,
                    [MushTownGame.QuestGroupStateKey(0)] = false,
                };
            });

            using var game = MakeGame(dir);
            TestGame.Get<CharaSession>(game, "_session").Save = new SaveData();
            game.ApplySavedPanelStatesAndPositions();

            try { TestGame.Call(game, "ToChars"); }
            catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is NullReferenceException or InvalidOperationException)
            {
                // Headless game has no GraphicsDevice for BuildCharsScene; panel fields are updated before scene build.
            }

            Assert.AreEqual(new Point(180, 60), TestGame.Get<Point>(game, "_shopPos"));
            Assert.IsTrue(TestGame.Get<bool>(game, "_shopPlaced"));
            Assert.AreEqual(new Point(210, 70), TestGame.Get<Point>(game, "_questPos"));
            Assert.IsTrue(TestGame.Get<bool>(game, "_questDragged"));
            Assert.AreEqual(new Point(950, 120), TestGame.Get<Point>(game, "_qhPos"));
            Assert.IsFalse(TestGame.Get<bool>(game, "_qhListOpen"));
            Assert.IsFalse(TestGame.Get<bool[]>(game, "_questGroupOpen")[0]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void ShotModeIgnoresAndNeverWritesPanelPositionsOrStates()
    {
        string dir = TempDir();
        try
        {
            string path = SettingsPath(dir);
            GameSettings.Save(path, s =>
            {
                s.PanelPositions = new Dictionary<string, int[]>
                {
                    ["Equip"] = new[] { 111, 222 },
                    ["Inventory"] = new[] { 33, 44 },
                };
                s.PanelStates = new Dictionary<string, bool>
                {
                    [MushTownGame.StateChatMinimised] = false,
                    [MushTownGame.StateInventoryWide] = true,
                };
            });
            string originalJson = File.ReadAllText(path);

            using var shotGame = MakeGame(dir, new ShotOptions { Path = "panel-shot.png" });
            var equip = Win(shotGame, HotkeyAction.Equip);
            var chat = (ChatWindow)Win(shotGame, HotkeyAction.Chat);
            var defaultEquip = equip.Pos;

            shotGame.ApplySavedPanelStatesAndPositions();
            Assert.AreEqual(defaultEquip, equip.Pos);
            Assert.IsFalse(TestGame.Get<bool>(shotGame, "_invPlaced"));
            Assert.IsTrue(Field<bool>(chat, "_minimised"), "shot mode keeps chat default minimised instead of applying saved false");
            Assert.IsFalse(TestGame.Get<bool>(shotGame, "_invWide"));

            // Attempting to drag/save in shot mode must not modify settings.json.
            shotGame.SavePanelPosition("Equip", new Point(555, 666));
            shotGame.SavePanelState(MushTownGame.StateChatMinimised, false);
            equip.Show = true;
            equip.Drag = new Point(0, 0);
            TestGame.Call(shotGame, "DragWindows", true, 500, 300);
            TestGame.Call(shotGame, "DragWindows", false, 500, 300);
            TestGame.Call(chat, "Minimise");

            Assert.AreEqual(originalJson, File.ReadAllText(path), "--shot mode must never write PanelPositions/PanelStates");
        }
        finally { Directory.Delete(dir, true); }
    }
}
