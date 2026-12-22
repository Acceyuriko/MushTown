using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The order inside one --shot fly step (GameShot.RunShotFly): a ball that arrives and a death that ends in the same step.
// Flame Haze's landing looks its mob up in the view dictionary, so the landing must be made before the sweep drops the corpse;
// the other way round the bursts would never show on the one frame where the two meet (T-20261218135137, review M2).
// This pins only the shot mirror's own order — it does not prove the live game's step order (T-20261221233534).
[TestClass]
public class ShotFlyOrderTests
{
    private static WzArt Art(int frames = 1) => new()
    {
        Frames = Enumerable.Range(0, frames).Select(i => $"f{i}").ToList(),
        Origins = Enumerable.Range(0, frames).Select(_ => new[] { 0, 0 }).ToArray(),
        Delays = Enumerable.Repeat(100, frames).ToArray(),
    };

    // The landing needs the ball art and the four burst groups.
    private static void AddFlameHaze(Dictionary<int, WzSkillData> skills)
    {
        var haze = new WzSkillData { SkillId = WzSkillData.FlameHaze };
        haze.Art["ball"] = Art(frames: 2);
        haze.BallFrames = haze.Art["ball"].Frames;
        for (int g = 0; g < WzSkillData.FlameHazeGroups; g++) haze.Art[$"special{g}"] = Art();
        skills[WzSkillData.FlameHaze] = haze;
    }

    // The idle body the landing measures (origin y 100) and a one-frame death that the 16 ms step below ends.
    private static MobData Mob() => new()
    {
        MobId = 1,
        Actions =
        {
            new MobAction { Name = "stand", Frames = { new MobFrame { Image = "mob/test.png", Delay = 180, OriginY = 100 } } },
            new MobAction { Name = "die1", Frames = { new MobFrame { Image = "mob/test.png", Delay = 16, OriginY = 100 } } },
        },
    };

    // There is no graphics device: an uninitialized Texture2D stands in for the mob picture, its size written by hand (as LentoShopTests does).
    private static Texture2D Texture()
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        typeof(Texture2D).GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, 32);
        return texture;
    }

    [TestMethod]
    public void RunShotFly_ABallArrivingAsADeathEnds_LandsTheHazeBeforeTheCorpseIsDropped()
    {
        using var game = TestGame.Loaded("shot-fly-order.jpg", new CharaSlot { Level = 10 });
        // The fly step ticks the local world; an empty one is enough here.
        TestGame.Get<MapSession>(game, "_mapSession").StartLocal(TestGame.Get<string>(game, "_assetsDir"), WorldRates.Default);
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var world = TestGame.Get<GameObject>(game, "_world");
        AddFlameHaze(TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills"));
        fx.Textures["mob/test.png"] = Texture();

        const int uid = 7;
        var mobObject = new GameObject();
        var mob = mobObject.Add(new MobArt { Mob = 1, Data = Mob(), X = 160, Y = 0, MaxHp = 1 });
        mob.SetAction("die1");
        mobs[uid] = mob;
        world.AddChild(mobObject);

        var ball = fx.SpawnBall(WzSkillData.FlameHaze, 0, 0, 160, 0, 0);
        TreeUpdate.UpdateObject(ball.Owner, (ball.Flight!.DurationMs - 1) / 1000f); // the step below is the one that arrives
        Assert.IsFalse(ball.Flight.Arrived);
        Assert.IsFalse(mob.Owner.Dead);

        TestGame.Call(game, "RunShotFly", 16, true);

        Assert.IsTrue(ball.Owner.Dead); // arrived this step, then swept
        Assert.IsFalse(mobs.ContainsKey(uid)); // the finished death was dropped
        Assert.AreEqual(1, fx.Haze.Count); // and the landing still found the mob for its bursts
    }
}
