using MushTown.Shared;

namespace MushTown.Exporter;

// The animations on a player's head under Zakum's two abnormal statuses (T-20261222220531), with their origins, into
// assets/effect/stun.json + stun/<n>.png and slow.json + slow/<n>.png: the turning mushrooms of MobSkill 123 level 3 (Stun, Zakum's own
// level) and the spider web of MobSkill 126 level 18 (Slow, Zakum's own level; the user picked it over the level 1 snail, 2026-12-23).
// And effect/explosionhit.json: the Zakum explosion's hit on a character (8800102 attack4/info/hit, T-20261224000523).
// The web frames carry no delay: the WZ default of 100 ms. The WZ pictures are 1x1 placeholders behind _outlink.
// Runs with `export` and with `zakum`.
public static partial class Export
{
    internal static bool ExportPlayerStatus(WzRoot baseRoot, string outDir)
    {
        foreach (var (name, path) in new[] { ("stun", @"Skill\MobSkill\123.img\level\3\affected"), ("slow", @"Skill\MobSkill\126.img\level\18\affected"),
                     ("explosionhit", @"Mob\8800102.img\attack4\info\hit") })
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
                data.Frames.Add(new UiFrame { Image = image, Ox = origin.X, Oy = origin.Y, Delay = Int(frame, "delay", 100), A0 = 255, A1 = 255 });
            }
            if (data.Frames.Count == 0)
            {
                Console.WriteLine($"{path}: no frames");
                return false;
            }
            WriteJson(Path.Combine(outDir, "effect", $"{name}.json"), data);
            Console.WriteLine($"player status: {name} {data.Frames.Count} frames");
        }
        return true;
    }
}
