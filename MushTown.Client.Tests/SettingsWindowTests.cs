using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class SettingsWindowTests
{
    private const string RatesSaveNote = "Rates save now. Cancel only restores sound.";

    [TestMethod]
    public void PagesSwitchInPlaceAndCancelRestoresOnlySound()
    {
        string path = Path.GetTempFileName();
        try
        {
            using var game = Setup(path);
            var frame = Frame(game);
            var confirm = Button(game, "Confirm");
            var cancel = Button(game, "Cancel");
            var root = Screen(Host(game));
            var footer = Screen(confirm);
            var soundTab = Screen(Button(game, "Sound"));
            var ratesTab = Screen(Button(game, "World Rates"));
            Assert.AreEqual(soundTab, Screen(TestGame.Get<GameObject>(game, "_settingsSelection")));
            CollectionAssert.AreEqual(new[] { "Volume", "BGM", "Normal SFX", "Skill SFX" }, PageLabels(game));
            CollectionAssert.AreEqual(new[] { "80%", "80%", "80%" }, PageValues(game), "skill sounds are on by default");

            Adjust(game, 0, high: false);
            Adjust(game, 1, high: true);
            Adjust(game, 2, high: false);
            CollectionAssert.AreEqual(new[] { "0%", "100%", "0%" }, PageValues(game));
            Click(game, "World Rates");
            CollectionAssert.Contains(PageLabels(game), "Meso");
            CollectionAssert.Contains(PageLabels(game), "EXP");
            CollectionAssert.Contains(PageLabels(game), "Drop");
            CollectionAssert.DoesNotContain(PageLabels(game), "BGM");
            CollectionAssert.AreEqual(new[] { "5×–100×", RatesSaveNote, "10×", "10×", "10×" }, PageValues(game));
            Assert.AreEqual(ratesTab, Screen(TestGame.Get<GameObject>(game, "_settingsSelection")));
            Assert.AreSame(frame, Frame(game));
            Assert.AreSame(confirm, Button(game, "Confirm"));
            Assert.AreSame(cancel, Button(game, "Cancel"));
            Assert.AreEqual(root, Screen(Host(game)));
            Assert.AreEqual(footer, Screen(confirm));

            Adjust(game, 0, high: true);
            Click(game, "Sound");
            CollectionAssert.AreEqual(new[] { "0%", "100%", "0%" }, PageValues(game));
            Click(game, "World Rates");
            CollectionAssert.AreEqual(new[] { "5×–100×", RatesSaveNote, "100×", "10×", "10×" }, PageValues(game));
            Click(game, "Cancel");
            Assert.IsFalse(Host(game).Enabled);
            var saved = GameSettings.Load(path);
            Assert.AreEqual(80, saved.Bgm);
            Assert.AreEqual(80, saved.Sfx);
            Assert.AreEqual(80, saved.SkillSfx);
            Assert.AreEqual(new WorldRates(100, 10, 10), saved.Rates);

            game.OpenSettings();
            Sync(game);
            CollectionAssert.AreEqual(new[] { "80%", "80%", "80%" }, PageValues(game));
            Assert.AreEqual(soundTab, Screen(TestGame.Get<GameObject>(game, "_settingsSelection")));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void TitleDragMovesTheSlidersAndFooter_ConfirmAndCloseKeepSound()
    {
        string path = Path.GetTempFileName();
        try
        {
            using var game = Setup(path);
            var before = Screen(Host(game));
            var oldTrack = Screen(Tracks(game)[0]);
            var oldConfirm = Screen(Button(game, "Confirm"));
            var title = Screen(Button(game, "Settings")).Center;
            SceneOf(game).Click(title.X, title.Y);
            var delta = new Point(-105, -70);
            TestGame.Call(game, "UpdateSettingsDrag", true, title.X + delta.X, title.Y + delta.Y);
            Sync(game);
            TestGame.Call(game, "UpdateSettingsDrag", false, title.X + delta.X, title.Y + delta.Y);
            Assert.AreEqual(before.Location + delta, Screen(Host(game)).Location);
            Assert.AreEqual(oldTrack.Location + delta, Screen(Tracks(game)[0]).Location);
            Assert.AreEqual(oldConfirm.Location + delta, Screen(Button(game, "Confirm")).Location);

            Adjust(game, 0, high: true);
            Click(game, "Confirm");
            Assert.IsFalse(Host(game).Enabled);
            Assert.AreEqual(100, GameSettings.Load(path).Bgm);
            game.OpenSettings();
            Sync(game);
            CollectionAssert.AreEqual(new[] { "100%", "80%", "80%" }, PageValues(game));

            Adjust(game, 0, high: false);
            TestGame.Call(game, "CloseEscLayer");
            Sync(game);
            Assert.IsFalse(Host(game).Enabled);
            Assert.AreEqual(0, GameSettings.Load(path).Bgm);
            game.OpenSettings();
            Sync(game);
            Adjust(game, 1, high: false);
            Click(game, "×");
            Assert.IsFalse(Host(game).Enabled);
            Assert.AreEqual(0, GameSettings.Load(path).Sfx);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void LayoutRebuildDropsTheSoundDragWithoutSavingIt()
    {
        string path = Path.GetTempFileName();
        try
        {
            GameSettings.Save(path, settings => settings.Bgm = 80);
            using var game = Setup(path);
            var frame = Frame(game);
            var track = Screen(Tracks(game)[0]);
            SceneOf(game).Click(track.Right - 1, track.Center.Y);
            CollectionAssert.AreEqual(new[] { "100%", "80%", "80%" }, PageValues(game));
            Assert.AreEqual(80, GameSettings.Load(path).Bgm);

            TestGame.Call(game, "ApplyLayout");
            Sync(game);
            Assert.AreNotSame(frame, Frame(game));
            var rebuiltTrack = Screen(Tracks(game)[0]);
            TestGame.Call(game, "UpdateSettingsDrag", false, rebuiltTrack.Left, rebuiltTrack.Center.Y);
            CollectionAssert.AreEqual(new[] { "100%", "80%", "80%" }, PageValues(game));
            Assert.AreEqual(80, GameSettings.Load(path).Bgm);

            SceneOf(game).Click(rebuiltTrack.Left, rebuiltTrack.Center.Y);
            Assert.AreEqual(80, GameSettings.Load(path).Bgm);
            Click(game, "World Rates");
            Assert.AreEqual(0, GameSettings.Load(path).Bgm);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void SkillSfxSliderAtZero_IsSavedAndStillOffAfterARestart()
    {
        string path = Path.GetTempFileName();
        try
        {
            using (var game = Setup(path))
            {
                Adjust(game, 2, high: false);
                Click(game, "Confirm");
            }
            var saved = GameSettings.Load(path);
            Assert.AreEqual((80, 80, 0), (saved.Bgm, saved.Sfx, saved.SkillSfx));
            using var restarted = Setup(path);
            CollectionAssert.AreEqual(new[] { "80%", "80%", "0%" }, PageValues(restarted));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void BothKeyBindingsEntrancesOpenTheSameWindow()
    {
        using var game = Setup();
        var keys = UiWindow.List.OfType<KeyConfigWindow>().Single();
        Click(game, "Key Bindings");
        Assert.IsTrue(keys.Show);
        TestGame.Call(game, "CloseEscLayer");
        Sync(game);
        Assert.IsFalse(keys.Show);
        Assert.IsTrue(Host(game).Enabled, "Esc closes the key window first");

        var menu = TestGame.Get<MenuWindow>(game, "_menuWindow");
        menu.Show = true;
        menu.MoveCursor(4, 100); // the existing Key Bindings button at the bottom of column five
        Assert.IsTrue(menu.OpenFocused());
        Assert.IsTrue(keys.Show);
        Assert.IsFalse(menu.Show);
    }

    private static MushTownGame Setup(string? path = null)
    {
        var game = TestGame.Loaded("settings-window.png", new CharaSlot());
        if (path != null)
        {
            TestGame.Get<CharaSession>(game, "_session").SettingsPath = path;
            TestGame.Call(game, "LoadSettings");
        }
        SceneOf(game).Add(Host(game));
        game.OpenSettings();
        Sync(game);
        return game;
    }

    private static void Sync(MushTownGame game)
    {
        TestGame.Call(game, "SyncSettings");
        SceneOf(game).Layout();
    }

    private static Scene SceneOf(MushTownGame game) => TestGame.Get<Scene>(game, "_uiScene");
    private static GameObject Host(MushTownGame game) => TestGame.Get<GameObject>(game, "_settingsHost");
    private static GameObject Frame(MushTownGame game) => Host(game).Children.Single();
    private static GameObject Card(MushTownGame game) => TestGame.Get<GameObject>(game, "_settingsContent").Children.Single();
    private static Rectangle Screen(GameObject node) => node.Get<Rect>()!.Screen;
    private static GameObject[] Tracks(MushTownGame game) => Card(game).Children.Where(o => o.Get<Slider>() != null).ToArray();

    private static string Caption(Label label) =>
        (string)typeof(Label).GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(label)!;

    private static string[] PageLabels(MushTownGame game) => Card(game).Components.OfType<Label>().Select(Caption).ToArray();

    private static string[] PageValues(MushTownGame game)
    {
        var row = typeof(LiveTint).GetField("_row", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return Card(game).Components.OfType<LiveTint>().Select(label => ((Func<(string Text, Color Ink)>)row.GetValue(label)!)().Text).ToArray();
    }

    // The text a button carries: a centred Text (tabs, footer) or a baked Label (title, close).
    private static string? TextOf(GameObject o) =>
        o.Get<Text>() is { } text ? text.Value() : o.Get<Label>() is { } label ? Caption(label) : null;

    private static GameObject Button(MushTownGame game, string label) =>
        Frame(game).Children.Single(o => o.Get<Button>() != null && TextOf(o) == label);

    private static void Click(MushTownGame game, string label)
    {
        var point = Screen(Button(game, label)).Center;
        SceneOf(game).Click(point.X, point.Y);
        Sync(game);
    }

    private static void Adjust(MushTownGame game, int row, bool high)
    {
        var track = Screen(Tracks(game)[row]);
        SceneOf(game).Click(track.Center.X, track.Center.Y);
        int x = high ? track.Right - 1 : track.Left;
        TestGame.Call(game, "UpdateSettingsDrag", true, x, track.Center.Y);
        TestGame.Call(game, "UpdateSettingsDrag", false, x, track.Center.Y);
    }
}
