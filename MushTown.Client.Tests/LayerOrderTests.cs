using System.Collections;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The world draw order (user 2026-12-24), top to bottom: drops > the mobs' skill effects > the players' skill effects > the small mobs > the Zakum body
// and arms > the characters; names over all of them. The scene is drawn into the game's own render target and read back; the pictures that stand for a
// layer are one-colour textures.
[TestClass]
public class LayerOrderTests
{
    private static readonly Color Skill = new(255, 0, 0), MobSkill = new(0, 255, 0), SmallMob = new(0, 0, 255);

    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    [TestMethod]
    public void Scene_DrawsTheLayersInOrder()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        for (; !File.Exists(Path.Combine(root.FullName, "assets", "mob", "8800117.json")); root = root.Parent!)
            if (root.Parent == null) Assert.Inconclusive("no exported assets above the test output");
        UiWindow.List.Clear();
        var data = Directory.CreateTempSubdirectory("mt-layers-"); // not the player's settings: they fade his own effects
        try
        {
            using var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data.FullName, quiet: true);
            TestGame.EmptyInput(game);
            game.RunOneFrame();
            var save = new SaveData();
            save.Slots[0] = new CharaSlot { Name = "hero" };
            TestGame.Get<CharaSession>(game, "_session").Save = save;
            TestGame.Get<CharaSession>(game, "_session").Slot = 0;
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", 280030000);

            var camera = TestGame.Get<CameraComp>(game, "_camera");
            camera.X = -683;
            camera.Y = -500;
            var mover = TestGame.Get<PlayerMover>(game, "_mover");
            var resources = Field(game, "_resources");
            var textures = (TextureCache)resources.GetType().GetProperty("Textures", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)!.GetValue(resources)!;
            void Solid(string name, int w, int h, Color color)
            {
                var tex = new Texture2D(game.GraphicsDevice, w, h);
                tex.SetData(Enumerable.Repeat(color, w * h).ToArray());
                textures[name] = tex;
            }
            // the game streams its pictures in; here every one is read when it is first drawn, so the first frame is complete
            typeof(TextureCache).GetField("_loadOnRead", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(textures, (Func<string, Texture2D>)(name =>
            {
                using var stream = File.OpenRead(Path.Combine(root.FullName, "assets", name));
                return Texture2D.FromStream(game.GraphicsDevice, stream);
            }));
            var scene = (RenderTarget2D)Field(Field(game, "_presenter"), "Scene");
            Color[] Render()
            {
                game.GraphicsDevice.SetRenderTarget(scene);
                TestGame.Call(game, "DrawScene");
                game.GraphicsDevice.SetRenderTarget(null);
                var pixels = new Color[scene.Width * scene.Height];
                scene.GetData(pixels);
                return pixels;
            }

            var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
            var effects = TestGame.Get<object>(game, "_effects");
            var fx = (IList)Field(effects, "_fx");
            var warnings = (IList)Field(game, "_areaWarnings");
            MobArt Spawn(int uid, int mob, float x)
            {
                TestGame.Call(game, "ApplySpawn", uid, mob, x, 86f, 100L, 100L);
                mobs[uid].Update(1f); // faded in
                return mobs[uid];
            }
            static int Differ(Color[] a, Color[] b) => a.Zip(b).Count(p => p.First != p.Second);
            const int CharAway = 5000;
            const int SmallMobArea = 200 * 200, MobSkillArea = 300 * 300;
            Solid("layer-skill", scene.Width, scene.Height, Skill);
            var cover = new SkillFx { Frames = ["layer-skill"], X = camera.X + scene.Width / 2, Y = camera.Y + scene.Height / 2, Actor = 5 };
            Solid("layer-mob-skill", 300, 300, MobSkill);
            var warning = new AreaWarningArt { Frames = [new MobFrame { Image = "layer-mob-skill", OriginX = 150, OriginY = 250 }], X = 0, Y = 86 };

            // the character is under the Zakum body: where the body is solid, adding him changes nothing
            (mover.X, mover.Y) = (CharAway, 86);
            var empty = Render();
            fx.Add(cover);
            var coveredEmpty = Render(); // red, and the map's name tags over it
            fx.Remove(cover);
            mover.X = 0;
            int alone = Differ(empty, Render()); // the character and his name
            Spawn(1, 8800102, 0);
            mover.X = CharAway;
            var body = Render();
            mover.X = 0;
            int behind = Differ(body, Render()); // what of him shows with the body over him: his name, on top of everything
            Assert.IsTrue(behind < alone * 3 / 4, $"the body covers the character: {behind} of {alone} pixels show");

            // a small mob is over the body and over the character
            var small = Spawn(4, 100000, 0);
            foreach (var frame in small.Frames)
            {
                (frame.OriginX, frame.OriginY) = (100, 150);
                Solid(frame.Image, 200, 200, SmallMob);
            }
            // where the character stands: the strip of his body over his feet
            bool Body(Color[] pixels, int x, Color color) =>
                Enumerable.Range(86 - 60, 55).All(y => Enumerable.Range(x - 10, 20).All(px => pixels[(y - camera.Y) * scene.Width + px - camera.X] == color));
            mover.X = CharAway;
            Assert.AreEqual(SmallMobArea, Render().Count(p => p == SmallMob), "a small mob is over the body");
            mover.X = 0;
            var under = Render();
            Assert.IsTrue(Body(under, 0, SmallMob), "a small mob is over the character");
            Assert.IsTrue(under.Count(p => p == SmallMob) < SmallMobArea, "and his name is over it");

            // a player's skill effect is over the small mob, the body, an arm, one of its summons and the character
            var arm = Spawn(2, 8800103, 0);
            Spawn(3, 8800112, -300);
            fx.Add(cover);
            mover.X = CharAway;
            Assert.AreEqual(0, Differ(coveredEmpty, Render()), "every mob is under a player's skill effect");
            mover.X = -500;
            var covered = Render();
            Assert.IsTrue(Body(covered, -500, Skill), "the character is under a player's skill effect");
            Assert.IsTrue(covered.Any(p => p != Skill), "his name is over it");

            // the mobs' skill effects are over the player's: the ground fire and an arm's spine effect
            mover.X = CharAway;
            Spawn(5, 8800117, 0);
            Assert.IsTrue(Render().Count(p => p != Skill) > 5000, "the ground fire is over a player's skill effect");
            TestGame.Call(game, "ApplyMobTake", 5);
            Assert.IsTrue((bool)TestGame.Call(game, "PlaySpineEffect", 2, "attack_01_effect", null)!);
            for (int i = 0; i < 10; i++) arm.Update(0.1f);
            Assert.IsTrue(Render().Any(p => p != Skill), "an arm's spine effect is over a player's skill effect");

            // and an area warning, over the small mob too
            warnings.Add(warning);
            Assert.AreEqual(MobSkillArea, Render().Count(p => p == MobSkill), "a mob's skill effect is over a player's and over the small mob");
            TestGame.Call(game, "ApplyDropSpawn", 9, 0f, 86f, 0f, 86f, "", DropKind.Mesos, 0, 1, 1000L, false, null, -1);
            Assert.IsTrue(Render().Count(p => p == MobSkill) < MobSkillArea, "a drop is over a mob's skill effect");

            // the name is over a mob's skill effect
            TestGame.Get<IDictionary>(game, "_drops").Clear();
            mover.X = 0;
            Assert.IsTrue(Render().Count(p => p == MobSkill) < MobSkillArea, "the name is over a mob's skill effect");
        }
        finally { try { data.Delete(true); } catch { } }
    }
}
