using MushTown.Shared;

namespace MushTown.Exporter;

// The animations on a player's head under Zakum's two abnormal statuses (T-20261222220531), with their origins, into
// assets/effect/stun.json + stun/<n>.png and slow.json + slow/<n>.png: the turning mushrooms of MobSkill 123 level 3 (Stun, Zakum's own
// level) and the spider web of MobSkill 126 level 18 (Slow, Zakum's own level; the user picked it over the level 1 snail, 2026-12-23).
// And effect/explosionhit.json: the Zakum explosion's hit on a character (8800102 attack4/info/hit, T-20261224000523).
// The Zakum summons' attacks (T-20261222220539): effect/reverse.json is the head animation of MobSkill 132 level 3 (the left and right keys swapped);
// effect/minionattack<mob>.json is what a summon draws around itself as it attacks (attack1/info/effect; the Opachu 8800115 has none);
// effect/minionhit<mob>.json is its hit on a character (attack1/info/hit: one picture that fades out, WZ a0/a1).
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
                     ("minionhit8800115", @"Mob\8800115.img\attack1\info\hit") })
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
        return true;
    }
}
