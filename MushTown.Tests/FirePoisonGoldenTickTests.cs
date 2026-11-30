using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// The golden tick test (R0, T-20261129214016). One scripted game on a MobWorld with fixed seeds: two players, the WZ skills, two maps, kills, drops, a map change, a death,
// graves and drop expiry. Every tick writes all it produced (the five lists Tick returns and every Take* queue) into a text, and the text must equal Golden/fire-poison-tick.txt.
// The golden file was made by the code BEFORE the skill/world refactor; each refactor ticket must give the same text. The mobs are deterministic and every cast takes a seeded Random.
// When a tick behavior is changed on purpose, run once with MUSHTOWN_GOLDEN_UPDATE=1 to write the new file, and read the diff before you commit it.
public partial class FirePoisonCombatTests
{
    private static string GoldenPath([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "Golden", "fire-poison-tick.txt");

    // A caster that has every status passive learned (the chances are not 100 on purpose: they roll the seeded Random).
    private static readonly Build GoldenBuildA = (Mage with
    {
        CritPct = 30,
        SkillMasteryPct = 20,
        IgnoreElemPct = 10,
        MagicDmgPct = 10,
        DotTimePct = 20,
        DotFinalPct = 10,
    })
        .WithPassive(ElementalWeakness.Prop, 60)
        .WithPassive(MpEater.Prop, 50)
        .WithPassive(MpEater.Pct, 5)
        .WithPassive(MpEater.BossPct, 2)
        .WithPassive(ElementalDrain.Pct, 5)
        .WithPassive(ElementalDrain.Max, 3)
        .WithPassive(EmpiricalKnowledge.Prop, 60)
        .WithPassive(MushTown.Skills.Ignite.Prop, 50)
        .WithPassive(MistEruption.PoisonMistDot, 300)
        .WithPassive(MeteorPassive.Prop, 60);

    // A second caster with a thin build: no passives at all (so the same casts run on the plain paths).
    private static readonly Build GoldenBuildB = new(500, 50, 100, 0, 0, Level: 150, WeaponType: (int)WeaponType.ShortStaff);

    private static WzSkillData GoldenMarkData()
    {
        var d = new WzSkillData { SkillId = WzSkillData.EmpiricalKnowledge, MaxLevel = 9, Kind = WzSkillData.KindPassive };
        d.Common["x"] = SkillFormula.Levels("3", 9);
        d.Common["time"] = SkillFormula.Levels("10", 9);
        d.Common["prop"] = SkillFormula.Levels("13+2*x", 9);
        d.Common["y"] = SkillFormula.Levels("u(x/2)", 9);
        d.Common["w"] = SkillFormula.Levels("u(x/2)", 9);
        return d;
    }

    // The totem of Creeping Toxin lasts 30 s here (WZ: 60 s) and Ifrit 30 s (WZ: 600 s), so that the scenario sees them run out on their own (the Gone event of a summon that ends, and its pool).
    private static WzSkillData ShortToxinData()
    {
        var data = ToxinData();
        data.Common["time"] = SkillFormula.Levels("30", 14);
        return data;
    }

    private sealed class TickRecorder
    {
        public readonly StringBuilder Text = new();

        public void Line(string s) => Text.Append(s).Append('\n');

        public void List<T>(string name, IEnumerable<T> items)
        {
            var list = items.ToList();
            if (list.Count == 0) return;
            Line($"  {name} {list.Count}");
            foreach (var item in list) Line("    " + item);
        }

        // The moves of every tick: the whole list in the text only every 20th tick; the other ticks give the count and a hash of the whole list.
        public void Moves(int tick, List<MobWorld.Move> moves)
        {
            string all = string.Join(";", moves);
            uint h = 2166136261;
            foreach (char c in all) h = (h ^ c) * 16777619;
            Line($"  moves {moves.Count} #{h:x8}");
            if (tick % 20 == 0) List("moves-full", moves);
        }
    }

    private static string RunGoldenScenario()
    {
        var oldCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; // a record writes its floats with the current culture
        try
        {
            using var assets = new TempAssets();
            foreach (var wz in new[]
            {
                IfritData("30"), IgniteData(), MeteorPassiveData(), MeteorData(), FlameSweepData(), FlameHazeData(), MistData(), MistEruptionData(), ShortToxinData(), BlastData(), OrbData(),
                BreathData(), BoltData(false, "f", attackDelayMs: 0), MasteryData(), WeaknessData(), GoldenMarkData()
            })
                assets.AddWzSkill(wz);
            assets.AddMob(100000, 1_000_000_000, 0.1, 0, speed: 20, level: 200, bodyH: 50, maxMp: 1000); // stays alive
            assets.AddMob(100001, 3_000_000, 0.1, 80, speed: 50, aggro: 300, level: 150, bodyH: 40); // dies, drops, respawns
            assets.AddMob(100002, 2_000_000, 0.2, 5000, speed: 30, level: 180, bodyH: 70, boss: true); // the boss: dies, drops its purse
            assets.AddDrops(100001, """[{"Item":2000000,"Chance":1,"Count":2},{"Item":2000003,"Chance":0.5,"Count":1}]""", 10, 30);
            assets.AddMap(7, """
                [{"MobId":100000,"X":-300,"Cy":100},{"MobId":100001,"X":-150,"Cy":100},{"MobId":100001,"X":50,"Cy":100},{"MobId":100000,"X":150,"Cy":100},
                 {"MobId":100001,"X":250,"Cy":100},{"MobId":100002,"X":420,"Cy":100},{"MobId":100000,"X":600,"Cy":100},{"MobId":100001,"X":-500,"Cy":100}]
                """, Floor);
            assets.AddMap(8, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100001,"X":220,"Cy":100},{"MobId":100001,"X":-120,"Cy":100}]""", Floor);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            var rec = new TickRecorder();
            var pos = new Dictionary<int, (int map, float x)> { [1] = (7, 0), [2] = (7, 300) };

            // What a client does, as a script: tick number -> actions that run just before that tick.
            void Cast(int attacker, int skill, int pct, int seed, bool right = true)
            {
                var (map, x) = pos[attacker];
                var hits = world.SkillStrike(map, x, 100, right, new Random(seed), attacker == 1 ? GoldenBuildA : GoldenBuildB, skill, pct, attacker);
                rec.Line($"  cast p{attacker} skill {skill} seed {seed}");
                foreach (var h in hits) rec.Line("    " + h);
            }
            void Swing(int attacker, int seed, bool right = true)
            {
                var (map, x) = pos[attacker];
                var hits = world.Strike(map, x, 100, right, new Random(seed), attacker == 1 ? GoldenBuildA : GoldenBuildB, attacker);
                rec.Line($"  swing p{attacker} seed {seed}");
                foreach (var h in hits) rec.Line("    " + h);
            }
            void Leave(int attacker, int toMap, float x, bool keepFollowers) // what the server does when a client says it is on another map
            {
                world.EnterMap(toMap);
                world.CancelBalls(attacker);
                world.CancelDoTs(attacker);
                world.CancelSummons(attacker, keepFollowers);
                world.CancelZones(attacker);
                pos[attacker] = (toMap, x);
                rec.Line($"  p{attacker} moves to map {toMap}");
            }
            void Pick(int takerMap, float x, float y)
            {
                var d = world.DropsOn(takerMap).FirstOrDefault();
                rec.Line($"  pickup near ({x},{y}) of {d?.ToString() ?? "none"} -> {(d == null ? "none" : world.Pickup(d.Uid, takerMap, x, y)?.ToString() ?? "null")}");
            }
            var script = new Dictionary<int, Action>
            {
                { 0, () => { Cast(1, Toxin, 100, 1); Cast(1, Ifrit, 150, 2); } },
                { 2, () => Cast(2, Mist, 270, 3, false) },
                { 5, () => Cast(1, Haze, 202, 4) },
                { 8, () => Cast(1, Bolt, 78, 5) },
                { 12, () => Cast(1, Meteor, 315, 6) },
                { 16, () => Cast(1, Breath, 180, 7) },
                { 20, () => Cast(1, Sweep, 200, 8) },
                { 25, () => Cast(2, Blast, 405, 9) },
                { 28, () => Cast(1, Orb, 301, 10, false) },
                { 30, () => Cast(1, Mastery, 272, 11) },
                { 35, () => Cast(1, Eruption, 125, 12) },
                { 36, () => { Swing(1, 13); Swing(2, 14, false); } },
                { 45, () => { Cast(2, Toxin, 100, 17, false); Cast(2, Ifrit, 150, 18, false); } },
                { 50, () => Cast(1, Haze, 202, 19) },
                { 55, () => Cast(1, Sweep, 200, 20) },
                { 60, () => rec.Line($"  p2 drops {world.DropItem(7, 300, 100, "use", DropKind.Item, 2000002, 3)}") },
                { 61, () => rec.Line($"  p2 drops {world.DropItem(7, 310, 100, "", DropKind.Mesos, 0, 0, 5000)}") },
                { 70, () => Pick(7, world.DropsOn(7).FirstOrDefault()?.X ?? 0, 100) },
                { 71, () => Pick(7, 5000, 100) }, // too far: the pickup misses
                { 80, () => { Cast(1, Meteor, 315, 21); Cast(2, Eruption, 125, 22, false); } },
                { 90, () => { Cast(1, Bolt, 78, 23); Cast(2, Bolt, 78, 24, false); } },
                { 100, () => { pos[1] = (7, 150); pos[2] = (7, 80); } },
                { 120, () => Cast(1, Mist, 270, 25) },
                { 130, () => Cast(1, Haze, 202, 26) },
                { 140, () => { Cast(1, Sweep, 200, 27); Cast(2, Mastery, 272, 28); } },
                { 150, () => Leave(1, 8, 100, true) }, // the Ifrit follows, the totem and the mist stay behind and go
                { 152, () => Cast(1, Haze, 202, 29) },
                { 158, () => Cast(1, Meteor, 315, 30) },
                { 170, () => Cast(1, Sweep, 200, 31) },
                { 175, () => Cast(1, Toxin, 100, 32) },
                { 190, () => Cast(1, Sweep, 200, 33) },
                { 200, () => Cast(1, Eruption, 125, 34) },
                { 210, () => Cast(1, Blast, 405, 35) },
                { 220, () => Leave(2, 8, -50, false) }, // the second caster takes its totem with it: it goes
                { 235, () => Cast(2, Haze, 202, 36) },
                { 240, () => Cast(1, Breath, 180, 37) },
                { 250, () => { Cast(1, Meteor, 315, 38); Cast(2, Meteor, 315, 39); } },
                { 270, () => Leave(1, 7, 200, true) }, // back: the Ifrit follows again
                { 280, () => { Cast(1, Haze, 202, 40); Cast(1, Toxin, 100, 41); } },
                { 300, () => Cast(1, Sweep, 200, 42) },
                { 310, () => Cast(1, Meteor, 315, 43) },
                { 320, () => Cast(1, Orb, 301, 44) },
                { 330, () => { world.CancelSummons(1); rec.Line("  p1 died"); } }, // the death: Ifrit and the totem go
                { 315, () => Cast(1, Ifrit, 150, 54) }, // an Ifrit again, so that the cancel at tick 330 takes one
                { 335, () => Cast(1, Ifrit, 150, 55) }, // and another after it: the casts of the last part of the scenario run with an Ifrit up (it runs out at about tick 640)
                { 340, () => Cast(1, Eruption, 125, 45) },
                { 350, () => Cast(1, Meteor, 315, 46) },
                { 360, () => Cast(1, Haze, 202, 47) },
                { 380, () => Cast(1, Blast, 405, 48) },
                { 400, () => Cast(1, Meteor, 315, 49) },
                { 420, () => Cast(1, Blast, 405, 50) },
                { 450, () => Cast(1, Meteor, 315, 51) },
                { 480, () => Cast(1, Meteor, 315, 52) },
                { 500, () => Pick(7, world.DropsOn(7).FirstOrDefault()?.X ?? 0, 100) },
                { 560, () => Cast(1, Toxin, 100, 53) }, // nobody cancels this totem: it runs out on its own at about tick 860
                { 520, () => { world.CancelSummons(2); world.CancelZones(2); world.CancelBalls(2); world.CancelDoTs(2); rec.Line("  p2 gone"); } },
            };
            for (int tick = 0; tick < 3200; tick++) // the boss dies at about tick 125 and rests 5 minutes (3000 ticks): it comes back at about tick 3125
            {
                rec.Line($"T{tick}");
                if (script.TryGetValue(tick, out var act)) act();
                var players = pos.Select(p => (p.Key, p.Value.map, p.Value.x, 100f)).ToList();
                if (tick >= 520) players.RemoveAll(p => p.Key == 2);
                var ev = world.Tick(MobWorld.TickMs, players);
                rec.List("strikes", ev.Strikes);
                rec.Moves(tick, ev.Moves);
                rec.List("hurts", ev.Hurts);
                rec.List("spawns", ev.Spawns);
                rec.List("takes", ev.Takes);
                rec.List("poolBlasts", world.TakePoolBlasts());
                rec.List("summonActs", world.TakeSummonActs());
                rec.List("summons", world.TakeSummons());
                rec.List("zones", world.TakeZones());
                rec.List("zoneBlasts", world.TakeZoneBlasts());
                rec.List("meteorDrops", world.TakeMeteorDrops());
                rec.List("cooldownResets", world.TakeCooldownResets());
                rec.List("markChanges", world.TakeMarkChanges());
                rec.List("dotChanges", world.TakeDotChanges());
                rec.List("launches", world.TakeLaunches());
                rec.List("drops", world.TakeDrops());
                int layers = world.DrainLayers(pos[1].map, pos[1].x, 100, 3, 1);
                if (layers != 0) rec.Line($"  drain {layers}");
                if (tick % 50 == 0)
                {
                    foreach (int map in new[] { 7, 8 })
                    {
                        rec.List($"state mobs{map}", world.MobsOn(map));
                        rec.List($"state summons{map}", world.SummonsOn(map));
                        rec.List($"state zones{map}", world.ZonesOn(map));
                        rec.List($"state dots{map}", world.DotsOn(map));
                        rec.List($"state drops{map}", world.DropsOn(map));
                    }
                }
            }
            return rec.Text.ToString();
        }
        finally
        {
            CultureInfo.CurrentCulture = oldCulture;
        }
    }

    [TestMethod]
    public void GoldenTick_FirePoisonScenario_MatchesTheGoldenFile()
    {
        string actual = RunGoldenScenario();
        Assert.AreEqual(actual, RunGoldenScenario(), "the scenario is not deterministic: two runs differ"); // before anything else: a golden file of a random run is worth nothing
        string path = GoldenPath();
        if (Environment.GetEnvironmentVariable("MUSHTOWN_GOLDEN_UPDATE") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual, new UTF8Encoding(false));
        }
        var want = File.ReadAllText(path).Replace("\r\n", "\n").Split('\n');
        var got = actual.Split('\n');
        for (int i = 0; i < Math.Min(want.Length, got.Length); i++)
            if (want[i] != got[i])
                Assert.Fail($"golden line {i + 1} differs.\nwant: {want[i]}\n got: {got[i]}");
        Assert.AreEqual(want.Length, got.Length, "the golden file and the run have different lengths");
    }

    // The scenario must really reach what it is there to guard: each kind of event shows up in the text at least once.
    [TestMethod]
    public void GoldenTick_FirePoisonScenario_CoversTheEventKinds()
    {
        string text = RunGoldenScenario();
        foreach (string kind in new[]
        {
            "  strikes ", "  hurts ", "  spawns ", "  takes ", "  poolBlasts ", "  summonActs ", "  summons ", "  zones ", "  zoneBlasts ", "  meteorDrops ", "  cooldownResets ",
            "  markChanges ", "  dotChanges ", "  launches ", "  drops ", "  drain ", "Dot = True", "Gone = True", "Settle = False", "HpLeft = 0,", "p1 died", "p1 moves to map 8", "p1 moves to map 7"
        })
            Assert.IsTrue(text.Contains(kind), $"the golden scenario never produced '{kind.Trim()}'");
        foreach (int skill in new[] { Ifrit, Sweep, Toxin, Meteor, Eruption, Haze, Mist, Blast, Orb, Breath, Bolt, Mastery, Ignite, MeteorDrop })
            Assert.IsTrue(text.Contains($"Skill = {skill},"), $"no hit of skill {skill} in the golden scenario");
    }

    // R7: the boss that dies at about tick 125 rests 5 minutes (BossRespawnMs, 3000 ticks) and comes back in the last part of the scenario: its one spawn of the scenario after the start is in a "spawns" list.
    [TestMethod]
    public void GoldenTick_FirePoisonScenario_CoversTheBossRespawn()
    {
        string tick = "", list = "";
        var spawnTicks = new List<int>();
        foreach (string line in RunGoldenScenario().Split('\n'))
        {
            if (line.Length > 1 && line[0] == 'T' && char.IsDigit(line[1])) tick = line;
            else if (!line.StartsWith("    ")) list = line.Trim();
            else if (list.StartsWith("spawns") && line.Contains("Mob = 100002")) spawnTicks.Add(int.Parse(tick[1..]));
        }
        Assert.AreEqual(1, spawnTicks.Count);
        Assert.IsTrue(spawnTicks[0] is >= 3000 and < 3200, $"the boss came back at tick {spawnTicks[0]}");
    }

    // R6: a summon that runs out on its own must be in the scenario (not only the ones a Cancel takes): Ifrit (30 s here) at tick 304 and the last totem (30 s) at tick 860, each with its Gone event; and the Ifrit of the last part (see below).
    [TestMethod]
    public void GoldenTick_FirePoisonScenario_CoversSummonsThatRunOut()
    {
        string text = RunGoldenScenario();
        string Tick(int n)
        {
            int a = text.IndexOf($"\nT{n}\n", StringComparison.Ordinal);
            return text.Substring(a, text.IndexOf($"\nT{n + 1}\n", a + 1, StringComparison.Ordinal) - a);
        }
        StringAssert.Contains(Tick(304), $"Skill = {Ifrit}, Map = 7");
        StringAssert.Contains(Tick(304), "Gone = True");
        StringAssert.Contains(Tick(860), $"Skill = {Toxin}, Map = 7");
        StringAssert.Contains(Tick(860), "Gone = True");
        // An Ifrit is up in the last part too (cast at ticks 315 and 335 by p1): the one of tick 315 is taken away by the death at tick 330 (CancelSummons), the one of tick 335 is there in the state of ticks
        // 350 and 600 (the casts of that part run with it up) and runs out at tick 639.
        StringAssert.Contains(Tick(330), $"Skill = {Ifrit}, Map = 7");
        StringAssert.Contains(Tick(330), "Gone = True");
        foreach (int n in new[] { 350, 600 })
            StringAssert.Contains(Tick(n), $"Skill = {Ifrit},");
        StringAssert.Contains(Tick(639), $"Skill = {Ifrit}, Map = 7");
        StringAssert.Contains(Tick(639), "Gone = True");
    }
}
