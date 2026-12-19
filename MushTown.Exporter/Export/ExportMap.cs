using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Map exports: the map list, link checks, and one map's full json + art.
public static partial class Export
{
    // W6 exports the Maple Island chain. Every map must resolve here: WZ dir
    // rule is not id/1e8, so FindMapImg searches Map0..Map9.
    private static readonly int[] MapIds = ExportList.Load("maps");

    // The margins of the official camera bounds: the x range sits 10 px
    // inside the ground and the top 360 px above the top foothold. The
    // bottom margin varies in the official data (the art decides it), we
    // take 190 px.
    private const int VrSideMargin = 10, VrTopMargin = 360, VrBottomMargin = 190;

    // The children of back are named 0..N and that number is the draw order (the back with the lower number is drawn first). The WZ file does not store
    // them in that order in the Erda maps (450001000, 450001010: 0 1 2 7 8 ... 4 6 3 5), so the order of the children is not the order of the numbers.
    // (The tile and obj nodes of many maps are not in number order either; they keep the file order, the tie of equal z, as before.)
    private static IEnumerable<Wz_Node> BackByIndex(Wz_Node list) => list.Nodes.OrderBy(n => int.Parse(n.Text, CultureInfo.InvariantCulture));

    // A WZ name can end in a space (Obj/houseTC/house5/elevator on 220000000). Windows strips the space from a
    // directory name, so GDI+ could not save the file under the name with the space. The json uses the stripped
    // name, the same one Windows would open.
    private static string PathPart(string name) => name.TrimEnd(' ', '.');

    // The Wheel of Destiny effect is always on: each normal spawn point is
    // exported as three points on the same platform, 100 px apart. A narrow
    // platform shortens the gap; the three points move as one group inside
    // the platform. Bosses keep their one original point.
    private const int SpawnSpreadPx = 100;

    // Zakum's entry map: its left door is the official way back to the map
    // the player came from. The Zakum Crush sign is an event leftover.
    private const int ZakumEntryMap = 211042300, ZakumCrushNpc = 9000453;

    // One WZ life entry: a Boss stays one point (no spread), a normal mob
    // gets the three-point spread. Null when a Boss point is already used, or
    // when the normal mob cannot be spread.
    public static List<LifeItem>? LifePoints(WzRoot root, List<FootholdItem> footholds, int mobId, int x, int y,
        int reach, HashSet<(int X, int Y)> used)
    {
        if (IsBossMob(root, mobId))
        {
            if (used.Contains((x, y))) return null;
            return new List<LifeItem> { new() { MobId = mobId, X = x, Cy = y } };
        }
        return SpreadLife(footholds, mobId, x, y, reach, used);
    }

    // The three spawn points for one normal WZ life entry. The original X/Y is
    // the feet point on the platform; each new point recomputes Y by walking
    // the same platform. The wall check uses the original feet height, not each
    // target point's height, so it may miss a wall on a slope. Returns null
    // when the platform cannot hold three different X or no group is free.
    public static List<LifeItem>? SpreadLife(List<FootholdItem> footholds, int mobId, int x, int y, int reach,
        HashSet<(int X, int Y)> used)
    {
        var (left, right) = SceneMath.PlatformSpan(footholds, x, y, reach);
        int width = right - left;
        int d = Math.Min(SpawnSpreadPx, width / 2);
        if (d < 1) return null;
        int lo = left + d, hi = right - d;
        int wanted = Math.Clamp(x, lo, hi);
        int maxDelta = Math.Max(wanted - lo, hi - wanted);
        for (int delta = 0; delta <= maxDelta; delta++)
        {
            foreach (int center in delta == 0 ? new[] { wanted } : new[] { wanted + delta, wanted - delta })
            {
                if (center < lo || center > hi) continue;
                var points = new List<LifeItem>(3);
                bool ok = true;
                foreach (int targetX in new[] { center - d, center, center + d })
                {
                    if (SceneMath.StopBeforeWall(footholds, x, targetX, y) != targetX)
                    {
                        ok = false;
                        break;
                    }
                    int? ty = WalkY(footholds, x, y, targetX);
                    if (ty == null || used.Contains((targetX, ty.Value)))
                    {
                        ok = false;
                        break;
                    }
                    points.Add(new LifeItem { MobId = mobId, X = targetX, Cy = ty.Value });
                }
                if (ok) return points;
            }
        }
        return null;
    }

    // The ground Y at targetX, walking there one pixel at a time from (x,y) with
    // the same StepTo rule the mobs use (a ledge or a gap ends the walk). Null
    // when targetX is not on the same platform.
    private static int? WalkY(List<FootholdItem> footholds, int x, int y, int targetX)
    {
        var start = SceneMath.StepTo(footholds, x, y);
        if (start == null) return null;
        int dir = Math.Sign(targetX - x);
        int gx = x, gy = SceneMath.FootholdY(start, x);
        while (gx != targetX)
        {
            var step = SceneMath.StepTo(footholds, gx + dir, gy);
            if (step == null) return null;
            gx += dir;
            gy = SceneMath.FootholdY(step, gx);
        }
        return gy;
    }

    // Every portal with a real target must land on a portal name that exists
    // there ( Tn matches the target's Pn ). The target map is always exported:
    // ExportMap drops every door to a map that is not in MapIds, and Run stops
    // when any listed map fails to export.
    private static bool VerifyLinks(Dictionary<int, MapData> maps)
    {
        foreach (var map in maps.Values)
        {
            if (!maps.ContainsKey(map.Info.ReturnMap))
            {
                Console.WriteLine($"map {map.MapId}: return map {map.Info.ReturnMap} not exported");
                return false;
            }
            foreach (var p in map.Portals)
            {
                if (p.Tm == PortalRules.NoTarget) continue;
                var target = maps[p.Tm];
                // arrival lands on the ground at/below the target portal (top00/top0
                // platforms sit ~1px above their portal point, so look from y - ArrivalLookUp)
                var land = target.Portals.FirstOrDefault(q => q.Pn == p.Tn);
                if (land == null)
                {
                    Console.WriteLine($"map {map.MapId} portal {p.Pn}: target portal '{p.Tn}' missing on map {p.Tm}");
                    return false;
                }
                if (SceneMath.ArrivalGround(target.Footholds, land.X, land.Y) == null)
                {
                    Console.WriteLine($"map {map.MapId} portal {p.Pn}: no ground below '{p.Tn}' on map {p.Tm}");
                    return false;
                }
            }
        }
        return true;
    }

    // ---------- map ----------

    // img file names are zero-padded (000010000.img); the MapN dir is not
    // derivable from the id, so search all ten.
    private static Wz_Node? FindMapImg(WzRoot root, int mapId)
    {
        for (int n = 0; n <= 9; n++)
        {
            var node = root.Find($@"Map\Map\Map{n}\{mapId:D9}.img");
            if (node != null) return node;
        }
        return null;
    }

    // Portal art, same source as the simulator (MapData.cs:840): game art by
    // type name (7 looks like 2), image 0 means "default". A portalContinue
    // node holds the loop, else the frames sit directly under the node (the
    // simulator's start/exit states are skipped: the loop always shows).
    private static bool ExportPortalArt(WzRoot root, int mapId, Wz_Node p, PortalItem item, string outDir, HashSet<string> saved)
    {
        int pt = Int(p, "pt");
        if (pt == 1) return true; // hidden portal: no art is drawn, the map link still works
        string? type = pt switch { 2 => "pv", 7 => "pv", 10 => "ph", _ => null };
        if (type == null)
        {
            Console.WriteLine($"map {mapId} portal {item.Pn}: live type {pt} has no art rule");
            return false;
        }
        if (Int(p, "delay") != 0 || Int(p, "onlyOnce") != 0)
        {
            Console.WriteLine($"map {mapId} portal {item.Pn}: delay/onlyOnce portals are not supported");
            return false;
        }
        int image = Int(p, "image");
        string img = image == 0 ? "default" : image.ToString();
        var node = root.Find($@"Map\MapHelper.img\portal\game\{type}\{img}");
        if (node == null)
        {
            Console.WriteLine($"map {mapId} portal {item.Pn}: portal art {type}/{img} not found");
            return false;
        }
        var frames = node.Nodes["portalContinue"] ?? node;
        for (int i = 0; ; i++)
        {
            var f = frames.Nodes[i.ToString()];
            if (f == null) break;
            var (png, origin) = WzNodeUtil.ReadCanvas(root, f);
            if (png == null)
            {
                Console.WriteLine($"map {mapId} portal {item.Pn}: portal art {type}/{img} frame {i} has no png");
                return false;
            }
            string path = $"portal/{type}/{img}/{i}.png";
            SaveOnce(png, Path.Combine(outDir, path), saved);
            int delay = Int(f, "delay", 100);
            if (delay <= 0)
            {
                Console.WriteLine($"map {mapId} portal {item.Pn}: portal art {type}/{img} frame {i} bad delay {delay}");
                return false;
            }
            item.Frames.Add(new PortalFrame { Image = path, Dx = -(origin?.X ?? 0), Dy = -(origin?.Y ?? 0), Delay = delay });
        }
        if (item.Frames.Count == 0)
        {
            Console.WriteLine($"map {mapId} portal {item.Pn}: portal art {type}/{img} has no frames");
            return false;
        }
        return true;
    }

    // The map's image and its info node. Prints the problem and returns
    // false when the map or the info node is missing.
    private static bool MapNodes(WzRoot root, int mapId, [NotNullWhen(true)] out Wz_Node? scene, [NotNullWhen(true)] out Wz_Node? info)
    {
        scene = FindMapImg(root, mapId);
        if (scene == null)
        {
            Console.WriteLine($"map {mapId} not found");
            info = null;
            return false;
        }
        info = scene.Nodes["info"];
        if (info == null)
        {
            Console.WriteLine($"map {mapId}: info node not found");
            return false;
        }
        return true;
    }

    // The map's track (info/bgm). Prints the problem and returns "" when the
    // string is missing.
    private static string MapBgm(Wz_Node info, int mapId)
    {
        string bgm = Str(info, "bgm");
        if (bgm == "")
        {
            Console.WriteLine($"map {mapId}: info/bgm missing");
            return "";
        }
        return bgm;
    }

    // The camera bounds of the map: the official info node has them for most
    // maps. Some maps have none at all (1000002 in our set); then the box
    // of all the footholds plus the margins of the official maps is the
    // bound, or the camera is pinned and the top of the art is cut off. A
    // partial set of bounds is a broken data shape: fail loud. The four
    // numbers are the world bounds too: the player is clamped to
    // VrLeft..VrRight and falls out of the map at VrBottom, so they must be
    // a real box.
    private static bool CameraBounds(Wz_Node info, MapData map, int mapId)
    {
        MapInfo bounds = map.Info;
        // The four camera bounds of the official node, in the order they are
        // read below: left, top, right, bottom.
        string[] vrNames = { "VRLeft", "VRTop", "VRRight", "VRBottom" };
        int vrCount = vrNames.Count(vr => info.Nodes[vr] != null);
        if (vrCount == 0)
        {
            // The spawn check of the caller proved that the list is not empty.
            int minX = map.Footholds.Min(f => Math.Min(f.X1, f.X2));
            int maxX = map.Footholds.Max(f => Math.Max(f.X1, f.X2));
            int minY = map.Footholds.Min(f => Math.Min(f.Y1, f.Y2));
            int maxY = map.Footholds.Max(f => Math.Max(f.Y1, f.Y2));
            bounds.VrLeft = minX + VrSideMargin;
            bounds.VrRight = maxX - VrSideMargin;
            bounds.VrTop = minY - VrTopMargin;
            bounds.VrBottom = maxY + VrBottomMargin;
            Console.WriteLine($"map {mapId}: no official camera bounds, using the ground box " +
                $"{bounds.VrLeft},{bounds.VrTop}-{bounds.VrRight},{bounds.VrBottom}");
        }
        else if (vrCount < 4)
        {
            Console.WriteLine($"map {mapId}: the official camera bounds are broken ({vrCount} of 4)");
            return false;
        }
        else
        {
            bounds.VrLeft = Int(info, vrNames[0]);
            bounds.VrTop = Int(info, vrNames[1]);
            bounds.VrRight = Int(info, vrNames[2]);
            bounds.VrBottom = Int(info, vrNames[3]);
        }
        if (bounds.VrRight <= bounds.VrLeft || bounds.VrBottom <= bounds.VrTop)
        {
            Console.WriteLine($"map {mapId}: the camera bounds are not a box " +
                $"({bounds.VrLeft},{bounds.VrTop}-{bounds.VrRight},{bounds.VrBottom})");
            return false;
        }
        return true;
    }

    private static MapData? ExportMap(WzRoot root, int mapId, string outDir, HashSet<string> saved)
    {
        if (!MapNodes(root, mapId, out var scene, out var info)) return null;

        var map = new MapData { MapId = mapId };

        // info
        map.Info.Bgm = MapBgm(info, mapId);
        if (map.Info.Bgm == "") return null;
        map.Info.BarrierArc = Int(info, "barrierArc", 0);
        map.Info.ReturnMap = Int(info, "returnMap", 0);
        if (map.Info.ReturnMap == 0 || map.Info.ReturnMap == 999999999)
        {
            Console.WriteLine($"map {mapId}: info/returnMap is {map.Info.ReturnMap}, no town to revive in");
            return null;
        }

        // miniMap: the canvas plus the world rect it covers. A map whose WZ has no
        // miniMap node (410007601, 993277350) exports an empty MiniMap: the client
        // skips drawing the minimap, no placeholder image is made.
        var mm = scene.Nodes["miniMap"];
        if (mm == null)
        {
            Console.WriteLine($"map {mapId}: no miniMap node, exporting an empty minimap");
        }
        else
        {
            var (mmpng, _) = WzNodeUtil.ReadCanvas(root, mm.Nodes["canvas"]);
            if (mmpng == null)
            {
                Console.WriteLine($"map {mapId}: miniMap canvas missing");
                return null;
            }
            string mmpath = $"minimap/{mapId}.png";
            SaveOnce(mmpng, Path.Combine(outDir, mmpath), saved);
            map.MiniMap.Image = mmpath;
            map.MiniMap.Width = Int(mm, "width");
            map.MiniMap.Height = Int(mm, "height");
            map.MiniMap.CenterX = Int(mm, "centerX");
            map.MiniMap.CenterY = Int(mm, "centerY");
            map.MiniMap.ArtW = mmpng.Width;
            map.MiniMap.ArtH = mmpng.Height;
            map.MiniMap.Mark = info.Nodes["mapMark"]?.GetValueEx<string>("") ?? ""; // ?. runs no default on a missing node
            if (map.MiniMap.Width <= 0 || map.MiniMap.Height <= 0)
            {
                Console.WriteLine($"map {mapId}: miniMap has a bad rect");
                return null;
            }
        }

        // spawn portal: node "0" ("sp") when it has tm == NoTarget, else the first
        // portal in file order with tm == NoTarget
        var portalNode = scene.Nodes["portal"];
        Wz_Node? spawnPortal = portalNode?.Nodes["0"];
        if (spawnPortal == null || Int(spawnPortal, "tm") != PortalRules.NoTarget)
        {
            spawnPortal = null;
            if (portalNode != null)
                foreach (Wz_Node p in portalNode.Nodes)
                    if (Int(p, "tm") == PortalRules.NoTarget) { spawnPortal = p; break; }
        }
        if (spawnPortal == null)
        {
            Console.WriteLine($"map {mapId}: no spawn portal (tm == {PortalRules.NoTarget})");
            return null;
        }
        int spawnX = Int(spawnPortal, "x"), spawnY = Int(spawnPortal, "y");
        map.Info.SpawnX = spawnX;
        map.Info.SpawnY = spawnY;

        // footholds: flatten to segments; Layer is the top-level group number
        var fh = scene.Nodes["foothold"];
        if (fh != null)
        {
            foreach (Wz_Node group in fh.Nodes)
            {
                if (!int.TryParse(group.Text, out int layer)) continue;
                foreach (Wz_Node sub in WzRoot.Walk(group))
                {
                    if (sub.Nodes["x1"] == null) continue;
                    map.Footholds.Add(new FootholdItem
                    {
                        X1 = Int(sub, "x1"),
                        Y1 = Int(sub, "y1"),
                        X2 = Int(sub, "x2"),
                        Y2 = Int(sub, "y2"),
                        Layer = layer
                    });
                }
            }
        }

        // ground under spawn: foothold covering spawnX, below the portal, closest to its y
        int? groundY = SceneMath.SpawnGroundY(map.Footholds, spawnX, spawnY);
        if (groundY == null)
        {
            Console.WriteLine($"map {mapId}: no foothold under spawn x={spawnX}");
            return null;
        }
        else
        {
            map.Info.SpawnY = groundY.Value;
            Console.WriteLine($"map {mapId}: spawn ground y={groundY.Value}");
        }

        if (!CameraBounds(info, map, mapId)) return null;

        // portals + ladders (cross-map Tn links are verified after all maps load)
        if (portalNode != null)
            foreach (Wz_Node p in portalNode.Nodes)
            {
                int tm = Int(p, "tm");
                // The soft failures: a door to a map we do not export, or to a portal of this same map that
                // the WZ lacks (450001000 PH00 -> PH01), is dropped so no dead door stays. Any other
                // bad link still fails in VerifyLinks.
                if (tm != PortalRules.NoTarget && !MapIds.Contains(tm))
                {
                    Console.WriteLine($"map {mapId} portal {Str(p, "pn")}: target map {tm} is not exported, portal dropped");
                    continue;
                }
                if (tm == mapId && !portalNode.Nodes.Cast<Wz_Node>().Any(q => Str(q, "pn") == Str(p, "tn")))
                {
                    Console.WriteLine($"map {mapId} portal {Str(p, "pn")}: target portal '{Str(p, "tn")}' is not on this map, portal dropped");
                    continue;
                }
                var item = new PortalItem
                {
                    Pn = Str(p, "pn"),
                    Pt = Int(p, "pt"),
                    X = Int(p, "x"),
                    Y = Int(p, "y"),
                    Tm = tm,
                    Tn = Str(p, "tn"),
                    Return = mapId == ZakumEntryMap && Str(p, "pn") == "west00"
                };
                if ((item.Return || item.Tm != PortalRules.NoTarget) && !ExportPortalArt(root, mapId, p, item, outDir, saved))
                    return null;
                map.Portals.Add(item);
            }
        var ladderNode = scene.Nodes["ladderRope"];
        if (ladderNode != null)
            foreach (Wz_Node l in ladderNode.Nodes)
                map.Ladders.Add(new LadderItem
                {
                    X = Int(l, "x"),
                    Y1 = Int(l, "y1"),
                    Y2 = Int(l, "y2"),
                    Ladder = Int(l, "l") != 0
                });

        // life: mob spawn points and NPC placements (hide=1 skips: quest
        // phantoms). Ids come zero-padded ("0100000"), so parse them; every
        // mob must be exported, NPC art follows after the maps. Each normal
        // spawn becomes three points on the same platform; a Boss stays one
        // point (see LifePoints).
        var lifeNode = scene.Nodes["life"];
        var usedLife = new HashSet<(int X, int Y)>();
        if (lifeNode != null)
            foreach (Wz_Node l in lifeNode.Nodes)
            {
                if (Str(l, "type") == "m")
                {
                    if (!int.TryParse(Str(l, "id"), out int mobId) || !Mobs.ContainsKey(mobId))
                    {
                        Console.WriteLine($"map {mapId}: bad or unexported life mob '{Str(l, "id")}'");
                        return null;
                    }
                    int x = Int(l, "x"), cy = Int(l, "cy");
                    int reach = Math.Max(Math.Abs(x - map.Info.VrLeft), Math.Abs(map.Info.VrRight - x)) + 1;
                    var points = LifePoints(root, map.Footholds, mobId, x, cy, reach, usedLife);
                    if (points == null)
                    {
                        if (IsBossMob(root, mobId))
                            Console.WriteLine($"map {mapId}: duplicate Life point for boss mob {mobId} at ({x},{cy})");
                        else
                        {
                            var (left, right) = SceneMath.PlatformSpan(map.Footholds, x, cy, reach);
                            Console.WriteLine($"map {mapId}: cannot spread life mob {mobId} at ({x},{cy}) on platform [{left},{right}] ({right - left + 1} px)");
                        }
                        return null;
                    }
                    map.Life.AddRange(points);
                    foreach (var p in points) usedLife.Add((p.X, p.Cy));
                }
                else if (Str(l, "type") == "n")
                {
                    if (Int(l, "hide") != 0) continue;
                    if (!int.TryParse(Str(l, "id"), out int npcId))
                    {
                        Console.WriteLine($"map {mapId}: bad life npc '{Str(l, "id")}'");
                        return null;
                    }
                    if (mapId == ZakumEntryMap && npcId == ZakumCrushNpc) continue;
                    map.Npcs.Add(new NpcSpawn { NpcId = npcId, X = Int(l, "x"), Cy = Int(l, "cy"), FacingRight = Int(l, "f") != 0 });
                }
            }

        int missing = 0;     // an image we should have read but could not: export fails
        int unsupported = 0; // Spine/ani node: has no png by design, only printed

        // back
        var back = scene.Nodes["back"];
        if (back != null)
        {
            foreach (Wz_Node b in BackByIndex(back))
            {
                string no = Str(b, "no");
                string bS = Str(b, "bS");
                if (bS == "") continue; // a blank placeholder entry (no background set)
                // Spine backgrounds (ani 2, the node lives in Back\{bS}.img\spine):
                // the client draws no Spine map background yet, skip like an
                // unsupported obj (no png by design, only printed)
                if (Int(b, "ani") == 2)
                {
                    unsupported++;
                    Console.WriteLine($"  unsupported Back/{bS}.img/spine/{no} (spine background)");
                    continue;
                }
                // ani backs keep frames under ani\{no}; like objs, W6 freezes frame 0
                // (the back\{no} node is a 1x1 placeholder, not a frame)
                bool ani = Int(b, "ani") != 0;
                string path = ani
                    ? $@"Map\Back\{bS}.img\ani\{no}\0"
                    : $@"Map\Back\{bS}.img\back\{no}";
                var (png, origin) = WzNodeUtil.ReadCanvas(root, root.Find(path));
                if (png == null) { missing++; Console.WriteLine($"  missing {path}"); continue; }
                // png paths mirror the WZ tree (back/{set}/{no}, back/{set}/ani/{no}), so one file per
                // source node and no clashes between sets sharing a number
                string img = ani ? $"back/{PathPart(bS)}/ani/{PathPart(no)}.png" : $"back/{PathPart(bS)}/{PathPart(no)}.png"; // an ani back and a plain back of the same number are two pictures
                SaveOnce(png, Path.Combine(outDir, img), saved);
                int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
                bool flip = Int(b, "f") != 0;
                map.Backs.Add(new BackItem
                {
                    // flipping mirrors the image inside its rectangle, so the anchor
                    // moves to the other edge of it (MeshBatcher.cs:123)
                    X = Int(b, "x") - (flip ? png.Width - ox : ox),
                    Y = Int(b, "y") - oy,
                    Image = img,
                    Front = Int(b, "front") != 0,
                    Flip = flip,
                    Type = Int(b, "type"),
                    Cx = Int(b, "cx"),
                    Cy = Int(b, "cy"),
                    Rx = Int(b, "rx"),
                    Ry = Int(b, "ry")
                });
            }
        }

        // layers: tiles + objs
        foreach (Wz_Node layer in scene.Nodes)
        {
            if (!int.TryParse(layer.Text, out int layerNo)) continue;

            string tS = Str(layer.Nodes["info"], "tS");

            var tileNode = layer.Nodes["tile"];
            if (tileNode != null && tS.Length > 0)
            {
                foreach (Wz_Node t in tileNode.Nodes)
                {
                    int x = Int(t, "x"), y = Int(t, "y");
                    string u = Str(t, "u"), no = Str(t, "no");
                    string path = $@"Map\Tile\{tS}.img\{u}\{no}";
                    var node = root.Find(path);
                    var (png, origin) = WzNodeUtil.ReadCanvas(root, node);
                    if (png == null) { missing++; Console.WriteLine($"  missing {path}"); continue; }
                    string img = $"tiles/{PathPart(tS)}/{PathPart(u)}/{PathPart(no)}.png";
                    SaveOnce(png, Path.Combine(outDir, img), saved);
                    int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
                    map.Tiles.Add(new TileItem
                    {
                        X = x - ox,
                        Y = y - oy,
                        Image = img,
                        Layer = layerNo,
                        Z = Int(WzNodeUtil.ResolveUol(node), "z")
                    });
                }
            }
            else if (tileNode != null && tileNode.Nodes.Count > 0)
            {
                missing++;
                Console.WriteLine($"  missing layer {layerNo}: {tileNode.Nodes.Count} tile(s) but no info/tS");
            }

            var objNode = layer.Nodes["obj"];
            if (objNode != null)
            {
                foreach (Wz_Node o in objNode.Nodes)
                {
                    string oS = Str(o, "oS"), l0 = Str(o, "l0"), l1 = Str(o, "l1"), l2 = Str(o, "l2");
                    string path = $@"Map\Obj\{oS}.img\{l0}\{l1}\{l2}";
                    var frame = WzNodeUtil.ResolveUol(root.Find(path));
                    if (frame == null) { missing++; Console.WriteLine($"  missing {path}"); continue; }

                    // animated objs keep frames as children; static ones are the png itself
                    var (png, origin) = WzNodeUtil.ReadCanvas(root, frame);
                    if (png == null)
                    {
                        var first = frame.Nodes["0"];
                        if (first == null)
                        {
                            unsupported++;
                            Console.WriteLine($"  unsupported {path} (spine/ani, no frame 0)");
                            continue;
                        }
                        (png, origin) = WzNodeUtil.ReadCanvas(root, first);
                        if (png == null) { missing++; Console.WriteLine($"  missing {path} (frame 0 has no png)"); continue; }
                    }

                    string img = $"obj/{PathPart(oS)}/{PathPart(l0)}/{PathPart(l1)}/{PathPart(l2)}.png";
                    SaveOnce(png, Path.Combine(outDir, img), saved);
                    int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
                    bool flip = Int(o, "f") != 0;
                    map.Objs.Add(new ObjItem
                    {
                        X = Int(o, "x") - (flip ? png.Width - ox : ox),
                        Y = Int(o, "y") - oy,
                        Image = img,
                        Flip = flip,
                        Layer = layerNo,
                        Z = Int(o, "z")
                    });
                }
            }
        }

        Console.WriteLine($"map {mapId}: {map.Backs.Count} back, {map.Tiles.Count} tile, " +
                          $"{map.Objs.Count} obj, {map.Footholds.Count} foothold, " +
                          $"{map.Portals.Count} portal, {map.Ladders.Count} ladder, " +
                          $"spawn ({spawnX},{map.Info.SpawnY})");
        if (unsupported > 0) Console.WriteLine($"  unsupported {unsupported} map item(s) (spine/ani, no image)");
        if (missing > 0)
        {
            Console.WriteLine($"  missing {missing} map item(s)");
            return null;
        }
        return map;
    }
}
