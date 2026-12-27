using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Character + gear exports: body bake, wearable parts, bones, static check.
public static partial class Export
{
    // ---------- character ----------

    private const string BodyImgDefault = @"00002000.img";
    private const string HeadImgDefault = @"00012000.img";
    private const string HairImgDefault = @"Hair\00030020.img";
    private const string FaceImgDefault = @"Face\00020000.img";

    private static string BodyImg(int skin) => $"{CharaSlot.BodyId(skin):D8}.img";
    private static string HeadImg(int skin) => $"{CharaSlot.HeadId(skin):D8}.img";

    // The beginner part a gear slot replaces: Ma/MaPn use the longcoat art,
    // Pn the boxers, So the shoes, Wp the sword. Extra slots have no beginner
    // part and get their own art branch below.
    private const string BeginnerLongcoat = @"Longcoat\01050287.img";
    private const string BeginnerSword = @"Weapon\01302000.img";
    private const string BeginnerShoes = @"Shoes\01072833.img";

    // Beginner gear on top of the naked body, in the order the bones flow: the
    // striped boxers (the underwear every character shows), then the longcoat
    // (the art a top or overall replaces), shoes and sword. A gear bake stops
    // at the piece it replaces; the plain body keeps the boxers only, so a
    // character with nothing equipped stands in underwear.
    private const string BeginnerBoxers = @"Pants\01060026.img";
    private static readonly string[] CharaEquips = new[]
    {
        BeginnerBoxers,
        BeginnerLongcoat,
        BeginnerShoes,
        BeginnerSword,
    };

    // img/action/frame with a uol resolved at both levels (AvatarCanvas.cs:1203-1226)
    private static Wz_Node? FindImgFrame(WzRoot looseRoot, string img, string action, int frameIdx, string? group = null)
    {
        string path = group == null ? $@"{img}\{action}" : $@"{img}\{group}\{action}";
        var actionNode = WzNodeUtil.ResolveUol(looseRoot.Find(path));
        return WzNodeUtil.ResolveUol(actionNode?.Nodes[frameIdx.ToString()]);
    }

    // The ghost pose (dead character). The body is the ghost sprite, WZ keeps
    // it one level down (ghoststand/1/<frame>); the head, hair and gear have no
    // ghost art and hang on their stand pose, like the face (face = 1).
    internal const string GhostAction = "ghoststand";
    private static bool IsGhost(string action) => action == GhostAction;
    private static string BodyAction(string action) => IsGhost(action) ? $@"{action}\1" : action;

    // A part's frame for an action: its own, or for the ghost/sit pose the stand
    // pose (every other action stays strict).
    private static Wz_Node? PartFrame(WzRoot looseRoot, string img, string action, int frameIdx) =>
        FindImgFrame(looseRoot, img, action, frameIdx) ?? (IsGhost(action) || action == SitAction ? FindStandFrame(looseRoot, img, frameIdx).node : null);

    private static string ImgId(string img) => Path.GetFileNameWithoutExtension(img);

    // The equip's stand pose frame for a frame it has no art of (a polearm on
    // a sword body): stand1 first, then stand2; a pose with fewer frames
    // repeats its last one. The frame is picked by number like FindImgFrame.
    private static (Wz_Node? node, string pose) FindStandFrame(WzRoot looseRoot, string img, int frameIdx, string? group = null)
    {
        foreach (string action in new[] { "stand1", "stand2" })
        {
            string path = group == null ? $@"{img}\{action}" : $@"{img}\{group}\{action}";
            var actionNode = WzNodeUtil.ResolveUol(looseRoot.Find(path));
            if (actionNode == null) continue;
            var frames = actionNode.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)).ToList();
            if (frames.Count == 0) continue;
            var frame = frames.FirstOrDefault(n => n.Text == frameIdx.ToString()) ?? frames[^1];
            return (WzNodeUtil.ResolveUol(frame), action);
        }
        return (null, "");
    }

    private static bool ExportCharacter(WzRoot baseRoot, WzRoot looseRoot, string outDir, string action,
        int skin = 0, string? gear = null, string? gearBeginner = null, string? hair = null, string? gearGroup = null, WzRoot? effectRoot = null)
    {
        string bodyImg = BodyImg(skin);
        string headImg = HeadImg(skin);
        string faceImg = FaceImgDefault;
        string hairImg = hair ?? HairImgDefault;
        // One gear's parts across one action: same frames, same bones, only
        // the target img's parts kept (prefix beginners feed the trash frame
        // for bones; identical bytes may rewrite beginner pngs, harmless).
        // Isolated parts equal the merged bake: bones only flow forward, so
        // the target sees exactly base + preceding beginners + its own parts.
        string tag = gear == null ? $"character skin{skin} {action}" : $"gear {ImgId(gear)} {action}";
        // loose tree (Character.wz) holds origin/map/z; png bytes live in Base _Canvas
        List<string> zNames = new();
        var zmap = baseRoot.Find("zmap.img");
        if (zmap == null || zmap.Nodes.Count == 0)
        {
            Console.WriteLine($@"{tag}: Base\zmap.img missing");
            return false;
        }
        foreach (Wz_Node z in zmap.Nodes) zNames.Add(z.Text);

        var saved = new HashSet<string>();
        var data = new CharaData();
        int missing = 0;

        // the face emotion is one node shared by all frames, not per-frame data
        var faceNode = WzNodeUtil.ResolveUol(looseRoot.Find($@"{faceImg}\default"));
        if (faceNode == null)
        {
            Console.WriteLine($"{tag}: {faceImg} node not found");
            return false;
        }

        // body/head/face/hair frames of every skin share one png folder
        string baseDir = "chara/body";

        // frames run 0,1,2... and stop at the first gap (AvatarCanvas.cs:511-522)
        for (int frameIdx = 0; ; frameIdx++)
        {
            var bodyFrame = FindImgFrame(looseRoot, bodyImg, BodyAction(action), frameIdx);
            if (bodyFrame == null)
            {
                // a real gap ends the action; a dangling frame uol is loud
                var bodyAction = WzNodeUtil.ResolveUol(looseRoot.Find($@"{bodyImg}\{BodyAction(action)}"));
                if (bodyAction?.Nodes[frameIdx.ToString()] != null)
                {
                    Console.WriteLine($"{tag} frame {frameIdx}: {bodyImg} frame uol is broken");
                    return false;
                }
                break;
            }
            if (!BodyFrameStatic(bodyImg, action, frameIdx, bodyFrame)) return false;

            var headFrame = PartFrame(looseRoot, headImg, action, frameIdx);
            if (headFrame == null)
            {
                Console.WriteLine($"{tag} frame {frameIdx}: {headImg} node not found");
                return false;
            }
            var hairFrame = PartFrame(looseRoot, hairImg, action, frameIdx);
            if (hairFrame == null)
            {
                Console.WriteLine($"{tag} frame {frameIdx}: {hairImg} node not found");
                return false;
            }

            var outFrame = new CharaFrame { Delay = Int(bodyFrame, "delay", 120) };
            if (outFrame.Delay <= 0)
            {
                Console.WriteLine($"{tag} frame {frameIdx}: {bodyImg} bad delay {outFrame.Delay}");
                return false;
            }
            var bones = new BoneSet(); // y down, feet at (0,0)
            bool face = Int(bodyFrame, "face", 1) != 0;

            // body first (it defines the neck/navel bones), then head, face, hair, gear
            var trash = gear == null ? null : new CharaFrame();
            var baseSink = gear == null ? outFrame : trash!;
            string gearDir = gear == null ? baseDir : $"chara/gear/{ImgId(gear)}";
            missing += AddFrameParts(baseRoot, baseSink, bones, ImgId(bodyImg), bodyFrame, outDir, frameIdx, saved, zNames, face, action, baseDir);
            missing += AddFrameParts(baseRoot, baseSink, bones, ImgId(headImg), headFrame, outDir, frameIdx, saved, zNames, face, action, baseDir);
            if (face) // back-facing frames drop the whole face img (AvatarCanvas.cs:1111-1117)
                missing += AddFrameParts(baseRoot, baseSink, bones, ImgId(faceImg), faceNode, outDir, frameIdx, saved, zNames, face, action, baseDir);
            missing += AddFrameParts(baseRoot, baseSink, bones, ImgId(hairImg), hairFrame, outDir, frameIdx, saved, zNames, face, action, baseDir,
                allHair: true);
            foreach (string img in CharaEquips)
            {
                if (gear == null && (img != BeginnerBoxers || IsGhost(action))) continue; // the plain body is underwear only; a ghost wears none
                bool isTarget = img == gearBeginner;
                string path = isTarget ? gear! : img;
                string? group = isTarget ? gearGroup : null;
                var equipFrame = FindImgFrame(looseRoot, path, action, frameIdx, group);
                bool fallback = false;
                if (equipFrame == null || (isTarget && equipFrame.Nodes.Count == 0 && equipFrame.Value == null))
                {
                    // equips without this art (weapon/glove climb frames) reuse
                    // their stand pose; body/head/hair stay strict above
                    fallback = true;
                    var (standFrame, pose) = FindStandFrame(looseRoot, path, frameIdx, group);
                    equipFrame = standFrame;
                    if (equipFrame == null)
                    {
                        Console.WriteLine($"{tag} frame {frameIdx}: {path} node not found");
                        return false;
                    }
                    Console.WriteLine($"{tag} frame {frameIdx}: {path} falls back to {pose}");
                }
                var sink = gear == null || isTarget ? outFrame : trash!;
                // A weapon has no ladder/rope frame: its stand art still hangs
                // on stand1's hand. Center that art on the climber's navel so
                // the weapon lies on the back; the world and preview both read
                // this baked frame.
                (int x, int y)? anchor = fallback && (action is "ladder" or "rope") && isTarget &&
                                         path.StartsWith(@"Weapon\")
                    ? bones.Find("navel")
                    : null;
                missing += AddFrameParts(baseRoot, sink, bones, ImgId(path), equipFrame, outDir, frameIdx, saved, zNames, face, action,
                    isTarget ? gearDir : baseDir, anchor);
                if (isTarget)
                {
                    if (gear!.StartsWith(@"Weapon\") && effectRoot != null && outFrame.Parts.Count > 0 && outFrame.Parts.All(p => IsPlaceholderPng(Path.Combine(outDir, p.Image))))
                        TryAddItemEff(baseRoot, effectRoot, outFrame, ImgId(gear), action, frameIdx, outDir, gearDir, saved, zNames, bones);
                    break; // later beginners add no bones the target could use
                }
            }
            if (gear != null && gearBeginner == null)
            {
                // An extra slot has no beginner part in CharaEquips. Its art
                // still hangs on the same body bones; a piece without an
                // action (face accessories) uses its default frame.
                var equipFrame = FindImgFrame(looseRoot, gear, action, frameIdx);
                if (equipFrame == null || (equipFrame.Nodes.Count == 0 && equipFrame.Value == null))
                {
                    var (standFrame, pose) = FindStandFrame(looseRoot, gear, frameIdx);
                    equipFrame = standFrame;
                    if (equipFrame == null)
                    {
                        equipFrame = WzNodeUtil.ResolveUol(looseRoot.Find($@"{gear}\default"));
                        pose = "default";
                    }
                    if (equipFrame == null)
                    {
                        Console.WriteLine($"{tag} frame {frameIdx}: {gear} node not found");
                        return false;
                    }
                    Console.WriteLine($"{tag} frame {frameIdx}: {gear} falls back to {pose}");
                }
                missing += AddFrameParts(baseRoot, outFrame, bones, ImgId(gear), equipFrame, outDir, frameIdx, saved, zNames,
                    face, action, gearDir);
                // Animated capes, hats, accessories, and weapons store only 1x1 placeholders in Character/*; their real art lives in Effect/ItemEff.img.
                if ((gear.StartsWith(@"Cape\") || gear.StartsWith(@"Cap\") || gear.StartsWith(@"Accessory\")) && effectRoot != null && outFrame.Parts.Count > 0 && outFrame.Parts.All(p => IsPlaceholderPng(Path.Combine(outDir, p.Image))))
                    TryAddItemEff(baseRoot, effectRoot, outFrame, ImgId(gear), action, frameIdx, outDir, gearDir, saved, zNames, bones);
            }

            if (outFrame.Parts.Count == 0)
            {
                Console.WriteLine($"{tag} frame {frameIdx}: no parts exported");
                return false;
            }

            // zmap lists front items first; the client draws the list in order,
            // so sort back-to-front (bigger Z first, drawn first). Stable: equal
            // Z keeps file order (the W3 glove pair shares one Z).
            outFrame.Parts = outFrame.Parts.OrderByDescending(p => p.Z).ToList();
            data.Frames.Add(outFrame);
        }

        if (data.Frames.Count == 0)
        {
            Console.WriteLine($"{tag} has no frames");
            return false;
        }

        Console.WriteLine($"{tag}: {data.Frames.Count} frames, " +
                          $"parts [{string.Join(",", data.Frames.Select(f => f.Parts.Count))}]");
        if (missing > 0)
        {
            Console.WriteLine($"  missing {tag} {missing} character part(s)");
            return false;
        }
        string jsonDir = gear == null ? Path.Combine("chara", "body") : Path.Combine("chara", "gear", ImgId(gear));
        string file = gear == null && skin != 0 ? $"{action}_s{skin}.json" : $"{action}.json";
        WriteJson(Path.Combine(outDir, jsonDir, file), data);
        return true;
    }

    // Adds the png parts of one frame node and returns how many images were missing.
    // allHair keeps both hair sets; the client chooses one set from the hat state.
    private static int AddFrameParts(WzRoot baseRoot, CharaFrame outFrame, BoneSet bones, string imgId,
        Wz_Node frame, string outDir, int frameIdx, HashSet<string> saved, List<string> zNames, bool face, string action, string pngDir,
        (int x, int y)? anchor = null, bool allHair = false, Wz_Node? underCap = null)
    {
        int missing = 0;
        foreach (Wz_Node raw in underCap == null ? frame.Nodes : frame.Nodes.Append(underCap))
        {
            // the frame names the slot (hairOverHead...); the uol target only supplies
            // the image and bones, so naming follows the raw node (AvatarCanvas.cs:749)
            string name = raw.Text;
            Wz_Node? part = WzNodeUtil.ResolveUol(raw);
            // beginner: face flag from the body frame, EarType 0, hair out;
            // a dangling part has no parent; the frame itself tells multi
            // weapons apart. Exported hair keeps both sets so the client can
            // pick the set that matches the hat.
            bool multiWeapon = (part?.ParentNode ?? frame).Nodes["weapon1"] != null;
            bool visible = allHair && IsHairPart(name) ||
                           SceneMath.PartVisible(name, face, earType: 0, hairCover: false,
                               showHairShade: false, weaponIndex: 0, multiWeapon: multiWeapon);
            if (part == null)
            {
                // 01040127 and 01040139 link prone/0/mailArm to a missing proneStab/0/mailArm; match the official client by skipping it.
                if (imgId is "01040127" or "01040139" && action == "prone" && frameIdx == 0 && name == "mailArm")
                    continue;
                // a hidden part needs no image; a visible one with a dangling uol is loud
                if (visible)
                {
                    missing++;
                    Console.WriteLine($"  character {action} frame {frameIdx}: missing {imgId} {name} image");
                }
                continue;
            }
            if (!visible) continue;

            var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, part);
            if (png == null)
            {
                // frame props (delay/face/...) carry no image; anything else is a real
                // miss. Deliberately stricter than the reference, which also skips
                // dangling uols and imageless containers without a word.
                if (part.Value is Wz_Png || part.Nodes.Count > 0)
                {
                    missing++;
                    Console.WriteLine($"  character {action} frame {frameIdx}: missing {imgId} {name} image");
                }
                continue;
            }

            string img = $"{pngDir}/{action}/{frameIdx}_{imgId}_{name}.png";
            SaveOnce(png, Path.Combine(outDir, img), saved);

            // a part without a "map" bone hangs on the root (AvatarCanvas.cs:791-794)
            var mapNode = part.Nodes["map"];
            var skin = mapNode == null ? (x: 0, y: 0) : bones.Attach(name, mapNode);

            // zmap lists front items first. A missing z lands in front of everything,
            // a numeric z maps around it (negatives go behind), and a z name that is
            // not in zmap goes behind (AvatarCanvas.cs:980-991).
            var zNode = part.Nodes["z"];
            int? zIndex = zNode?.GetValueEx<int?>(null);
            string zName = zIndex == null ? zNode?.GetValueEx<string>("") ?? "" : "";
            int z;
            if (zNode == null) z = -1;
            else if (zIndex != null) z = zIndex.Value < 0 ? zNames.Count - zIndex.Value : -1 - zIndex.Value;
            else if (zName == "") z = -1; // empty z counts as missing (AvatarCanvas.cs:980)
            else z = zNames.Contains(zName) ? zNames.IndexOf(zName) : zNames.Count;

            int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
            int partX = skin.x - ox, partY = skin.y - oy;
            if (anchor != null)
            {
                partX = anchor.Value.x - png.Width / 2;
                partY = anchor.Value.y - png.Height / 2;
            }
            outFrame.Parts.Add(new CharaPart
            {
                Image = img,
                Img = imgId,
                X = partX,
                Y = partY,
                Z = z
            });
        }
        return missing;
    }

    private static bool IsPlaceholderPng(string path)
    {
        if (!File.Exists(path)) return false;
        using var bmp = System.Drawing.Image.FromFile(path);
        return bmp.Width <= 1 && bmp.Height <= 1;
    }

    // Export an item's Effect/ItemEff.img/<id>/effect frame when Character/* holds only 1x1 placeholders.
    // Note: trailing-slash _outlink paths (e.g. ".../default/") omit the frame index; append resolved.Text to resolve them.
    private static void TryAddItemEff(WzRoot baseRoot, WzRoot effectRoot, CharaFrame outFrame, string imgId,
        string action, int frameIdx, string outDir, string gearDir, HashSet<string> saved, List<string> zNames, BoneSet bones)
    {
        if (!int.TryParse(imgId, out int id)) return;
        var eff = effectRoot.Find($@"ItemEff.img\{id}\effect");
        if (eff == null) return;
        var actionNode = WzNodeUtil.ResolveUol(eff.Nodes[action] ?? eff.Nodes["default"]);
        if (actionNode == null) return;
        var frames = actionNode.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)).ToList();
        if (frames.Count == 0) return;

        var rawFrame = frames[frameIdx % frames.Count];
        var resolved = WzNodeUtil.ResolveUol(rawFrame);
        if (resolved == null) return;
        var origin = resolved.Nodes["origin"]?.Value as Wz_Vector;
        var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, resolved);
        if (png == null && resolved.Nodes["_outlink"]?.Value is string link && link.EndsWith('/'))
        {
            var target = WzNodeUtil.ResolveLink(baseRoot, baseRoot.Find(link + resolved.Text));
            png = target?.Value as Wz_Png;
            origin ??= target?.Nodes["origin"]?.Value as Wz_Vector;
        }
        if (png == null && resolved.Nodes["_outlink"]?.Value is string effLink && effLink.EndsWith('/'))
        {
            var target = WzNodeUtil.ResolveLink(baseRoot, effectRoot.Find((effLink.StartsWith("Effect/", StringComparison.OrdinalIgnoreCase) ? effLink["Effect/".Length..] : effLink) + resolved.Text));
            png = target?.Value as Wz_Png;
            origin ??= target?.Nodes["origin"]?.Value as Wz_Vector;
        }
        if (png == null) return;

        string img = $"{gearDir}/{action}/{frameIdx}_{imgId}_effect.png";
        SaveOnce(png, Path.Combine(outDir, img), saved);
        object? zVal = actionNode.Nodes["z"]?.Value ?? eff.Nodes["z"]?.Value;
        int z;
        if (zVal is string zName)
        {
            int zIdx = zNames.IndexOf(zName);
            z = zIdx >= 0
                ? zIdx
                : int.TryParse(zName, out int effZ)
                    ? (effZ < 0 ? zNames.Count + 10 : -10)
                    : -10;
        }
        else
        {
            int effZ = Int(actionNode, "z", Int(eff, "z", -2));
            z = effZ < 0 ? zNames.Count + 10 : -10; // behind body for negative ItemEff z, in front for non-negative
        }
        int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
        // Effect/ItemEff pos == 1 always anchors to the brow bone (matching WzComparerR2/WzComparerR2.Avatar/Entry.cs:379,392-406);
        // pos == 0 / omitted anchors to feet (0, 0).
        int pos = Int(actionNode, "pos", Int(eff, "pos", 0));
        (int x, int y) anchor = pos == 1 ? bones.Find("brow") ?? bones.Find("head") ?? (0, 0) : (0, 0);
        outFrame.Parts.Clear();
        outFrame.Parts.Add(new CharaPart
        {
            Image = img,
            Img = imgId,
            X = anchor.x - ox,
            Y = anchor.y - oy,
            Z = z
        });
    }

    private static bool IsHairPart(string name) =>
        name is "hairOverHead" or "backHairOverCape" or "backHair" or "hair" or "backHairBelowCap";

    // Bone tree of one animation frame. Mirrors AvatarCanvas.CreateBone/AppendBone.
    private sealed class BoneSet
    {
        private readonly Dictionary<string, (string? parent, int x, int y)> _nodes = new();

        private (int x, int y) Abs(string name)
        {
            var (parent, x, y) = _nodes[name];
            while (parent != null)
            {
                var p = _nodes[parent];
                x += p.x;
                y += p.y;
                parent = p.parent;
            }
            return (x, y);
        }

        public (int x, int y)? Find(string name) => _nodes.ContainsKey(name) ? Abs(name) : null;

        // Returns where the part's image anchor lands. Bones come from the part's
        // "map" node: the first entry is the bone the image hangs on, the rest are
        // joints that other parts (head, hair, face) attach to.
        public (int x, int y) Attach(string partName, Wz_Node mapNode)
        {
            string? cascadeParent = null;
            (int x, int y) skin = default; // empty map stays at root (reference drops it; ours shows it)
            bool first = true;

            foreach (Wz_Node boneNode in mapNode.Nodes)
            {
                if (boneNode.Text == "muzzle") continue; // skipped by the reference too (AvatarCanvas.cs:776)
                if (boneNode.Value is not Wz_Vector v) continue; // skip non-vector map entries (e.g. Wz_Convex particle regions)
                string name = boneNode.Text;

                if (first)
                {
                    first = false;
                    if (_nodes.ContainsKey(name)) // shared bone: hang on a joint at -map
                    {
                        string joint = "@" + name + "_" + partName;
                        _nodes[joint] = (name, -v.X, -v.Y);
                        cascadeParent = joint;
                        skin = Abs(joint);
                    }
                    else // new bone at +map, image offset cancels it out
                    {
                        _nodes[name] = (null, v.X, v.Y);
                        cascadeParent = null;
                        skin = (0, 0);
                    }
                }
                else
                {
                    _nodes[name] = (cascadeParent, v.X, v.Y);
                }
            }
            return skin;
        }
    }

    // Poses are baked static; a body frame carrying flip/move/rotate fails the
    // export (no W4 action uses them). Only the body frame is checked: the
    // reference plays these from the body action alone (AvatarCanvas.cs:617), ignoring other imgs' values.
    private static bool BodyFrameStatic(string bodyImg, string action, int frameIdx, Wz_Node frame)
    {
        var move = frame.Nodes["move"]?.GetValueEx<Wz_Vector>(new Wz_Vector(0, 0));
        int mx = move?.X ?? 0, my = move?.Y ?? 0;
        if (Int(frame, "flip") == 0 && Int(frame, "rotate") == 0 && mx == 0 && my == 0)
            return true;
        Console.WriteLine($"character {action} frame {frameIdx}: {bodyImg} has flip/move/rotate");
        return false;
    }
}
