using MushTown.Shared;

namespace MushTown.Exporter;

// The animations on a player's head under Zakum's two abnormal statuses (T-20261222220531), with their origins, into
// assets/effect/stun.json + stun/<n>.png and slow.json + slow/<n>.png: the turning mushrooms of MobSkill 123 level 3 (Stun, Zakum's own
// level) and the spider web of MobSkill 126 level 18 (Slow, Zakum's own level; the user picked it over the level 1 snail, 2026-12-23).
// And effect/explosionhit.json: the Zakum explosion's hit on a character (8800102 attack4/info/hit, T-20261224000523).
// The Zakum summons' attacks (T-20261222220539): effect/reverse.json is the head animation of MobSkill 132 level 3 (the left and right keys swapped);
// effect/minionattack<mob>.json is what a summon draws around itself as it attacks (attack1/info/effect; the Opachu 8800115 has none);
// effect/minionhit<mob>.json is its hit on a character (attack1/info/hit: one picture that fades out, WZ a0/a1).
// The rest of the summons' attacks (T-20261224201227): effect/poison.json and blind.json are the animations of MobSkill 125 level 32 (Punco's poison) and 136
// level 9 (the Pachu self-destruct's blindness) on a player; effect/minionhit8800116.json is that blow's hit; effect/powerup.json and powerupicon.json are MobSkill
// 110 level 1's effect (on the Boogie as it casts) and mob icon (on every mob it powered up); effect/blindsight.png is what a blind player sees by:
// Effect/MapEff.img/Viewrange/3 turned inside out (black where the WZ picture is see-through, see-through where it is solid).
// The web frames carry no delay: the WZ default of 100 ms. The WZ pictures are 1x1 placeholders behind _outlink.
// Runs with `export` and with `zakum`.
public static partial class Export
{
    internal static bool ExportPlayerStatus(WzRoot baseRoot, string outDir)
    {
        foreach (var (name, path) in new[] { ("stun", @"Skill\MobSkill\123.img\level\3\affected"), ("slow", @"Skill\MobSkill\126.img\level\18\affected"),
                     ("explosionhit", @"Mob\8800102.img\attack4\info\hit"), ("reverse", @"Skill\MobSkill\132.img\level\3\affected"),
                     ("minionattack8800113", @"Mob\8800113.img\attack1\info\effect"), ("minionattack8800114", @"Mob\8800114.img\attack1\info\effect"),
                     ("minionhit8800113", @"Mob\8800113.img\attack1\info\hit"), ("minionhit8800114", @"Mob\8800114.img\attack1\info\hit"),
                     ("minionhit8800115", @"Mob\8800115.img\attack1\info\hit"), ("minionhit8800116", @"Mob\8800116.img\attack1\info\hit"),
                     ("poison", @"Skill\MobSkill\125.img\level\32\affected"), ("blind", @"Skill\MobSkill\136.img\level\9\affected"),
                     ("powerup", @"Skill\MobSkill\110.img\level\1\effect"), ("powerupicon", @"Skill\MobSkill\110.img\level\1\mob") })
        {
            var data = new UiFramesData();
            for (int f = 0; baseRoot.Find($@"{path}\{f}") is { } frame; f++)
            {
                var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, frame);
                if (png == null || origin == null)
                {
                    Console.WriteLine($"{path}\\{f}: no picture or origin");
                    return false;
                }
                string image = $"effect/{name}/{f}.png";
                WzNodeUtil.SavePng(png, Path.Combine(outDir, image));
                data.Frames.Add(new UiFrame { Image = image, Ox = origin.X, Oy = origin.Y, Delay = Int(frame, "delay", 100), A0 = Int(frame, "a0", 255), A1 = Int(frame, "a1", 255) });
            }
            if (data.Frames.Count == 0)
            {
                Console.WriteLine($"{path}: no frames");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"{name}.json"), data);
            Console.WriteLine($"player status: {name} {data.Frames.Count} frames");
        }
        return ExportBlindSight(baseRoot, outDir);
    }

    private static bool ExportBlindSight(WzRoot baseRoot, string outDir)
    {
        const string path = @"Effect\MapEff.img\Viewrange\3";
        var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, baseRoot.Find(path));
        if (png == null)
        {
            Console.WriteLine($"{path}: no picture");
            return false;
        }
        using var seen = png.ExtractPng();
        using var dark = new System.Drawing.Bitmap(seen.Width, seen.Height);
        for (int y = 0; y < seen.Height; y++)
            for (int x = 0; x < seen.Width; x++)
                dark.SetPixel(x, y, System.Drawing.Color.FromArgb(255 - seen.GetPixel(x, y).A, 0, 0, 0));
        Directory.CreateDirectory(Path.Combine(outDir, "effect"));
        dark.Save(Path.Combine(outDir, "effect", "blindsight.png"), System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine($"player status: blindsight {dark.Width}x{dark.Height}");
        return true;
    }
}
