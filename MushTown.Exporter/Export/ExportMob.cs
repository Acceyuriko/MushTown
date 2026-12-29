using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Mob exports: the twin-art table and one mob's art + stats.
public static partial class Export
{
    // Mob table: our life mobs have no own art img, so each borrows its
    // same-named twin (String names verified identical). The art name is the
    // old (classic) mob id padded to 7 digits: the modern ids 100000-100007 have
    // no art img of their own, the old twins do (Snail 100100, Blue Snail 100101,
    // Spore 120100, Stump 130100, Red Snail 130101, Slime 210100, Pig 1210100,
    // Orange Mushroom 1210102).
    // Every stat except Aggro comes from the mob's info node in the WZ: MaxHp =
    // maxHP, Exp = exp, Def = PDRate/100, Touch = PADamage, Speed = 100 + speed
    // px/s (the WZ speed is a percent; the player walks 140), Boss = boss,
    // Level = level, Acc = acc, ElemAttr = elemAttr. Aggro (chase range in x px) has no WZ
    // field, so it stays a v1 feel number.
    private static readonly Dictionary<int, (string art, int aggro)> Mobs = new()
    {
        [100000] = ("0100100", 180), // Snail
        [100001] = ("0100101", 220), // Blue Snail
        [100002] = ("0130101", 200), // Red Snail
        [100003] = ("0120100", 200), // Spore
        [100004] = ("1210102", 280), // Orange Mushroom
        [100005] = ("0130100", 260), // Stump
        [100006] = ("0210100", 240), // Slime
        [100007] = ("1210100", 300), // Pig
        [8641000] = ("8641000", 300), // Happy Erda (Weathered Land of Happiness); aggro is a feel number, the WZ has none
        [8641001] = ("8641000", 300), // Raging Erda variant (T-20261229204608): Happy Erda's art, plans stats; ExportMob special-cases it
        [8641002] = ("8641000", 300), // Sad Erda variant (T-20261229214935): same handling as 8641001
        [8641003] = ("8641000", 300), // Joyful Erda variant (T-20261229214935)
        [8641004] = ("8641000", 300), // Stone Erda variant (T-20261229214935)
        [8641005] = ("8641000", 300), // Blazing Erda variant (T-20261229214935)
        [8641006] = ("8641000", 300), // Soulful Erda variant (T-20261229214935)
        [5130108] = ("5130108", 300), // Miner Zombie (211041700, the return map of 807300100); aggro is a feel number
    };

    public const int ZakumBodyId = 8800102; // the one Zakum mob with area warnings and the unnamed landing animation (ExportBossSpine)

    // Chaos Zakum Spine mobs (body + 8 arms), shared by RunZakum and Export.Run.
    public static readonly int[] ZakumSpineIds =
    {
        8800102, 8800103, 8800104, 8800105, 8800106, 8800107, 8800108, 8800109, 8800110,
    };

    // Normal-frame Chaos Zakum mobs (petrified regeneration, statues, split
    // spawn, flames, stone wall). Kept separate from Mobs so map life checks
    // remain scoped to field-spawnable mobs.
    // 8800116 (Chaos Pachu) is referenced by 8800115/info/revive (x2).
    public static readonly int[] ZakumMobIds =
    {
        8800111, 8800112, 8800113, 8800114, 8800115, 8800116, // statues + split
        8800117, 8800120, // Fury's Flame (stage 1 -> revive stage 2)
        8800118, // Stone Wall
        8800130, 8800131, 8800132, 8800133, 8800134, 8800135, 8800136, 8800137, // Petrified Regeneration
    };

    // Normal-frame Gollux mobs (T-20261223102905): P1 jaw, P2 eyes, P3 jewel,
    // Corrupted Veilstone adds, Hard/Hell reward hearts (9601461/9601462) and their revive target (9601463).
    public static readonly int[] GolluxMobIds =
    {
        9390600, 9390601, 9390602,
        9390620, 9390621, 9390622, 9390623,
        9601461, 9601462, 9601463,
    };

    // Normal-frame Chaos Root Abyss mobs (C1): Pierre, Von Bon, Crimson Queen, Vellum & summons/chests.
    public static readonly int[] CraMobIds = CraData.MobIds;

    // Normal-frame Cygnus mobs (CYG-1): boss 8850011, Shinsoo 8850010, Chief Knights 8850000..009, Advanced Knights 8610023..027.
    public static readonly int[] CygnusMobIds = CygnusData.MobIds;

    // Normal-frame Princess No mobs (PNO-1): boss 9450022 (500B Wiki HP), goldfish/generals/eel.
    public static readonly int[] PrincessNoMobIds = PrincessNoData.MobIds;

    // Chaos Pink Bean mobs (CPB-1): throne 8820100, 5 terminal statues, ground body 8820212, mini beans.
    public static readonly int[] PinkBeanMobIds = PinkBeanData.MobIds;

    // Chaos Papulatus mobs (CPAP-1): orb 8500020, P1 8500021, P2 8500022, darkstars/timers/mirror/crack/laser.
    public static readonly int[] PapulatusMobIds = PapulatusData.MobIds;

    // Wiki-verified Chaos Zakum and Hard Gollux HP overrides (user decisions
    // 2026-12-20 / 2026-12-23; WZ stores Int32-capped Zakum HP and Easy Gollux HP).
    private static readonly Dictionary<int, long> MobHpOverrides = new()
    {
        [8800102] = 56_700_000_000L, // Chaos Zakum body (56.7B)
        [8800103] = 10_500_000_000L, // Chaos Zakum Arm 1 (10.5B)
        [8800104] = 10_500_000_000L, // Chaos Zakum Arm 2 (10.5B)
        [8800105] = 10_500_000_000L, // Chaos Zakum Arm 3 (10.5B)
        [8800106] = 10_500_000_000L, // Chaos Zakum Arm 4 (10.5B)
        [8800107] = 10_500_000_000L, // Chaos Zakum Arm 5 (10.5B)
        [8800108] = 10_500_000_000L, // Chaos Zakum Arm 6 (10.5B)
        [8800109] = 10_500_000_000L, // Chaos Zakum Arm 7 (10.5B)
        [8800110] = 10_500_000_000L, // Chaos Zakum Arm 8 (10.5B)
        [9390600] = 350_000_000_000L, // Hellux P1 Jaw (350B; WZ stores Easy 50M)
        [9390601] = 350_000_000_000L, // Hellux P2 Eyes (350B; WZ stores Easy 50M)
        [9390602] = 70_000_000_000L, // Hellux P3 Jewel (70B; WZ stores Easy 10M)
        [PrincessNoData.BossMob] = PrincessNoData.BossMaxHp, // Princess No Normal (500B Wiki; WZ stores 200B)
        [PinkBeanData.ThroneMob] = 1L,
        [PinkBeanData.SolomonMob] = PinkBeanData.SolomonMaxHp,
        [PinkBeanData.RexMob] = PinkBeanData.RexMaxHp,
        [PinkBeanData.HuginMob] = PinkBeanData.HuginMaxHp,
        [PinkBeanData.MuninMob] = PinkBeanData.MuninMaxHp,
        [PinkBeanData.ArielMob] = PinkBeanData.ArielMaxHp,
        [PinkBeanData.BodyMob] = PinkBeanData.BodyPhaseHps[0], // Phase 1 HP; CPB-3 chains 12.6B / 23.1B / 33.6B
        [PinkBeanData.ChaosMiniBeanMob] = PinkBeanData.MiniBeanMaxHp,
        [PapulatusData.OrbMob] = PapulatusData.OrbMaxHp,
        [PapulatusData.Phase1Mob] = PapulatusData.Phase1MaxHp, // [未核实] Wiki Chaos 259.686B (WZ finalmaxHP stores 504B on both phases)
        [PapulatusData.Phase2Mob] = PapulatusData.Phase2MaxHp, // [未核实] Wiki Chaos 86.562B
    };

    // Wiki-verified Hellux and Chaos Papulatus level and PDR/MDR overrides.
    private static readonly Dictionary<int, (int Level, double Def, double MDef)> MobStatOverrides = new()
    {
        [9390600] = (190, 1.50, 1.50),
        [9390601] = (190, 1.50, 1.50),
        [9390602] = (190, 1.50, 1.50),
        [PapulatusData.Phase1Mob] = (PapulatusData.BossLevel, PapulatusData.BossDef, PapulatusData.BossDef),
        [PapulatusData.Phase2Mob] = (PapulatusData.BossLevel, PapulatusData.BossDef, PapulatusData.BossDef),
    };

    public static long ResolveMaxHp(int mobId, long wzMaxHp) =>
        MobHpOverrides.TryGetValue(mobId, out long hp) ? hp : wzMaxHp;

    // A mob is a Boss when its WZ info/boss is set. Mobs without their own art
    // image use the twin art from the Mobs table; an id with its own image
    // (a Boss) is looked up directly.
    public static bool IsBossMob(WzRoot root, int mobId)
    {
        string art = Mobs.TryGetValue(mobId, out var mob) ? mob.art : mobId.ToString();
        return Int(root.Find($@"Mob\{art}.img\info"), "boss") != 0;
    }

    // One mob's art + stats. The structure tree is not in Data/Mob: it lives in
    // Data/Packs/Mob_*.ms, where Mob/<art>.img holds one 1x1 stub per frame with
    // origin and delay, and _outlink points at the real png in Mob/_Canvas.
    // Frames sort by number (die1 starts at 1, not 0). Each frame carries its
    // own origin: the client puts that pixel on the mob's feet (the frames of
    // one action are cropped differently).
    private static bool ExportMob(WzRoot mob, WzRoot str, int mobId, string outDir, HashSet<string> saved, bool includeMeta = false, WzRoot? ui = null)
    {
        // The Erda variants (8641001 T-20261229204608; 8641002-8641006
        // T-20261229214935) are variants of the exported Happy Erda: recolored
        // copies of its pictures, plans numbers. The happy file is written earlier
        // in the Mobs loop (ids ascend), and `vanishing` reads it from assets.
        if (ErdaVariants.ContainsKey(mobId))
        {
            string happyPath = Path.Combine(outDir, "mob", "8641000.json");
            if (!File.Exists(happyPath))
            {
                Console.WriteLine($"mob {mobId}: variant base {happyPath} not found (export 8641000 first)");
                return false;
            }
            var happy = System.Text.Json.JsonSerializer.Deserialize<MobData>(File.ReadAllText(happyPath))!;
            WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), BuildErdaVariant(happy, mobId));
            WriteErdaArt(happy, mobId, outDir);
            Console.WriteLine($"mob {mobId}: recolored variant of 8641000 (plans stats)");
            return true;
        }
        string art = Mobs.TryGetValue(mobId, out var entry) ? entry.art : mobId.ToString();
        int aggro = Mobs.TryGetValue(mobId, out entry) ? entry.aggro : 0;
        var img = mob.Find($@"Mob\{art}.img");
        if (img == null)
        {
            Console.WriteLine($"mob {mobId}: art {art}.img not found");
            return false;
        }
        string mobName = str.Find($@"Mob.img\{mobId}\name")?.GetValueEx<string>("") ?? "";
        if (mobName == "")
        {
            Console.WriteLine($"mob {mobId} has no String name");
            return false;
        }
        var info = img.Nodes["info"];
        if (info == null)
        {
            Console.WriteLine($"mob {mobId}: no info node");
            return false;
        }
        long wzMaxHp = Long(info, "finalmaxHP", 0);
        if (wzMaxHp <= 0) wzMaxHp = Long(info, "maxHP", 0);
        long maxHp = ResolveMaxHp(mobId, wzMaxHp);
        if (maxHp <= 0)
        {
            Console.WriteLine($"mob {mobId}: bad maxHP");
            return false;
        }
        var data = new MobData
        {
            MobId = mobId,
            Name = mobName,
            Level = Int(info, "level", 0),
            ElemAttr = info.Nodes["elemAttr"]?.GetValueEx<string>("") ?? "",
            MaxHp = maxHp,
            MaxMp = Long(info, "maxMP", 0),
            Def = Int(info, "PDRate", 0) / 100.0,
            Exp = Long(info, "exp", 0),
            Acc = Int(info, "acc", 0),
            Touch = Long(info, "PADamage", 0),
            BodyAttack = Flag(info, "bodyAttack"),
            Speed = 100 + Int(info, "speed", 0),
            Aggro = aggro,
            Boss = Int(info, "boss", 0) != 0
        };
        FillGage(ui, info, data, outDir, saved);
        if (includeMeta) FillMobMeta(img, info, data, mob, outDir, saved);
        if (MobStatOverrides.TryGetValue(mobId, out var statOv))
        {
            data.Level = statOv.Level;
            data.Def = statOv.Def;
            data.MDef = statOv.MDef;
        }
        var frameImg = img;
        if (info.Nodes["link"]?.GetValueEx<string>("") is { Length: > 0 } linkText
            && int.TryParse(linkText, out int linkId)
            && mob.Find($"Mob/{linkId:D7}.img") is { } linkedImg)
            frameImg = linkedImg;
        bool IsActionMeta(string actName, string childName) =>
            childName is "info" or "zigzag" or "repeat" or "repeatFrameTime" or "repeatFrameIdx" or "speak" or "desc"
            || (childName == "hit" && actName.StartsWith("skill", StringComparison.Ordinal) && PapulatusMobIds.Contains(mobId));
        bool badMeta = false;
        foreach (Wz_Node action in frameImg.Nodes)
        {
            if (action.Text == "info") continue;
            foreach (Wz_Node f in action.Nodes)
            {
                if (IsActionMeta(action.Text, f.Text)) continue; // action metadata, not a frame
                if (!int.TryParse(f.Text, out _))
                {
                    Console.WriteLine($"mob {mobId} {action.Text}: non-frame child {f.Text}");
                    badMeta = true;
                }
            }
        }
        if (badMeta) return false;
        foreach (Wz_Node action in frameImg.Nodes)
        {
            if (action.Text == "info") continue;
            // Gollux P1/P3 (9390600/9390602) name their flinch node "hit" in WZ 271; normalize to "hit1" to match client LoadMob.
            string actionName = action.Text == "hit" && GolluxMobIds.Contains(mobId) && img.Nodes["hit1"] == null
                ? "hit1"
                : action.Text;
            var outAction = new MobAction { Name = actionName };
            var frames = new List<(int key, Wz_Node node)>();
            foreach (Wz_Node f in action.Nodes)
            {
                if (IsActionMeta(action.Text, f.Text)) continue; // action metadata, not a frame
                frames.Add((int.Parse(f.Text), f));
            }
            int i = 0;
            foreach ((int _, Wz_Node f) in frames.OrderBy(t => t.key))
            {
                // A stub carries origin and delay; a uol frame points at one.
                var frameNode = WzNodeUtil.ResolveUol(f);
                var (png, origin) = WzNodeUtil.ReadCanvas(mob, f);
                if (png == null || origin == null)
                {
                    if (PapulatusMobIds.Contains(mobId))
                    {
                        Console.WriteLine($"mob {mobId} {action.Text} frame {f.Text}: no png or origin, skipped");
                        continue;
                    }
                    Console.WriteLine($"mob {mobId} {action.Text} frame {f.Text}: no png or origin");
                    return false;
                }
                string path = $"mob/{mobId}/{actionName}/{i}.png";
                SaveOnce(png, Path.Combine(outDir, path), saved);
                outAction.Frames.Add(new MobFrame
                {
                    Image = path,
                    Delay = Int(frameNode, "delay", 180),
                    OriginX = origin.X,
                    OriginY = origin.Y,
                    Box = Vec(frameNode, "lt") is { } boxLt && Vec(frameNode, "rb") is { } boxRb ? new MobTouchBox(boxLt.X, boxLt.Y, boxRb.X, boxRb.Y) : null,
                });
                i++;
            }
            if (outAction.Frames.Count == 0)
            {
                if (PapulatusMobIds.Contains(mobId))
                {
                    Console.WriteLine($"mob {mobId} {action.Text}: no frames, skipped");
                    continue;
                }
                Console.WriteLine($"mob {mobId} {action.Text}: no frames");
                return false;
            }
            data.Actions.Add(outAction);
        }
        // A flying mob's speed comes from flySpeed. 100 + it px/s is inferred (the walk speed's rule), not verified.
        if (data.Flies) data.Speed = 100 + Int(info, "flySpeed", 0);
        // CRA reward chests (8900003 Pierre, 8920006 Queen) have no hit1 action in WZ; alias stand so client LoadMob stays uniform.
        if (mobId is 8900003 or 8920006 && !data.Actions.Any(a => a.Name == "hit1") && data.Actions.FirstOrDefault(a => a.Name == "stand") is { } chestStand)
            data.Actions.Add(new MobAction { Name = "hit1", Frames = chestStand.Frames.ToList() });
        // Papulatus orbs/helpers (e.g. 8500020 orb, 8500014/8500015 helpers) may lack frames or actions in WZ; alias or write a 1x1 transparent placeholder with a log line.
        if (PapulatusMobIds.Contains(mobId))
        {
            var fallback = data.Actions.FirstOrDefault(a => a.Name == "stand")
                ?? data.Actions.FirstOrDefault(a => a.Name == "fly")
                ?? data.Actions.FirstOrDefault(a => a.Name == "move");
            if (fallback == null)
            {
                if (mobId != PapulatusData.LaserExplosionMob)
                {
                    Console.WriteLine($"mob {mobId}: no valid action frames");
                    return false;
                }
                string phRel = $"mob/{mobId}/placeholder.png";
                string phPath = Path.Combine(outDir, phRel);
                if (saved.Add(phRel))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(phPath)!);
                    File.WriteAllBytes(phPath, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII="));
                }
                fallback = new MobAction { Name = data.Idle, Frames = new() { new MobFrame { Image = phRel, Delay = 180 } } };
                Console.WriteLine($"mob {mobId}: no valid action frames, writing 1x1 transparent placeholder");
                data.Actions.Add(fallback);
            }
            foreach (string need in new[] { data.Idle, "hit1", "die1" }.Distinct())
                if (!data.Actions.Any(a => a.Name == need))
                {
                    Console.WriteLine($"mob {mobId}: missing {need}, aliasing '{fallback.Name}'");
                    data.Actions.Add(new MobAction { Name = need, Frames = fallback.Frames.ToList() });
                }
        }
        // W8 plays the idle (stand, move, or fly), hit1 (flinch), die1 (death); W12 AI drives move.
        foreach (string need in new[] { "hit1", "die1" })
            if (!data.Actions.Any(a => a.Name == need))
            {
                Console.WriteLine($"mob {mobId}: no {need} action");
                return false;
            }
        if (!data.Actions.Any(a => a.Name == data.Idle))
        {
            Console.WriteLine($"mob {mobId}: no {data.Idle} action");
            return false;
        }
        // The touch box: lt/rb on the idle action's first frame. A frame without them: no box written.
        var idleFirst = frameImg.Nodes[data.Idle]?.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).MinBy(n => int.Parse(n.Text));
        var first = idleFirst == null ? null : WzNodeUtil.ResolveUol(idleFirst);
        if (Vec(first, "lt") is { } lt && Vec(first, "rb") is { } rb) data.TouchBox = new MobTouchBox(lt.X, lt.Y, rb.X, rb.Y);
        Console.WriteLine($"mob {mobId}: " +
            string.Join(", ", data.Actions.Select(a => $"{a.Name} x{a.Frames.Count}")));
        WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), data);
        return true;
    }

    // The MobGage boss-bar fields (T-20261220213444): hpTagColor/hpTagBgcolor are info
    // scalars; Gage is whether UIWindow2.img/MobGage/Mob/<id> exists (only main bodies do,
    // arms have no entry); GageIcon reuses the BossList family icon when _outlink targets
    // BossList/<id>, or exports the MobGage node image directly to mobgage/mob_<id>.png.
    private static void FillGage(WzRoot? ui, Wz_Node info, MobData data, string outDir = "", HashSet<string>? saved = null)
    {
        data.HpTagColor = Int(info, "hpTagColor", 0);
        data.HpTagBgcolor = Int(info, "hpTagBgcolor", 0);
        if (ui == null) return;
        var node = UiPng.Node(ui, $"UIWindow2.img/MobGage/Mob/{data.MobId}");
        if (node == null) return;
        if (data.HpTagColor == 0 || data.HpTagBgcolor == 0)
        {
            // Shinsoo (8850010) is a summon with leftover MobGage art in WZ 271 and no hpTagColor/hpTagBgcolor.
            if (data.MobId == CygnusData.ShinsooMob) return;
            throw new InvalidDataException($"Mob {data.MobId}: has a MobGage bar art but no hpTagColor/hpTagBgcolor; the client would look up gage_0 art. Refusing to export.");
        }
        data.Gage = true;
        if (node.Nodes["_outlink"]?.Value is string link)
        {
            int at = link.IndexOf("BossList/", StringComparison.Ordinal);
            if (at >= 0)
            {
                int start = at + "BossList/".Length, end = start;
                while (end < link.Length && char.IsDigit(link[end])) end++;
                if (end > start) { data.GageIcon = $"ui/boss_icon_{link[start..end]}.png"; return; }
            }
        }
        if (outDir.Length == 0 || saved == null) return;
        if (!UiPng.TryRead(ui, "UI", node, out var png, out _)) return;
        string rel = $"mobgage/mob_{data.MobId}.png";
        SaveOnce(png, Path.Combine(outDir, rel), saved);
        data.GageIcon = rel;
    }

    // Populate boss/summon combat metadata from WZ info, attack, skill, and
    // attack<Action>/info nodes. Kept opt-in so ordinary field mob JSONs stay unchanged.
    private static void FillMobMeta(Wz_Node img, Wz_Node info, MobData data, WzRoot? mob = null, string outDir = "", HashSet<string>? saved = null)
    {
        data.NoFlip = Flag(info, "noFlip");
        data.Mad = Long(info, "MADamage", 0);
        data.MDef = Int(info, "MDRate", 0) / 100.0;
        data.Eva = Int(info, "eva", 0);
        data.HpRecovery = Int(info, "hpRecovery", 0);
        data.MpRecovery = Int(info, "mpRecovery", 0);
        data.FirstAttack = Flag(info, "firstAttack");
        data.MbookId = Int(info, "mbookID", 0);
        data.RemoveAfter = Int(info, "removeAfter", 0);
        data.HideHp = Flag(info, "hideHP");
        data.HideName = Flag(info, "hideName");
        data.FixedBodyAttackDamageR = Int(info, "fixedBodyAttackDamageR", 0);
        data.FixedDamage = Long(info, "fixedDamage", 0);
        data.Invincible = Flag(info, "invincible");

        if (info.Nodes["revive"] is { } reviveNode)
        {
            var revive = reviveNode.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .Select(n => n.GetValueEx<int>(0))
                .Where(id => id > 0 && !(data.MobId == CygnusData.BossMob && id == CygnusData.IgnoredReviveMob)) // ignore dirty Von Leon node on 8850011
                .ToList();
            if (revive.Count > 0) data.Revive = revive;
        }

        if (info.Nodes["selfDestruction"] is { } sdNode)
        {
            data.SelfDestruction = new MobSelfDestruction
            {
                Action = Int(sdNode, "action", 0),
                RemoveAfter = Int(sdNode, "removeAfter", 0),
                Hp = Long(sdNode, "hp", 0),
            };
        }

        if (info.Nodes["attack"] is { } atkRoot)
        {
            var attacks = new List<MobAttackDef>();
            foreach (var a in atkRoot.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text)))
            {
                int idx = int.Parse(a.Text);
                int action = Int(a, "action", idx + 1);
                var def = new MobAttackDef
                {
                    Index = idx,
                    Action = action,
                    Type = Int(a, "type", 0),
                    AttackRatio = Int(a, "attackRatio", 0),
                    Cooltime = Int(a, "cooltime", 0),
                    ConMp = Int(a, "conMP", 0),
                    Magic = Flag(a, "magic"),
                    FixAttack = Flag(a, "fixAttack"),
                    FixDamR = Int(a, "fixDamR", 0),
                    FixDamRType = Int(a, "fixDamRType", 0),
                    DamageSharingTime = Int(a, "damageSharingTime", 0),
                    AttackCount = Int(a, "attackCount", 0),
                    OnlyAfterAttack = Flag(a, "onlyAfterAttack"),
                    AfterAttack = Int(a, "afterAttack", 0),
                    AfterAttackCount = Int(a, "afterAttackCount", 0),
                    Knockback = Flag(a, "knockback"),
                    IgnoreStance = Int(a, "ignoreStance", 0),
                    DoFirst = Flag(a, "doFirst"),
                    StopByBind = Flag(a, "stopByBind") || Flag(a, "stopByBossBind"),
                    ClearAreaWarningOnBind = Flag(a, "clearAreaWarningOnBind"),
                    ElemAttr = Str(a, "elemAttr"),
                    Disease = Int(a, "disease", 0),
                    Level = Int(a, "level", 0),
                    OneWay = Int(a, "oneWay", 0),
                    MpBurn = Int(a, "mpBurn", 0),
                    NotMissAttack = Flag(a, "notMissAttack"),
                    Tremble = Flag(a, "tremble"),
                    TrembleForce = Int(a, "trembleForce", 0),
                    AfterDelay = Int(a, "afterDelay", 0),
                    Text = a.Nodes["text"]?.Value is string atkText && atkText.Length > 0 ? atkText : null,
                };
                if ((a.Nodes["callSkillWithData"] ?? a.Nodes["callSkill"]) is { } callNode)
                {
                    int cSkill = Int(callNode, "skill", 0);
                    int cLevel = Int(callNode, "level", 0);
                    if (cSkill > 0 && cLevel > 0)
                        def.CallSkill = new MobCallSkill { Skill = cSkill, Level = cLevel, Delay = Int(callNode, "delay", 0) };
                }
                if (img.Nodes[$"attack{action}"] is { } actionNode)
                {
                    if (actionNode.Nodes["info"] is { } aInfo)
                    {
                        def.AttackAfter = Int(aInfo, "attackAfter", 0);
                        def.EffectAfter = Int(aInfo, "effectAfter", 0);
                        def.RandDelayAttack = Int(aInfo, "randDelayAttack", 0);
                        def.ClearAreaWarningOnBind = def.ClearAreaWarningOnBind || Flag(aInfo, "clearAreaWarningOnBind");
                        def.OnlyFsm = Flag(aInfo, "onlyFsm");
                        if (aInfo.Nodes["range"] is { } rNode)
                        {
                            var lt = Vec(rNode, "lt");
                            var rb = Vec(rNode, "rb");
                            var sp = Vec(rNode, "sp");
                            int r = Int(rNode, "r", 0);
                            int start = Int(rNode, "start", 0);
                            int areaCount = Int(rNode, "areaCount", 0);
                            int attackCount = Int(rNode, "attackCount", 0);
                            int reverse = Int(rNode, "reverse", 0);
                            if (lt != null || rb != null || sp != null || r != 0 || start != 0 || areaCount != 0 || attackCount != 0 || reverse != 0)
                                def.Range = new MobAttackRange
                                {
                                    LtX = lt?.X,
                                    LtY = lt?.Y,
                                    RbX = rb?.X,
                                    RbY = rb?.Y,
                                    SpX = sp?.X,
                                    SpY = sp?.Y,
                                    R = r,
                                    Start = start,
                                    AreaCount = areaCount,
                                    AttackCount = attackCount,
                                    Reverse = reverse,
                                };
                        }
                    }
                    if (actionNode.Nodes["speak"]?.Nodes["0"]?.Value is string speak && speak.Length > 0)
                        def.Speak = speak;
                }
                attacks.Add(def);
            }
            if (attacks.Count > 0) data.Attacks = attacks;
            if (mob != null && saved != null && (GolluxMobIds.Contains(data.MobId) || CraMobIds.Contains(data.MobId) || CygnusMobIds.Contains(data.MobId) || PrincessNoMobIds.Contains(data.MobId) || PinkBeanMobIds.Contains(data.MobId) || PapulatusMobIds.Contains(data.MobId)))
            {
                var effects = new List<MobAction>();
                var hits = new List<MobAction>();
                var warnings = new List<MobAction>();
                var balls = new List<MobAction>();
                foreach (int action in attacks.Select(a => a.Action).Distinct().OrderBy(n => n))
                {
                    if (img.Nodes[$"attack{action}"]?.Nodes["info"] is not { } aInfo) continue;
                    string aName = $"attack{action}";
                    if (ExportSubFrames(mob, aInfo.Nodes["effect"], $"mob/{data.MobId}/{aName}_effect", aName, outDir, saved) is { } eff)
                        effects.Add(eff);
                    if (ExportSubFrames(mob, aInfo.Nodes["hit"], $"mob/{data.MobId}/{aName}_hit", aName, outDir, saved) is { } hit)
                        hits.Add(hit);
                    if (ExportSubFrames(mob, aInfo.Nodes["areaWarning"], $"mob/{data.MobId}/{aName}_warn", aName, outDir, saved) is { } warn)
                        warnings.Add(warn);
                    if (ExportSubFrames(mob, aInfo.Nodes["ball"], $"mob/{data.MobId}/{aName}_ball", aName, outDir, saved) is { } ball)
                        balls.Add(ball);
                }
                if (effects.Count > 0) data.AttackEffects = effects;
                if (hits.Count > 0) data.AttackHits = hits;
                if (warnings.Count > 0) data.AreaWarnings = warnings;
                if (balls.Count > 0) data.AttackBalls = balls;
            }
        }

        if (info.Nodes["skill"] is { } skillRoot)
        {
            var skills = new List<MobSkillRef>();
            foreach (var s in skillRoot.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text)))
            {
                int sid = Int(s, "skill", 0);
                int slv = Int(s, "level", 0);
                if (sid <= 0 || slv <= 0) continue;
                skills.Add(new MobSkillRef
                {
                    Skill = sid,
                    Level = slv,
                    Action = Int(s, "action", 0),
                    EffectAfter = Int(s, "effectAfter", 0),
                    SkillAfter = Int(s, "skillAfter", 0),
                    SkillForbid = Int(s, "skillForbid", 0),
                    OnlyFsm = Flag(s, "onlyFsm"),
                });
            }
            if (skills.Count > 0) data.Skills = skills;
        }

        if (CraMobIds.Contains(data.MobId))
        {
            data.ClearAreaWarningOnBind = Flag(info, "clearAreaWarningOnBind") || (data.Attacks?.Any(a => a.ClearAreaWarningOnBind) ?? false);
            data.StopByBossBind = Flag(info, "stopByBossBind") || (data.Attacks?.Any(a => a.StopByBind) ?? false);
            if (info.Nodes["bindRemoveMob"] is { } brm)
            {
                var ids = brm.Value is int single && single > 0
                    ? new List<int> { single }
                    : brm.Value is string s && int.TryParse(s, out int parsed) && parsed > 0
                        ? new List<int> { parsed }
                        : brm.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)).Select(n => n.GetValueEx<int>(0)).Where(id => id > 0).ToList();
                if (ids.Count > 0) data.BindRemoveMob = ids;
            }
            if (info.Nodes["trans"] is { } trans)
            {
                var t = new MobTransDef
                {
                    TimeSec = Int(trans, "time", 0),
                    CooltimeSec = Int(trans, "cooltime", 0),
                    LinkHp = Flag(trans, "linkHP"),
                    HpTriggerOn = Int(trans, "hpTriggerOn", 0),
                    HpTriggerOff = Int(trans, "hpTriggerOff", 0),
                    WithMob = Int(trans, "withMob", 0),
                };
                foreach (var n in trans.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)))
                {
                    int targetId = n.GetValueEx<int>(0);
                    if (targetId > 0) t.Targets.Add(targetId);
                }
                if (trans.Nodes["skill"] is { } tSkills)
                    foreach (var n in tSkills.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)))
                    {
                        int sid = Int(n, "skill", 0), slv = Int(n, "level", 0);
                        if (sid > 0 && slv > 0) t.Skills.Add(new MobSkillRef { Skill = sid, Level = slv });
                    }
                data.Trans = t;
            }
            if (info.Nodes["linkMob"] is { } lm)
            {
                int partner = Int(lm, "mob", 0);
                if (partner > 0)
                    data.LinkMob = new MobLinkDef
                    {
                        Mob = partner,
                        Skill = Int(lm, "skill", 0),
                        SkillLevel = Int(lm, "level", 0),
                        LinkRevive = Flag(lm, "linkRevive"),
                        ReviveDelaySec = Int(lm, "reviveDelay", 0),
                        ReviveHpPct = Int(lm, "reviveHP", 0),
                        HpTriggerOn = Int(lm, "hpTriggerOn", 0),
                        HpTriggerOff = Int(lm, "hpTriggerOff", 0),
                        ForcePartnerReviveTimeMs = Int(lm, "forcePartnerReviveTime", 0),
                    };
            }
        }
    }

    // Export Gollux P2/P3 MobSkill visual icons/effects into assets/effect/gollux_*.json.
    public static bool ExportGolluxSkillArt(WzRoot root, string outDir, HashSet<string> saved)
    {
        var jobs = new (string Path, string OutName)[]
        {
            (@"Skill\MobSkill\171.img\level\7\affected", "gollux_bomb_icon"),
            (@"Skill\MobSkill\171.img\level\7\hit", "gollux_bomb_hit"),
            (@"Skill\MobSkill\145.img\level\26\mob", "gollux_reflect"),
            (@"Skill\MobSkill\142.img\level\8\mob", "gollux_hardskin"),
        };
        foreach (var (path, name) in jobs)
        {
            var node = root.Find(path);
            if (node == null)
            {
                Console.WriteLine($"gollux skill art missing: {path}");
                return false;
            }
            var frames = node.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .ToList();
            if (frames.Count == 0)
            {
                Console.WriteLine($"gollux skill art empty: {path}");
                return false;
            }
            var outFrames = new List<UiFrame>();
            for (int i = 0; i < frames.Count; i++)
            {
                var frameNode = WzNodeUtil.ResolveUol(frames[i]);
                var (png, origin) = WzNodeUtil.ReadCanvas(root, frames[i]);
                if (png == null || origin == null) continue;
                string rel = $"effect/{name}_{i}.png";
                SaveOnce(png, Path.Combine(outDir, rel), saved);
                outFrames.Add(new UiFrame { Image = rel, Delay = Int(frameNode, "delay", 100), Ox = origin.X, Oy = origin.Y });
            }
            WriteJson(Path.Combine(outDir, "effect", $"{name}.json"), new UiFramesData { Frames = outFrames });
            Console.WriteLine($"effect/{name}.json: {outFrames.Count} frames");
        }
        return true;
    }

    private static MobAction? ExportSubFrames(WzRoot mob, Wz_Node? node, string relPrefix, string name, string outDir, HashSet<string> saved)
    {
        if (node == null) return null;
        var frames = node.Nodes.Cast<Wz_Node>()
            .Where(n => int.TryParse(n.Text, out _))
            .OrderBy(n => int.Parse(n.Text))
            .ToList();
        if (frames.Count == 0) return null;
        // Multi-variant mob effects (e.g. 8850001 attack3 effectType=1) wrap frame sequences under 0/, 1/, 2/.
        if (WzNodeUtil.ResolveUol(frames[0]) is { Value: not Wz_Png } variant
            && variant.Nodes.Cast<Wz_Node>().Any(n => int.TryParse(n.Text, out _)))
        {
            frames = variant.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .ToList();
        }
        var action = new MobAction { Name = name };
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            var frameNode = WzNodeUtil.ResolveUol(f);
            var (png, origin) = WzNodeUtil.ReadCanvas(mob, f);
            if (png == null || origin == null)
            {
                string msg = $"{relPrefix} frame {f.Text}: missing png or origin";
                Console.WriteLine(msg);
                throw new InvalidDataException(msg);
            }
            string path = $"{relPrefix}/{i}.png";
            SaveOnce(png, Path.Combine(outDir, path), saved);
            action.Frames.Add(new MobFrame
            {
                Image = path,
                Delay = Int(frameNode, "delay", 90),
                OriginX = origin.X,
                OriginY = origin.Y,
            });
        }
        return action.Frames.Count > 0 ? action : null;
    }

    // Export Skill/MobSkill/<id>.img/level/<lv> entries referenced by the given
    // mob JSONs (plus any affectedOtherSkill chain) into assets/mobskill.json.
    public static bool ExportMobSkills(WzRoot root, IEnumerable<int> mobIds, string outDir)
    {
        var queue = new Queue<(int Skill, int Level)>();
        var seen = new HashSet<(int Skill, int Level)>();
        void Enqueue(int skill, int level)
        {
            if (skill > 0 && level > 0 && seen.Add((skill, level)))
                queue.Enqueue((skill, level));
        }
        foreach (int mobId in mobIds)
        {
            string path = Path.Combine(outDir, "mob", $"{mobId}.json");
            if (!File.Exists(path)) continue;
            var data = System.Text.Json.JsonSerializer.Deserialize<MobData>(File.ReadAllText(path));
            if (data == null) continue;
            if (data.Skills != null)
                foreach (var s in data.Skills) Enqueue(s.Skill, s.Level);
            if (data.Attacks != null)
                foreach (var a in data.Attacks)
                {
                    if (a.Disease > 0 && a.Level > 0) Enqueue(a.Disease, a.Level);
                    if (a.CallSkill != null) Enqueue(a.CallSkill.Skill, a.CallSkill.Level);
                }
        }
        var table = new MobSkillTable();
        while (queue.Count > 0)
        {
            var (sid, slv) = queue.Dequeue();
            var node = root.Find($@"Skill\MobSkill\{sid}.img\level\{slv}");
            if (node == null)
            {
                Console.WriteLine($"mobskill {sid}/{slv}: missing in WZ");
                return false;
            }
            var entry = new MobSkillData
            {
                SkillId = sid,
                Level = slv,
                Info = Str(node, "info"),
                MpCon = Int(node, "mpCon", 0),
                Interval = Int(node, "interval", 0),
                Time = Int(node, "time", 0),
                Prop = Int(node, "prop", 0),
                Hp = Int(node, "hp", 0),
                Limit = Int(node, "limit", 0),
                Count = Int(node, "count", 0),
                X = Int(node, "x", 0),
                Y = Int(node, "y", 0),
                FixDamR = Int(node, "fixDamR", 0),
                FixDamRBT = Int(node, "fixDamR_BT", 0),
                HpDeltaR = Int(node, "HPDeltaR", 0),
                BossHeal = Int(node, "bossHeal", 0),
                SummonEffect = Int(node, "summonEffect", 0),
                CastingTime = Int(node, "castingTime", 0),
                AttackSuccessProp = Int(node, "attackSuccessProp", 0),
                Tremble = Flag(node, "tremble"),
                NotMissAttack = Flag(node, "notMissAttack"),
                IgnoreEvasion = Flag(node, "ignoreEvasion"),
                IgnoreResist = Flag(node, "ignoreResist"),
                LimitMoveSkill = Flag(node, "limitMoveSkill"),
            };
            if (Vec(node, "lt") is { } lt) { entry.LtX = lt.X; entry.LtY = lt.Y; }
            if (Vec(node, "rb") is { } rb) { entry.RbX = rb.X; entry.RbY = rb.Y; }
            if (Vec(node.Nodes["fixedPos"], "0") is { } fp) { entry.FixedPosX = fp.X; entry.FixedPosY = fp.Y; }
            var summons = node.Nodes.Cast<Wz_Node>()
                .Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text))
                .Select(n => n.GetValueEx<int>(0))
                .Where(id => id > 0)
                .ToList();
            if (summons.Count > 0) entry.Summons = summons;
            if (node.Nodes["affectedOtherSkill"] is { } other)
            {
                int oid = Int(other, "affectedOtherSkillID", 0);
                int olv = Int(other, "affectedOtherSkillLev", 0);
                if (oid > 0 && olv > 0)
                {
                    entry.AffectedOtherSkillId = oid;
                    entry.AffectedOtherSkillLev = olv;
                    Enqueue(oid, olv);
                }
            }
            table.Skills.Add(entry);
        }
        table.Skills = table.Skills.OrderBy(s => s.SkillId).ThenBy(s => s.Level).ToList();
        WriteJson(Path.Combine(outDir, "mobskill.json"), table);
        Console.WriteLine($"mobskill: exported {table.Skills.Count} entries");
        return true;
    }
}
