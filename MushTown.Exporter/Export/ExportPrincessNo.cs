using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Exports Princess No (811000500) boss pattern tables, Eight Trigrams state art, and pattern effects (PNO-1).
// All missing canvases/origins throw InvalidDataException instead of silently skipping.
public static partial class Export
{
    public static bool ExportPrincessNoData(WzRoot baseRoot, WzRoot etc, string outDir, HashSet<string> saved)
    {
        if (!ExportPrincessNoTrigrams(baseRoot, etc, outDir, saved)) return false;
        if (!ExportPrincessNoPatterns(baseRoot, outDir)) return false;
        if (!ExportPrincessNoPatternEffects(baseRoot, outDir, saved)) return false;
        return true;
    }

    private static bool ExportPrincessNoTrigrams(WzRoot baseRoot, WzRoot etc, string outDir, HashSet<string> saved)
    {
        var root = etc.Find("BossNohime.img");
        if (root == null)
        {
            Console.WriteLine("pno: Etc/BossNohime.img not found");
            return false;
        }
        var trigRoot = root.Nodes["EightTrigrams"];
        var trigInfo = trigRoot?.Nodes["Info"];
        if (trigRoot == null || trigInfo == null)
        {
            Console.WriteLine("pno: Etc/BossNohime.img/EightTrigrams/Info not found");
            return false;
        }
        var hpRates = new List<int>();
        if (root.Nodes["Nohime"]?.Nodes["HPRate"] is { } hpNode)
            foreach (var n in hpNode.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).OrderByDescending(n => int.Parse(n.Text)))
                hpRates.Add(n.GetValueEx<int>(0));

        var messages = new List<string>();
        var weather = root.Nodes["WeatherMessage"];
        if (weather?.Nodes["Message"] is { } msgNode)
            foreach (var n in msgNode.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)))
                messages.Add(n.GetValueEx<string>(""));

        var items = new List<object>();
        for (int idx = 0; idx < 5; idx++)
        {
            var t = trigRoot.Nodes[idx.ToString()];
            if (t == null)
            {
                Console.WriteLine($"pno: EightTrigrams/{idx} missing");
                return false;
            }
            var pos = Vec(t, "Pos");
            var lt = Vec(t, "LT");
            var rb = Vec(t, "RB");
            var sum = t.Nodes["Summon"];
            var summonPos = new List<object>();
            if (sum != null)
                foreach (var p in sum.Nodes.Cast<Wz_Node>().Where(n => n.Text.StartsWith("Pos", StringComparison.Ordinal)).OrderBy(n => n.Text))
                    if (p.Value is Wz_Vector pv) summonPos.Add(new { X = pv.X, Y = pv.Y });

            var states = new Dictionary<string, UiFramesData>();
            foreach (string stateName in new[] { "Inactive", "Stopable", "Active" })
            {
                var seq = ReadEffectSeq(baseRoot, t.Nodes[stateName], $"pno/trigram_{idx}_{stateName.ToLowerInvariant()}", outDir, saved, 120);
                if (seq.Frames.Count == 0)
                {
                    Console.WriteLine($"pno: EightTrigrams/{idx}/{stateName} has no frames");
                    return false;
                }
                states[stateName] = seq;
            }

            items.Add(new
            {
                Index = idx,
                PosX = pos?.X ?? 0,
                PosY = pos?.Y ?? 0,
                LtX = lt?.X ?? 0,
                LtY = lt?.Y ?? 0,
                RbX = rb?.X ?? 0,
                RbY = rb?.Y ?? 0,
                SummonMobId = sum == null ? 0 : Int(sum, "MobID", 0),
                SummonCooltimeMs = sum == null ? 0 : Int(sum, "Cooltime", 0),
                SummonPositions = summonPos,
                States = states,
            });
        }

        WriteJson(Path.Combine(outDir, "pno", "trigrams.json"), new
        {
            ActivateIntervalMs = Int(trigInfo, "ActivateInterval", 0),
            ActiveTimeMs = Int(trigInfo, "ActiveTime", 0),
            ActiveTimeByHpMs = Int(trigInfo, "ActiveTimeByHP", 0),
            KeyDownAbleTimeMs = Int(trigInfo, "KeyDownAbleTime", 0),
            KeyDownHoldTimeMs = Int(trigInfo, "KeyDownHoldTime", 0),
            PenaltyMobId = Int(trigInfo, "PenaltyMobTemplateID", 0),
            PenaltyMobCount = Int(trigInfo, "PenaltyMobCount", 0),
            HpRates = hpRates,
            WeatherType = weather == null ? 0 : Int(weather, "Type", 0),
            WeatherDurationMs = weather == null ? 0 : Int(weather, "Duration", 0),
            WeatherMessages = messages,
            Trigrams = items,
        });
        Console.WriteLine($"pno: exported trigrams.json (5 trigrams, hpRates=[{string.Join(",", hpRates)}])");
        return true;
    }

    private static bool ExportPrincessNoPatterns(WzRoot baseRoot, string outDir)
    {
        var root = baseRoot.Find(@"Mob\BossPattern\PatternSystem.img\8000");
        if (root == null)
        {
            Console.WriteLine("pno: Mob/BossPattern/PatternSystem.img/8000 not found");
            return false;
        }
        var common = root.Nodes["Common"];
        int startCd = Int(common?.Nodes["startCooltime"]?.Nodes["0"], "cooltime", 0);
        int globalCd = Int(common?.Nodes["globalCooltime"]?.Nodes["0"], "cooltime", 0);
        var diff00 = root.Nodes["00"];
        if (diff00 == null)
        {
            Console.WriteLine("pno: PatternSystem 8000/00 not found");
            return false;
        }
        var patterns = new List<object>();
        for (int i = 0; i <= 4; i++)
        {
            string code = i.ToString("D3");
            var p = diff00.Nodes[code];
            if (p == null)
            {
                Console.WriteLine($"pno: PatternSystem 8000/00/{code} missing");
                return false;
            }
            var sd = p.Nodes["SkillData"];
            var r0 = sd?.Nodes["range"]?.Nodes["0"];
            var lt = Vec(r0, "lt");
            var rb = Vec(r0, "rb");
            var info = p.Nodes["Info"];
            var actions = info?.Nodes["action"]?.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .Select(n => Str(n, "action"))
                .Where(s => s.Length > 0)
                .ToList() ?? new List<string>();
            var seSounds = info?.Nodes["seSound"]?.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .Select(n => new { Key = n.Text, Name = Str(n, "name"), DelayMs = Int(n, "playDelay", 0) })
                .ToList();
            var eff = info?.Nodes["effect"]?.Nodes["effect"];
            var cond = p.Nodes["Condition"];
            patterns.Add(new
            {
                Code = code,
                StartCooltimeMs = Int(sd, "startCooltimeMS", 0),
                CooltimeMs = Int(sd, "cooltimeMS", 0),
                AttackDelayMs = Int(sd, "attackDelay", 0),
                FixDamR = Int(sd, "fixDamR", 0),
                X = Int(sd, "x", 0),
                Y = Int(sd, "y", 0),
                Z = Int(sd, "z", 0),
                Q = Int(sd, "q", 0),
                LtX = lt?.X ?? 0,
                LtY = lt?.Y ?? 0,
                RbX = rb?.X ?? 0,
                RbY = rb?.Y ?? 0,
                Actions = actions,
                SeSounds = seSounds,
                EffectPath = eff == null ? null : Str(eff, "path"),
                EffectStartTimeMs = eff == null ? 0 : Int(eff, "startTime", 0),
                EffectFixedPos = eff != null && Flag(eff, "fixedPos"),
                EffectOffsetX = eff != null && Vec(eff, "offset") is { } ov ? ov.X : 0,
                EffectOffsetY = eff != null && Vec(eff, "offset") is { } ov2 ? ov2.Y : 0,
                NeedTargetInAttackRange = cond != null && Flag(cond, "needTargetInAttackRange"),
                Priority = cond == null ? 0 : Int(cond, "priority", 0),
            });
        }
        WriteJson(Path.Combine(outDir, "pno", "patterns.json"), new
        {
            Category = 8000,
            StartCooltimeMs = startCd,
            GlobalCooltimeMs = globalCd,
            Patterns = patterns,
        });
        Console.WriteLine($"pno: exported patterns.json ({patterns.Count} patterns)");
        return true;
    }

    private static bool ExportPrincessNoPatternEffects(WzRoot baseRoot, string outDir, HashSet<string> saved)
    {
        var root = baseRoot.Find(@"Mob\BossPattern\BossNohime.img\8000");
        if (root == null)
        {
            Console.WriteLine("pno: Mob/BossPattern/BossNohime.img/8000 not found");
            return false;
        }
        int totalSeqs = 0;
        for (int i = 0; i <= 4; i++)
        {
            string code = i.ToString("D3");
            var p = root.Nodes[code];
            if (p == null)
            {
                Console.WriteLine($"pno: BossNohime 8000/{code} missing");
                return false;
            }
            if (p.Nodes["hit"]?.Nodes["0"] is { } hit0)
            {
                var seq = ReadEffectSeq(baseRoot, hit0, $"pno/fx_{code}_hit", outDir, saved, 60);
                if (seq.Frames.Count == 0) throw new InvalidDataException($"pno/fx_{code}_hit: empty sequence");
                WriteJson(Path.Combine(outDir, "pno", $"fx_{code}_hit.json"), seq);
                totalSeqs++;
            }
            foreach (string sub in new[] { "pre", "attack", "screen" })
            {
                if (p.Nodes[sub] is not { } subNode) continue;
                var seq = ReadEffectSeq(baseRoot, subNode, $"pno/fx_{code}_{sub}", outDir, saved, 90);
                if (seq.Frames.Count == 0) throw new InvalidDataException($"pno/fx_{code}_{sub}: empty sequence");
                WriteJson(Path.Combine(outDir, "pno", $"fx_{code}_{sub}.json"), seq);
                totalSeqs++;
            }
        }
        Console.WriteLine($"pno: exported {totalSeqs} pattern effect sequences");
        return true;
    }
}
