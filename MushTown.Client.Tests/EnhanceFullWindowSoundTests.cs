using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The enhancement window starts and ends the full-screen show's sound player with the show (T-20261207174532); the enhance sounds never
// touch the map BGM (the user decided both play), and no full-screen loop is held before a show runs.
[TestClass]
public class EnhanceFullWindowSoundTests
{
    private const int Glove = 1082609;

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private static T Get<T>(object o, string field) =>
        (T)o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    private static (MushTownGame Game, EnhanceWindow Window) Setup(int stars)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = stars };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("enhance-full-sound.png", chara);
        try
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); !File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfull", "fx.json")); d = d.Parent!)
                if (d.Parent == null) Assert.Inconclusive("no exported assets/ui/enchfull/fx.json above the test output (run: dotnet run --project MushTown.Exporter -- panel enhance)");
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            window.SelectPiece(piece.Uid);
            return (game, window);
        }
        catch { game.Dispose(); throw; }
    }

    private static GameObject FullHost(MushTownGame game) => TestGame.Get<GameObject>(game, "_fullHost");
    private static void FinishStage(MushTownGame game, EnhanceWindow window)
    {
        var show = Get<EnhanceFullLayer>(window, "_fullLayer").Show;
        float seconds = (show.Set.LengthMs(show.FirstStage) + show.Set.LengthMs("loop") + 1) / 1000f;
        TreeUpdate.UpdateObject(FullHost(game), seconds);
        window.FinishFullStage();
    }

    [TestMethod]
    public void FullShow_CreatesTheSoundPlayer_AndDropsItOnClose()
    {
        var (game, window) = Setup(19);
        using (game)
        {
            Assert.IsNull(Get<EnhanceFullSfx?>(window, "_fullSfx"), "no show yet: no sound player");

            Call(window, "Attempt", 0.0); // 19 -> 20 is a full-screen success
            Assert.IsNotNull(Get<EnhanceFullSfx?>(window, "_fullSfx"), "the full-screen show started its sound player");

            FinishStage(game, window); // the sound player switches to the result pair
            Assert.IsNotNull(Get<EnhanceFullSfx?>(window, "_fullSfx"), "still playing the result");

            FinishStage(game, window); // closes automatically
            Assert.IsNull(Get<EnhanceFullSfx?>(window, "_fullSfx"), "the sound player is dropped when the show ends");
        }
    }

    // The enhance sounds must not pause or lower the map BGM: nothing they do touches the BgmPlayer (the volume stays where it was).
    [TestMethod]
    public void EnhanceSounds_DoNotTouchTheMapBgm()
    {
        var (game, window) = Setup(19);
        using (game)
        {
            var bgm = TestGame.Get<BgmPlayer>(game, "_bgm");
            bgm.Volume = 42;

            game.PlayEnhanceSfx("ench_fs_wait_start");
            game.PlayEnhanceLoop("ench_fs_wait_loop_0");
            game.StopEnhanceLoops();

            Assert.AreEqual(42, bgm.Volume, "the BGM volume is untouched");
        }
    }
}
