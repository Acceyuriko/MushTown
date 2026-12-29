using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Exports Chaos Papulatus (CPAP-1) assets: Etc/BossPapulatus.img dynamic parts & metadata,
// ObtacleAtom 60/61, MobSkill 241/176 effects, Papulatus Mark 1022277 (art: true),
// ETC 4031179, and Consume 2437606/2437607/2437659..664 (NO 2437478 Soul Shard, NO Cubes).
public static partial class Export
{
    public static bool ExportPapulatusData(WzRoot baseRoot, WzRoot etc, string outDir, HashSet<string> saved)
    {
        string papDir = Path.Combine(outDir, "papulatus");
        Directory.CreateDirectory(papDir);

        // 1. Etc/BossPapulatus.img dynamic crane/laser parts and config metadata.
        var cfg = etc.Find("BossPapulatus.img");
        if (cfg == null)
        {
            Console.WriteLine("papulatus: Etc/BossPapulatus.img not found");
            return false;
        }
        var summary = new Dictionary<string, object?>();
        if (cfg.Nodes["ticktockCrane"] is { } crane)
        {
            var middle = ReadEffectSeq(baseRoot, crane.Nodes["middle"], "papulatus/crane_middle", outDir, saved, 100);
            var tweezerNode = crane.Nodes["tweezer"];
            var holdFront = ReadEffectSeq(baseRoot, tweezerNode?.Nodes["hold"]?.Nodes["front"], "papulatus/crane_tweezer_hold_front", outDir, saved, 100);
            var holdBack = ReadEffectSeq(baseRoot, tweezerNode?.Nodes["hold"]?.Nodes["back"], "papulatus/crane_tweezer_hold_back", outDir, saved, 100);
            var idleBack = ReadEffectSeq(baseRoot, tweezerNode?.Nodes["idle"]?.Nodes["back"], "papulatus/crane_tweezer_idle_back", outDir, saved, 100);
            if (holdFront.Frames.Count > 0) WriteJson(Path.Combine(papDir, "crane_tweezer_hold_front.json"), holdFront);
            if (holdBack.Frames.Count > 0) WriteJson(Path.Combine(papDir, "crane_tweezer_hold_back.json"), holdBack);
            if (idleBack.Frames.Count > 0) WriteJson(Path.Combine(papDir, "crane_tweezer_idle_back.json"), idleBack);
            summary["ticktockCrane"] = new
            {
                MiddleFrames = middle.Frames.Count,
                TweezerHoldFrontFrames = holdFront.Frames.Count,
                TweezerHoldBackFrames = holdBack.Frames.Count,
                TweezerIdleBackFrames = idleBack.Frames.Count,
                Raw = DumpSimpleNode(crane.Nodes["info"]),
            };
            Console.WriteLine($"papulatus: crane middle={middle.Frames.Count} hold/front={holdFront.Frames.Count} hold/back={holdBack.Frames.Count} idle/back={idleBack.Frames.Count}");
        }
        if (cfg.Nodes["ticktockLaser"] is { } laser)
        {
            string[] laserParts = { "activate", "repeat_back", "repeat", "repeat_front", "deactivate", "blocked" };
            var typeCounts = new Dictionary<string, Dictionary<string, int>>();
            if (laser.Nodes["type"] is { } typeNode)
            {
                foreach (Wz_Node t in typeNode.Nodes)
                {
                    var partCounts = new Dictionary<string, int>();
                    foreach (string part in laserParts)
                    {
                        var subNode = t.Nodes[part];
                        if (subNode == null) continue;
                        var seq = ReadEffectSeq(baseRoot, subNode, $"papulatus/laser_type_{PathPart(t.Text)}/{part}", outDir, saved, 100);
                        if (seq.Frames.Count > 0)
                        {
                            partCounts[part] = seq.Frames.Count;
                            WriteJson(Path.Combine(papDir, $"laser_type_{PathPart(t.Text)}_{part}.json"), seq);
                        }
                    }
                    typeCounts[t.Text] = partCounts;
                }
            }
            var overlap = ReadEffectSeq(baseRoot, laser.Nodes["overlapEffect"], "papulatus/laser_overlap", outDir, saved, 100);
            summary["ticktockLaser"] = new
            {
                Types = typeCounts,
                OverlapFrames = overlap.Frames.Count,
                ObjInfo = DumpSimpleNode(laser.Nodes["objInfo"]),
                PairInfo = DumpSimpleNode(laser.Nodes["pairInfo"]),
                PhaseInfo = DumpSimpleNode(laser.Nodes["phaseInfo"]),
            };
            Console.WriteLine($"papulatus: laser types={typeCounts.Count} overlap={overlap.Frames.Count}");
        }
        summary["heal_Mission"] = DumpSimpleNode(cfg.Nodes["heal_Mission"]);
        summary["systemMsg"] = DumpSimpleNode(cfg.Nodes["systemMsg"]);
        WriteJson(Path.Combine(papDir, "config.json"), summary);

        // UIWindow6/bossPapulatus: keep each original origin, including the hand pivots.
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        var clock = new Dictionary<string, UiFrame>();
        void ClockPart(string key)
        {
            var node = ui.Find($"UIWindow6.img/bossPapulatus/{key}");
            var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, node);
            if (png == null || origin == null) throw new InvalidDataException($"missing Papulatus clock part {key}");
            string image = $"papulatus/{key.Replace(':', '_')}.png";
            SaveOnce(png, Path.Combine(outDir, image), saved);
            clock[key] = new UiFrame { Image = image, Ox = origin.X, Oy = origin.Y };
        }
        foreach (string key in new[] { "alarm/timer", "heal/backgrnd", "heal/layer:sec", "heal/layer:cover", "heal/layer:gradation", "heal/hand/hour", "heal/hand/min" })
            ClockPart(key);
        for (int i = 0; i < 10; i++)
        {
            ClockPart($"alarm/num/{i}");
            ClockPart($"heal/num/{i}");
        }
        for (int i = 0; i < PapulatusData.RouletteSectorCount; i++)
            foreach (string part in new[] { "0", "1", "2", "3", "blocked", "focused" })
                ClockPart($"heal/timeArea/{i}/{part}");
        WriteJson(Path.Combine(papDir, "clock.json"), clock);

        // 2208011 state 0 is transparent. States 1 and 2 are the gate with and without its up arrow.
        var reactor = WzRoot.LoadCategory(ExporterPaths.DataDir, "Reactor");
        foreach (int state in new[] { 1, 2 })
        {
            var gate = ReadEffectSeq(baseRoot, reactor.Find($"2208011.img/{state}"), $"papulatus/gate_{state}", outDir, saved, 120);
            if (gate.Frames.Count != 16) throw new InvalidDataException($"missing Papulatus gate state {state}");
            WriteJson(Path.Combine(papDir, $"gate_{state}.json"), gate);
        }

        // 2. ObtacleAtom 60 (purple clockwork) and 61 (orange clockwork)
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        foreach (int atomId in new[] { 60, 61 })
        {
            var node = effect.Find($@"BasicEff.img\ObtacleAtom\{atomId}");
            if (node == null)
            {
                Console.WriteLine($"papulatus: ObtacleAtom/{atomId} missing, skipped");
                continue;
            }
            var data = new ObtacleAtomData
            {
                Id = atomId,
                Start = ReadEffectSeq(baseRoot, node.Nodes["start"], $"effect/atom_{atomId}/start", outDir, saved, 70),
                Ing = ReadEffectSeq(baseRoot, node.Nodes["ing"], $"effect/atom_{atomId}/ing", outDir, saved, 70),
                End = ReadEffectSeq(baseRoot, node.Nodes["end"], $"effect/atom_{atomId}/end", outDir, saved, 70),
            };
            WriteJson(Path.Combine(outDir, "effect", $"atom_{atomId}.json"), data);
            var hit = ReadEffectSeq(baseRoot, node.Nodes["hit"], $"effect/atom_{atomId}/hit", outDir, saved, 70);
            if (hit.Frames.Count > 0)
                WriteJson(Path.Combine(outDir, "effect", $"atom_{atomId}_hit.json"), hit);
            Console.WriteLine($"effect/atom_{atomId}.json: start={data.Start.Frames.Count} ing={data.Ing.Frames.Count} end={data.End.Frames.Count} hit={hit.Frames.Count}");
        }

        // 3. MobSkill 241/{3,4,11} & 176/41/screen from non-_Canvas Skill\MobSkill nodes so origin/delay/_outlink resolve intact.
        UiFramesData? TryReadSkillSeq(Wz_Node? target, string relDir)
        {
            if (target == null) return null;
            try
            {
                var seq = ReadEffectSeq(baseRoot, target, relDir, outDir, saved, 100);
                return seq.Frames.Count > 0 ? seq : null;
            }
            catch (InvalidDataException ex)
            {
                Console.WriteLine($"papulatus: skipped {relDir} ({ex.Message})");
                return null;
            }
        }
        var skillExports = new (string FileKey, (string Part, string Path)[] Parts)[]
        {
            ("skill_241_3", new[]
            {
                ("affected", @"Skill\MobSkill\241.img\level\3\affected"),
                ("num", @"Skill\MobSkill\241.img\level\3\affected\num"),
            }),
            ("skill_241_4", new[]
            {
                ("front", @"Skill\MobSkill\241.img\level\4\affected\front"),
                ("back", @"Skill\MobSkill\241.img\level\4\affected\back"),
                ("special", @"Skill\MobSkill\241.img\level\4\special"),
            }),
            ("skill_241_11", new[]
            {
                ("loop", @"Skill\MobSkill\241.img\level\11\loop"),
                ("num", @"Skill\MobSkill\241.img\level\11\num"),
                ("end", @"Skill\MobSkill\241.img\level\11\end"),
                ("hit", @"Skill\MobSkill\241.img\level\11\hit"),
            }),
            ("skill_176_41_screen", new[]
            {
                ("screen", @"Skill\MobSkill\176.img\level\41\screen"),
            }),
        };
        foreach (var (fileKey, subParts) in skillExports)
        {
            var parts = new Dictionary<string, int>();
            foreach (var (part, path) in subParts)
            {
                var seq = TryReadSkillSeq(baseRoot.Find(path), $"papulatus/{fileKey}/{part}");
                if (seq != null) parts[part] = seq.Frames.Count;
            }
            string outPath = Path.Combine(papDir, $"{fileKey}.json");
            if (parts.Count == 0)
            {
                if (File.Exists(outPath)) File.Delete(outPath);
                Console.WriteLine($"papulatus: {fileKey} has no exportable frames in WZ, skipped (no empty json written)");
                continue;
            }
            WriteJson(outPath, parts);
            Console.WriteLine($"papulatus/{fileKey}.json: {string.Join(", ", parts.Select(kv => $"{kv.Key}={kv.Value}"))}");
        }

        // 4. Probe Mob SFX nodes (logged only; verified keys will be locked in SoundKey.Sfx when confirmed)
        var sound = WzRoot.LoadCategory(ExporterPaths.DataDir, "Sound");
        foreach (string p in new[] { @"Mob.img\8500000\Die", @"Mob.img\8500021\Die", @"Mob.img\8500022\Die" })
        {
            var s = sound.Find(p);
            Console.WriteLine($"papulatus sfx probe: {p} -> {(s != null ? "FOUND" : "MISSING")}");
        }
        return true;
    }

    private static object? DumpSimpleNode(Wz_Node? node)
    {
        if (node == null) return null;
        if (node.Value is Wz_Vector v) return new { x = v.X, y = v.Y };
        if (node.Nodes.Count == 0) return node.Value is string or int or long or double or float or bool or short or byte ? node.Value : node.Value?.ToString();
        var dict = new Dictionary<string, object?>();
        foreach (Wz_Node child in node.Nodes)
        {
            if (child.Text is "middle" or "tweezer" or "type" or "overlapEffect") continue;
            dict[child.Text] = DumpSimpleNode(child);
        }
        return dict;
    }

    private static bool ExportPapulatusItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");

        // Equip 1022277 Papulatus Mark (art: true + Character doll frames)
        var onlyEquips = new HashSet<int>(PapulatusData.EquipIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null) return false;
        foreach (GearRow row in Gears)
        {
            if (!row.art || !onlyEquips.Contains(int.Parse(ImgId(row.gear)))) continue;
            foreach (string action in Net.Actions)
                if (!ExportCharacter(baseRoot, chara, outDir, action, gear: row.gear, gearBeginner: row.beginner, gearGroup: row.group, effectRoot: effect))
                    return false;
        }
        if (!WriteEquips(equips, chara, outDir, saved)) return false;

        // ETC 4031179 Piece of Cracked Dimension
        foreach (int id in PapulatusData.EtcItemIds)
        {
            string key = id.ToString("D8");
            string path = $"Etc/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Etc.img\Etc\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Etc.img\Etc\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"papulatus etc {id} has no name or icon width");
                return false;
            }
            var data = new ItemData { ItemId = id, Name = name, Image = $"item/{id}.png", Price = Int(info, "price"), Desc = desc, IconW = iconW };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image))) return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }

        // Consume 2437606/2437607 (x2/÷2) & 2437659..2437664 (Time Travel Item 1..6); strictly excludes 2437478 Soul Shard
        // These runOnPickup items only appear on the ground.
        foreach (int id in PapulatusData.ConsumeItemIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/iconReward/0");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"papulatus consume {id} has no name or icon width, skipped");
                continue;
            }
            var data = new ItemData { ItemId = id, Name = name, Image = $"item/{id}.png", Desc = desc, IconW = iconW };
            if (!UiPng.Save(item, "Item", $"{path}/info/iconReward/0", Path.Combine(outDir, data.Image))) return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"papulatus items exported (equip={string.Join(",", PapulatusData.EquipIds)}, etc={string.Join(",", PapulatusData.EtcItemIds)}, consume={string.Join(",", PapulatusData.ConsumeItemIds)})");
        return true;
    }
}
