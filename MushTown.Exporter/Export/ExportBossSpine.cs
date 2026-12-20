using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Boss Spine rigs (2.1 binary): write our rig json plus content-hashed page
// pngs. Only the ids listed here are exported; 8800102 is the Chaotic Zakum
// final body. The WZ pages and skeleton can be plain nodes or Uol links.
// phaseAtlas pages are extra textures for an atlas page, not atlas pages of
// their own: each follows its _outlink and records the page it replaces.
public static partial class Export
{
    public static readonly int[] BossSpineIds = { 8800102 };

    public static bool RunBossSpine(string id, string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        if (id == "all")
        {
            foreach (int mobId in BossSpineIds)
                if (!ExportBossSpine(baseRoot, str, mobId, outDir)) return false;
            return true;
        }
        if (!int.TryParse(id, out int parsed) || !BossSpineIds.Contains(parsed))
        {
            Console.WriteLine($"spineboss: unsupported id '{id}' (known: {string.Join(", ", BossSpineIds)})");
            return false;
        }
        return ExportBossSpine(baseRoot, str, parsed, outDir);
    }

    public static bool ExportBossSpine(WzRoot baseRoot, WzRoot str, int mobId, string outDir)
    {
        var mob = baseRoot.Find($"Mob/{mobId}.img");
        if (mob == null)
        {
            Console.WriteLine($"spineboss {mobId}: mob image missing");
            return false;
        }
        var info = mob.Nodes["info"];
        if (info?.Nodes["skeleton"]?.GetValueEx<int>(0) != 1)
        {
            Console.WriteLine($"spineboss {mobId}: not a Spine mob (info/skeleton != 1)");
            return false;
        }
        var atlasNode = mob.Nodes.Cast<Wz_Node>().FirstOrDefault(n => n.Text.EndsWith(".atlas", StringComparison.OrdinalIgnoreCase));
        if (WzNodeUtil.ResolveUol(atlasNode)?.Value is not string atlasText)
        {
            Console.WriteLine($"spineboss {mobId}: atlas missing");
            return false;
        }
        string stem = Path.GetFileNameWithoutExtension(atlasNode!.Text);
        var skeletonNode = WzNodeUtil.ResolveUol(mob.Nodes[stem] ?? mob.Nodes[stem + ".skel"]);
        if (skeletonNode?.Value is not IMapleStoryBlob blob)
        {
            Console.WriteLine($"spineboss {mobId}: binary skeleton '{stem}' missing");
            return false;
        }
        byte[] skel = new byte[blob.Length];
        blob.CopyTo(skel, 0);

        var atlas = Atlas.Parse(atlasText);
        SkelReader21.Result result;
        try
        {
            result = SkelReader21.Read(skel, atlas);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            Console.WriteLine($"spineboss {mobId}: {ex.Message}");
            return false;
        }
        var data = result.Data;
        data.NoFlip = info!.Nodes["noFlip"]?.GetValueEx<int>(0) != 0;
        foreach (var action in mob.Nodes.Cast<Wz_Node>())
        {
            if (action.Nodes["aniName"]?.Value is not string aniName) continue;
            if (!data.Animations.ContainsKey(aniName))
            {
                Console.WriteLine($"spineboss {mobId}: action '{action.Text}' targets missing animation '{aniName}'");
                return false;
            }
            data.Actions[action.Text] = aniName;
        }

        string dir = Path.Combine(outDir, "spineboss", mobId.ToString());
        Directory.CreateDirectory(dir);
        var saved = new HashSet<string>();
        for (int i = 0; i < atlas.Pages.Count; i++)
        {
            var page = atlas.Pages[i];
            var pageNode = mob.Nodes[page.Name] ?? baseRoot.Find($"Mob/_Canvas/{mobId}.img/{page.Name}");
            if (pageNode == null)
            {
                Console.WriteLine($"spineboss {mobId}: page '{page.Name}' missing");
                return false;
            }
            var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, pageNode);
            if (png == null)
            {
                Console.WriteLine($"spineboss {mobId}: page '{page.Name}' has no image");
                return false;
            }
            data.Pages[i].Name = SaveHashedPage(png, dir, saved);
        }
        var phasePages = new List<string>();
        foreach (var group in mob.Nodes["phaseAtlas"]?.Nodes.Cast<Wz_Node>() ?? Enumerable.Empty<Wz_Node>())
        {
            int pageIndex = atlas.Pages.FindIndex(p => p.Name == group.Text);
            if (pageIndex < 0)
            {
                Console.WriteLine($"spineboss {mobId}: phaseAtlas/{group.Text} has no atlas page");
                return false;
            }
            foreach (var variant in group.Nodes.Cast<Wz_Node>())
            {
                var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, variant);
                if (png == null)
                {
                    Console.WriteLine($"spineboss {mobId}: phaseAtlas/{group.Text}/{variant.Text} has no image");
                    return false;
                }
                data.PhasePages.Add(new SpineRigPhasePage
                {
                    Key = variant.Text,
                    Page = pageIndex,
                    Name = SaveHashedPage(png, dir, saved),
                });
                phasePages.Add($"{group.Text}/{variant.Text}");
            }
        }
        WriteJson(Path.Combine(dir, "rig.json"), data);
        string mobName = str.Find($@"Mob.img\{mobId}\name")?.GetValueEx<string>("") ?? "";
        if (mobName == "")
        {
            Console.WriteLine($"spineboss {mobId}: has no String name");
            return false;
        }
        string idle = data.Actions.ContainsKey("stand") ? "stand" : data.Actions.ContainsKey("move") ? "move" : "";
        if (idle == "")
        {
            Console.WriteLine($"spineboss {mobId}: has neither stand nor move");
            return false;
        }
        var mobData = new MobData
        {
            MobId = mobId,
            Name = mobName,
            Level = Int(info, "level", 0),
            ElemAttr = info.Nodes["elemAttr"]?.GetValueEx<string>("") ?? "",
            MaxHp = Int(info, "maxHP", 0),
            MaxMp = Int(info, "maxMP", 0),
            Def = Int(info, "PDRate", 0) / 100.0,
            Exp = Int(info, "exp", 0),
            Acc = Int(info, "acc", 0),
            Touch = Int(info, "PADamage", 0),
            Speed = 100 + Int(info, "speed", 0),
            Aggro = 0, // bosses stand their ground; no chase range
            Boss = Int(info, "boss", 0) != 0,
            Spine = new MobSpine
            {
                Rig = $"spineboss/{mobId}/rig.json",
                Actions = new Dictionary<string, string>(data.Actions),
                Idle = idle,
                Width = data.Width,
                Height = data.Height,
                NoFlip = data.NoFlip,
                Looks = new List<string> { "" }.Concat(data.PhasePages.Select(p => p.Key).Distinct()).ToList(),
            },
        };
        WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), mobData);

        int regions = 0, meshes = 0, skinned = 0, boxes = 0;
        foreach (var bySlot in data.Skins.Values)
            foreach (var attachments in bySlot.Values)
                foreach (var attachment in attachments.Values)
                {
                    switch (attachment.Type)
                    {
                        case 0: regions++; break;
                        case 1: boxes++; break;
                        case 2: meshes++; break;
                        case 3: skinned++; break;
                    }
                }
        Console.WriteLine($"spineboss {mobId}: 2.1 {result.Version} hash {result.Hash}, bones {data.Bones.Count}, slots {data.Slots.Count}, pages {data.Pages.Count}, phase pages {data.PhasePages.Count}, skins {data.Skins.Count}, animations {data.Animations.Count}, actions {data.Actions.Count}, events {data.Events.Count}, ik {data.Ik.Count}, regions {regions}, meshes {meshes}, skinnedMeshes {skinned}, boxes {boxes}, width {data.Width}, height {data.Height}, noFlip {(data.NoFlip ? 1 : 0)}");
        if (phasePages.Count > 0)
            Console.WriteLine($"spineboss {mobId}: phase pages " + string.Join(", ", phasePages));
        Console.WriteLine($"spineboss {mobId}: animations " + string.Join(", ", data.Animations.Select(a => $"{a.Key}={a.Value.Duration:0.###}")));
        Console.WriteLine($"spineboss {mobId}: actions " + string.Join(", ", data.Actions.Select(a => $"{a.Key}={a.Value}")));
        Console.WriteLine($"spineboss {mobId}: mob {mobName}: hp {mobData.MaxHp}, level {mobData.Level}, idle {idle}, size {data.Width}x{data.Height}, noFlip {(data.NoFlip ? 1 : 0)}, looks [{string.Join(", ", mobData.Spine.Looks.Select(k => k == "" ? "main" : k))}]");
        return true;
    }
}
