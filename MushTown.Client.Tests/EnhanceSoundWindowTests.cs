using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The enhancement window's show sounds (T-20261207174531): clicking Enhance plays the try (the charge) and then each result layer's
// sound, and a full-screen attempt (a success or destroy that reaches fullFromStars) plays no window-in sound here.
// The player is faked: the test takes the cues the window built and ticks a fake Action<string> over the whole show.
[TestClass]
public class EnhanceSoundWindowTests
{
    private const int Glove = 1082609;

    private static object? Call(EnhanceWindow w, string method, params object[] args) =>
        typeof(EnhanceWindow).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, args);

    private static T Get<T>(EnhanceWindow w, string field) =>
        (T)typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;

    private static void SetField(object o, Type type, string name, object? value) =>
        type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(int stars)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = stars };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("enhance-sound.png", chara);
        try
        {
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            window.SelectPiece(piece.Uid);
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
    }

    // Click Enhance with a fixed roll and run the fake player over the whole show.
    private static List<string> Played(EnhanceWindow window, double roll)
    {
        Call(window, "Attempt", roll);
        var play = Get<EnhanceFxPlay>(window, "_play");
        var played = new List<string>();
        new EnhanceSfx(play.Cues).Tick(1_000_000f, played.Add);
        return played;
    }

    [TestMethod]
    public void SuccessAt16_PlaysTryItemBannerAndBurst()
    {
        var (game, window, _, _) = Setup(16);
        using (game)
        {
            var played = Played(window, 0.0); // 16 stars = band 2 = Level 3
            Assert.AreEqual(0, Get<EnhanceFxPlay>(window, "_play").Cues[0].Ms, "the try is at the click");
            Assert.IsTrue(played.Contains("ench_sf_try_3"), "the try (charge)");
            Assert.IsTrue(played.Contains("ench_sf_succ_item_3"), "the item light");
            Assert.IsTrue(played.Contains("ench_sf_succ_text_3"), "the banner word");
            Assert.IsTrue(played.Contains("ench_sf_succ_sum_3"), "the star-strip burst");
        }
    }

    [TestMethod]
    public void FailAndDestroyAt16_PlayTheirOwnSounds()
    {
        var (game, window, _, _) = Setup(16);
        using (game)
        {
            var fail = Played(window, 0.5);
            Assert.IsTrue(fail.Contains("ench_sf_try_3"));
            Assert.IsTrue(fail.Contains("ench_sf_fail_item"));
            Assert.IsTrue(fail.Contains("ench_sf_fail_text"));
            Assert.IsFalse(fail.Contains("ench_sf_succ_sum_3"), "fail has no burst");
        }
        var (game2, window2, _, _) = Setup(16);
        using (game2)
        {
            var destroy = Played(window2, 0.999);
            Assert.IsTrue(destroy.Contains("ench_sf_dest_item"));
            Assert.IsTrue(destroy.Contains("ench_sf_dest_text"));
        }
    }

    // Safeguard on and the roll would destroy: the window plays the protected pair, not destroy.
    [TestMethod]
    public void SafeguardedDestroyAt16_PlaysProtected()
    {
        var (game, window, _, _) = Setup(16);
        using (game)
        {
            SetField(window, typeof(EnhanceWindow), "_safeguard", true);
            var played = Played(window, 0.999);
            Assert.IsTrue(played.Contains("ench_sf_prot_item"));
            Assert.IsTrue(played.Contains("ench_sf_prot_text"));
            Assert.IsFalse(played.Contains("ench_sf_dest_item"));
            Assert.IsFalse(played.Contains("ench_sf_dest_text"));
        }
    }

    // A success or destroy that reaches 20 stars plays the full-screen show: the window builds no window show, so no window-in
    // sound (T-20261207174532 owns the full-screen sound). Both results are checked.
    [TestMethod]
    public void FullScreenAt19_PlaysNoWindowSound()
    {
        foreach ((string action, double roll) in new[] { ("success", 0.0), ("destroy", 0.999) })
        {
            var (game, window, _, _) = Setup(19);
            using (game)
            {
                Call(window, "Attempt", roll);
                var play = Get<EnhanceFxPlay>(window, "_play");
                Assert.IsNull(play.Show, action + ": the full-screen show runs over the window");
                Assert.AreEqual(0, play.Cues.Count, action + ": no window-in sound on the full-screen path");
            }
        }
    }

    // The show layer plays the cues on its own clock (HudEnhanceFx.EnhanceFxLayer.Update: _sfx.Tick(_play.Ms, _playSfx)): each
    // Update advances the show and fires the cues it reaches. A success at 16 stars: the try and the item light at once, the banner
    // at its start, the star-strip burst after it.
    [TestMethod]
    public void LayerUpdate_FiresTheCuesOnTheShowClock()
    {
        var (game, window, _, _) = Setup(16);
        using (game)
        {
            Call(window, "Attempt", 0.0);
            var play = Get<EnhanceFxPlay>(window, "_play");
            var played = new List<string>();
            var done = false;
            var layer = new EnhanceFxLayer(play, (0, 0), (0, 0), (0, 0), played.Add, () => done = true);

            layer.Update(0f);
            Assert.IsTrue(played.Contains("ench_sf_try_3"), "the first frame plays the try (the charge)");
            Assert.IsTrue(played.Contains("ench_sf_succ_item_3"), "the item light plays at once");
            Assert.IsFalse(played.Contains("ench_sf_succ_text_3"), "the banner waits for its start");

            layer.Update(play.Show!.Text.StartMs / 1000f);
            Assert.IsTrue(played.Contains("ench_sf_succ_text_3"), "the banner plays at its start");

            layer.Update((play.Show.Summary.StartMs - play.Show.Text.StartMs) / 1000f);
            Assert.IsTrue(played.Contains("ench_sf_succ_sum_3"), "the star-strip burst plays at its start");

            Assert.AreEqual(played.Count, played.Distinct().Count(), "every sound plays only once");
            Assert.IsFalse(done, "the show is still running");
        }
    }

    // A window rebuild (a resize or a Debug layout hot reload turns the window Dirty) makes a new EnhanceFxLayer on the same _play.
    // The Sfx cursor lives on the play, so the new layer does not replay the cues the old one already passed.
    [TestMethod]
    public void RebuiltLayer_DoesNotReplayEarlierCues()
    {
        var (game, window, _, _) = Setup(16);
        using (game)
        {
            Call(window, "Attempt", 0.0);
            var play = Get<EnhanceFxPlay>(window, "_play");
            var played = new List<string>();
            var first = new EnhanceFxLayer(play, (0, 0), (0, 0), (0, 0), played.Add, () => { });

            first.Update(0f); // the try and the item light
            Assert.AreEqual(2, played.Count, "the try and the item light play once");

            // Rebuild the layer on the same play, as the window does when it turns Dirty mid-show.
            var second = new EnhanceFxLayer(play, (0, 0), (0, 0), (0, 0), played.Add, () => { });
            second.Update(0f); // the new layer steps from the play's own clock: the cursor stays, so nothing replays
            Assert.AreEqual(2, played.Count, "the rebuilt layer does not replay the try and the item light");

            second.Update((play.Show!.Text.StartMs - play.Ms) / 1000f);
            Assert.IsTrue(played.Contains("ench_sf_succ_text_3"), "the banner still plays at its start");
            Assert.AreEqual(played.Count, played.Distinct().Count(), "every sound plays only once");
        }
    }
}
