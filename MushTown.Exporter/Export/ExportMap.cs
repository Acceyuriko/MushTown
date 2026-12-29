using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Map exports: the map list, link checks, and one map's full json + art.
public static partial class Export
{
    // W6 exports the Maple Island chain. Every map must resolve here: WZ dir
    // rule is not id/1e8, so FindMapImg searches Map0..Map9.
    private static readonly int[] MapIds = ExportList.Load("maps");

    // The five empty maps whose backgrounds and objects are Spine rigs. Other
    // maps still skip their Spine nodes: this ticket exports only these five.
    private static readonly HashSet<int> MapSpineIds = new() { 410007670, 410013608, 410013709, 993277350, 993297000 };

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

    // The Wheel of Destiny effect is always on: a normal spawn point is spread
    // into three points on the same platform, 100 px apart. A narrow platform
    // shortens the gap; the three points move as one group inside the platform.
    // When the platform cannot hold the spread, the original point is kept
    // alone and logged per point; 450002019 keeps its whole map single.
    // Bosses keep their one original point.
    private const int SpawnSpreadPx = 100;

    // 450002019 (Skywhale Peak) keeps its 28 WZ points single: its 2 px platform
    // cannot hold the x3 spread, and the ticket keeps the whole map single-point
    // instead of tripling the rest (T-20261230002256).
    private const int SinglePointMap = 450002019;

    // Zakum's entry map: its left door is the official way back to the map
    // the player came from. The Zakum Crush sign is an event leftover.
    private const int ZakumEntryMap = 211042300, ZakumCrushNpc = 9000453;

    // Gollux lobby (863010000): out00 (BPReturn_vellud) is the official return door.
    // Gollux heart (863010500): Boss-room transition map (sp/in00/out00 only; skip body-part portals).
    // Gollux head (863010600): life/0 is Death Count Dummy (9390603), not a spawnable boss; out00 returns to heart 863010500.
    // Gollux reward (863010700): out00 remapped back to lobby 863010000 (gollux-rulings-20261226).
    private const int GolluxLobbyMap = 863010000, GolluxHeartMap = 863010500, GolluxHeadMap = 863010600, GolluxRewardMap = 863010700, GolluxDeathCountDummy = 9390603;

    // The one map whose reactor this project reads: the Chaos Zakum altar (reactor 2111101).
    // Every other map's reactor nodes stay unexported, as before this ticket.
    private const int ZakumChaosMap = 280030000;

    // One WZ life entry: a Boss stays one point (no spread), a normal mob
    // gets the three-point spread, or its original single point when the
    // platform cannot hold the spread. Null only when a Boss point is already used.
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
    // target point's height, so it may miss a wall on a slope. When the platform
    // cannot hold three different X or no group is free, the original point is
    // kept alone (never silently dropped; the map logs it, T-20261230002256).
    public static List<LifeItem> SpreadLife(List<FootholdItem> footholds, int mobId, int x, int y, int reach,
        HashSet<(int X, int Y)> used)
    {
        var (left, right) = SceneMath.PlatformSpan(footholds, x, y, reach);
        int width = right - left;
        int d = Math.Min(SpawnSpreadPx, width / 2);
        if (d < 1) return new List<LifeItem> { new() { MobId = mobId, X = x, Cy = y } };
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
        return new List<LifeItem> { new() { MobId = mobId, X = x, Cy = y } };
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
    // pt=3 contact portals have no game art in the WZ: they keep their data
    // (target, hRange/vRange) and export no frames (T-20261230002256).
    private static bool ExportPortalArt(WzRoot root, int mapId, Wz_Node p, PortalItem item, string outDir, HashSet<string> saved)
    {
        int pt = Int(p, "pt");
        if (pt is 1 or 3 or 8 or 11) return true; // hidden/contact/script portal: no art is drawn, the map link still works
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

    // keepDoors: the maps whose doors stay in the json (default: the open export
    // list MapIds). The Arcane River raw export (T-20261229222811) passes its plan
    // set so doors between not-yet-open maps survive as data without opening them.
    private static MapData? ExportMap(WzRoot root, int mapId, string outDir, HashSet<string> saved, HashSet<int>? keepDoors = null)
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
        map.Info.BossMobId = Int(info, "bossMobID", 0);
        // Gollux head (863010600) has no WZ info/bossMobID; set P1 Jaw (9390600) as the battle map's boss marker.
        if (mapId == GolluxHeadMap) map.Info.BossMobId = GolluxData.P1JawMob;
        // Princess No 5th floor (811000500) has no WZ info/bossMobID; set Princess No (9450022).
        if (mapId == PrincessNoData.BattleMap) map.Info.BossMobId = PrincessNoData.BossMob;
        // Chaos Pink Bean battle map (270051100) has no WZ info/bossMobID; set ground body (8820212).
        if (mapId == PinkBeanData.BattleMap) map.Info.BossMobId = PinkBeanData.BodyMob;
        // Chaos Papulatus battle map (220080300) has no WZ info/bossMobID; set Phase 1 clock robot (8500021).
        if (mapId == PapulatusData.BattleMap) map.Info.BossMobId = PapulatusData.Phase1Mob;
        map.Info.FieldType = Int(info, "fieldType", 0);
        map.Info.ForcedReturn = Int(info, "forcedReturn", 0);
        map.Info.ReviveCurFieldOfNoTransfer = Flag(info, "ReviveCurFieldOfNoTransfer");
        if (Vec(info, "ReviveCurFieldOfNoTransferPoint") is { } revivePt)
        {
            map.Info.ReviveX = revivePt.X;
            map.Info.ReviveY = revivePt.Y;
        }
        map.Info.ReviveNotDamagedMs = Int(info, "ReviveCurFieldOfNoTransferNotDamaged", 0);
        map.Info.ConsumeItemCoolTime = mapId == CygnusData.BanishMap ? 0 : Int(info, "consumeItemCoolTime", 0); // banish map has no potion CD
        map.Info.HideMinimap = Flag(info, "hideMinimap");
        map.Info.IsDecView = Flag(info, "isDecView");
        map.Info.IsFixDec = Flag(info, "isFixDec");
        map.Info.DecHpr = Int(info, "decHPr", 0);
        map.Info.DecIntervalMs = Int(info, "decInterval", 0);
        map.Info.NoChair = Flag(info, "noChair");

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
                        Layer = layer,
                        Sn = int.TryParse(sub.Text, out int fhSn) ? fhSn : 0
                    });
                }
            }
        }

        // The Chaos Zakum floor's ends (T-20261222110325, the user's 甲案 "挡住" call): WZ's bottom
        // foothold opens at both ends under a wider VR, so a player walking off an end fell into
        // the void. Two invisible vertical wall pieces at the bottom foothold's ends, from just
        // above the map's highest foothold down to the bottom ground, make the existing
        // StopBeforeWall stop feet (walking, jumping, teleporting) 1 px inside — no movement
        // code changes, and Blink already refuses landings inside a wall.
        // 未核实: what the official game does at these ends (wall / magma death / fall) has no WZ
        // evidence; this guard is the project's own call, not WZ data. This map only (Chaos Zakum
        // 280030000; 880030100/200 are not exported — same treatment if they ever are).
        if (mapId == ZakumChaosMap)
        {
            var bottom = map.Footholds.Where(f => f.X1 != f.X2).OrderByDescending(f => Math.Max(f.Y1, f.Y2)).First();
            int left = Math.Min(bottom.X1, bottom.X2), right = Math.Max(bottom.X1, bottom.X2);
            int top = map.Footholds.Min(f => Math.Min(f.Y1, f.Y2)) - 1;
            map.Footholds.Add(new FootholdItem { X1 = left, Y1 = top, X2 = left, Y2 = SceneMath.FootholdY(bottom, left), Layer = bottom.Layer });
            map.Footholds.Add(new FootholdItem { X1 = right, Y1 = top, X2 = right, Y2 = SceneMath.FootholdY(bottom, right), Layer = bottom.Layer });
            Console.WriteLine($"map {mapId}: end walls at x={left} and x={right}, y {top}..{SceneMath.FootholdY(bottom, left)} (own guard, 未核实)");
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
                string pn = Str(p, "pn");
                string tn = Str(p, "tn");
                // Gollux heart (863010500): keep only sp/in00/out00 (skip west00/east00/hd00/hd01 to unexported body maps).
                if (mapId == GolluxHeartMap && pn is not ("sp" or "in00" or "out00"))
                    continue;
                if (mapId == GolluxHeartMap && pn == "in00")
                {
                    tm = GolluxHeadMap;
                    tn = "sp";
                }
                else if (mapId == GolluxHeartMap && pn == "out00")
                {
                    tm = GolluxLobbyMap;
                    tn = "sp";
                }
                // Gollux head's out00 (script=giantBossPortal) returns to the heart transition map 863010500.
                else if (mapId == GolluxHeadMap && pn == "out00")
                {
                    tm = GolluxHeartMap;
                    tn = "sp";
                }
                // Gollux reward map out00 (WZ tm=863000100 unexported) returns to lobby 863010000 (gollux-rulings-20261226).
                else if (mapId == GolluxRewardMap && pn == "out00")
                {
                    tm = GolluxLobbyMap;
                    tn = "sp";
                }
                // CRA battle maps' hidden exit portal hid00 (script=pt_outrootaBoss) returns to lobby 105200000.
                else if (CraData.IsBattleMap(mapId) && pn == "hid00")
                {
                    tm = CraData.LobbyMap;
                    tn = "sp";
                }
                else if (mapId == CygnusData.BattleMap && pn == "out_cygnus")
                {
                    tm = CygnusData.LobbyMap;
                    tn = "sp";
                }
                else if (mapId == CygnusData.BanishMap && pn == "out00")
                {
                    tm = CygnusData.BattleMap;
                    tn = "sp";
                }
                else if (mapId == PrincessNoData.WaitingMap && pn == "out00")
                {
                    tm = PrincessNoData.LobbyMap;
                    tn = "sp";
                }
                else if (mapId == PrincessNoData.WaitingMap && pn == "in00")
                {
                    tm = PrincessNoData.BattleMap;
                    tn = "sp";
                }
                else if (mapId == PrincessNoData.BattleMap && pn == "pt_nohimeOut")
                {
                    tm = PrincessNoData.LobbyMap;
                    tn = "sp";
                }
                else if (mapId == PinkBeanData.BanishMap && pn == "in00")
                {
                    tm = PinkBeanData.BattleMap;
                    tn = "sp";
                }
                // The soft failures: a door to a map we do not export, or to a portal of this same map that
                // the WZ lacks (450001000 PH00 -> PH01), is dropped so no dead door stays. Any other
                // bad link still fails in VerifyLinks.
                if (tm != PortalRules.NoTarget && !(keepDoors?.Contains(tm) ?? MapIds.Contains(tm)))
                {
                    Console.WriteLine($"map {mapId} portal {pn}: target map {tm} is not exported, portal dropped");
                    continue;
                }
                if (tm == mapId && !portalNode.Nodes.Cast<Wz_Node>().Any(q => Str(q, "pn") == tn))
                {
                    Console.WriteLine($"map {mapId} portal {pn}: target portal '{tn}' is not on this map, portal dropped");
                    continue;
                }
                int pt = Int(p, "pt");
                var item = new PortalItem
                {
                    Pn = pn,
                    Pt = pt,
                    X = Int(p, "x"),
                    Y = Int(p, "y"),
                    Tm = tm,
                    Tn = tn,
                    Return = (mapId == ZakumEntryMap && pn == "west00")
                        || (mapId == GolluxLobbyMap && pn == "out00")
                        || (mapId == CraData.LobbyMap && pn is "goOut00" or "goOut01")
                        || (mapId == CygnusData.LobbyMap && pn == "out00")
                        || (mapId == PrincessNoData.LobbyMap && pn == "out00")
                        || (mapId == PinkBeanData.LobbyMap && pn == "out00")
                        || (mapId == PapulatusData.LobbyMap && pn is "out00" or "out01")
                };
                // Contact portal data: the WZ rectangle (hRange/vRange). A pt=3
                // door without a target (450006420/430/440) stays as before: no
                // art and no rectangle (T-20261230002256).
                if (pt == PortalRules.Contact && item.Tm != PortalRules.NoTarget)
                {
                    item.HRange = Int(p, "hRange", PortalRules.ContactDefaultRange);
                    item.VRange = Int(p, "vRange", PortalRules.ContactDefaultRange);
                }
                if ((item.Return || item.Tm != PortalRules.NoTarget || (mapId == GolluxLobbyMap && pn == "in01") || CraData.PortalFamily(mapId, pn) != 0 || CygnusData.PortalFamily(mapId, pn) != 0)
                    && !ExportPortalArt(root, mapId, p, item, outDir, saved))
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
        int spreadGroups = 0;
        var keptLife = new List<string>();
        if (lifeNode != null)
            foreach (Wz_Node l in lifeNode.Nodes)
            {
                if (Str(l, "type") == "m")
                {
                    if (!int.TryParse(Str(l, "id"), out int mobId))
                    {
                        Console.WriteLine($"map {mapId}: bad or unexported life mob '{Str(l, "id")}'");
                        return null;
                    }
                    if (mapId == GolluxHeadMap && mobId == GolluxDeathCountDummy)
                    {
                        Console.WriteLine($"map {mapId}: skipping Death Count Dummy mob {mobId}");
                        continue;
                    }
                    if (mapId == PrincessNoData.WaitingMap && mobId == PrincessNoData.IgnoredDummyMob)
                    {
                        Console.WriteLine($"map {mapId}: skipping waiting-room straw dummy mob {mobId}");
                        continue;
                    }
                    if (mapId == PinkBeanData.BattleMap && PinkBeanData.IsIgnoredStaticStatue(mobId))
                    {
                        Console.WriteLine($"map {mapId}: skipping static placeholder statue mob {mobId}");
                        continue;
                    }
                    if (mapId == PapulatusData.BattleMap && !Mobs.ContainsKey(mobId))
                    {
                        // Scripted Chaos Papulatus adds (8500003/8500004 etc.) are spawned by fight phases in CPAP-2..5, not generic life loop.
                        Console.WriteLine($"map {mapId}: skipping scripted life mob {mobId}");
                        continue;
                    }
                    if (!Mobs.ContainsKey(mobId))
                    {
                        Console.WriteLine($"map {mapId}: bad or unexported life mob '{Str(l, "id")}'");
                        return null;
                    }
                    int x = Int(l, "x"), cy = Int(l, "cy");
                    int reach = Math.Max(Math.Abs(x - map.Info.VrLeft), Math.Abs(map.Info.VrRight - x)) + 1;
                    bool boss = IsBossMob(root, mobId);
                    List<LifeItem>? points;
                    if (boss) points = LifePoints(root, map.Footholds, mobId, x, cy, reach, usedLife);
                    else if (mapId == SinglePointMap) points = new List<LifeItem> { new() { MobId = mobId, X = x, Cy = cy } };
                    else points = SpreadLife(map.Footholds, mobId, x, cy, reach, usedLife);
                    if (points == null)
                    {
                        Console.WriteLine($"map {mapId}: duplicate Life point for boss mob {mobId} at ({x},{cy})");
                        return null;
                    }
                    map.Life.AddRange(points);
                    foreach (var p in points) usedLife.Add((p.X, p.Cy));
                    if (!boss)
                    {
                        if (points.Count == 3) spreadGroups++;
                        else
                        {
                            var (left, right) = SceneMath.PlatformSpan(map.Footholds, x, cy, reach);
                            string why = mapId == SinglePointMap ? "single-point map" : "no 3-point group free";
                            keptLife.Add($"{mobId}@({x},{cy}) [{left},{right}] {right - left + 1}px");
                            Console.WriteLine($"map {mapId}: life mob {mobId} at ({x},{cy}) kept one point ({why}, platform [{left},{right}], {right - left + 1} px)");
                        }
                    }
                }
                else if (Str(l, "type") == "n")
                {
                    if (!int.TryParse(Str(l, "id"), out int npcId))
                    {
                        Console.WriteLine($"map {mapId}: bad life npc '{Str(l, "id")}'");
                        return null;
                    }
                    if (Int(l, "hide") != 0 && !(mapId == CygnusData.LobbyMap && npcId == CygnusData.LobbyNpc)) continue;
                    if (mapId == ZakumEntryMap && npcId == ZakumCrushNpc) continue;
                    map.Npcs.Add(new NpcSpawn { NpcId = npcId, X = Int(l, "x"), Cy = Int(l, "cy"), FacingRight = Int(l, "f") != 0 });
                }
            }
        Console.WriteLine($"map {mapId}: life spread x3 {spreadGroups} WZ spawns = {spreadGroups * 3} points, kept one point {keptLife.Count}" +
            (keptLife.Count > 0 ? $" [{string.Join(", ", keptLife)}]" : ""));

        // reactors: Chaos Zakum altar (type 100 item drop), CRA battle maps (type 9 click/hit reactors), and Chaos Papulatus (lobby gate 2208001..003, 2201004 + visual 2208005..011).
        if ((mapId == ZakumChaosMap || PapulatusData.IsPapulatusMap(mapId) || (CraData.IsBattleMap(mapId) && scene.Nodes["reactor"] is { Nodes.Count: > 0 }))
            && !ExportReactors(root, scene, map, outDir, saved))
            return null;

        int missing = 0;     // an image we should have read but could not: export fails
        int unsupported = 0; // Spine/ani node: has no png by design, only printed
        int spineRigs = 0;
        var spinePages = new Dictionary<string, string>(); // page node path -> content-hash png name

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
                // only the five empty maps export them; the rest stay skipped.
                if (Int(b, "ani") == 2)
                {
                    if (!MapSpineIds.Contains(mapId))
                    {
                        unsupported++;
                        Console.WriteLine($"  unsupported Back/{bS}.img/spine/{no} (spine background)");
                        continue;
                    }
                    string spineNo = b.Nodes["spineNo"]?.GetValueEx<int?>(null) is int sn ? $"spine{sn}" : "spine";
                    string spinePath = $@"Map\Back\{bS}.img\{spineNo}\{no}";
                    var spineNode = WzNodeUtil.ResolveUol(root.Find(spinePath));
                    if (!TryFindMapSpine(spineNode, out var spineHolder, out var spineSkel))
                    {
                        missing++;
                        Console.WriteLine($"  missing {spinePath} (spine skeleton/atlas not found)");
                        continue;
                    }
                    if (!ExportMapSpine(root, spineHolder, spineSkel, b, mapId, outDir, saved, spinePages, ref spineRigs,
                            out string spineRef, out string error))
                    {
                        missing++;
                        Console.WriteLine($"  missing {spinePath} ({error})");
                        continue;
                    }
                    map.Backs.Add(new BackItem
                    {
                        X = Int(b, "x"),
                        Y = Int(b, "y"),
                        Image = "",
                        Spine = spineRef,
                        Front = Int(b, "front") != 0,
                        Flip = Int(b, "f") != 0,
                        Type = Int(b, "type"),
                        Cx = Int(b, "cx"),
                        Cy = Int(b, "cy"),
                        Rx = Int(b, "rx"),
                        Ry = Int(b, "ry"),
                        RandomStart = Int(b, "spineRandomStart") != 0
                    });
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
                    Ry = Int(b, "ry"),
                    RandomStart = Int(b, "spineRandomStart") != 0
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
                        if (MapSpineIds.Contains(mapId) &&
                            TryFindMapSpine(frame, out var spineHolder, out var spineSkel))
                        {
                            if (!ExportMapSpine(root, spineHolder, spineSkel, o, mapId, outDir, saved, spinePages,
                                    ref spineRigs, out string spineRef, out string error))
                            {
                                missing++;
                                Console.WriteLine($"  missing {path} ({error})");
                                continue;
                            }
                            map.Objs.Add(new ObjItem
                            {
                                X = Int(o, "x"),
                                Y = Int(o, "y"),
                                Image = "",
                                Spine = spineRef,
                                Flip = Int(o, "f") != 0,
                                Layer = layerNo,
                                Z = Int(o, "z"),
                                Hide = Int(o, "hide") != 0,
                                Tags = TagsOf(o),
                                RandomStart = Int(o, "spineRandomStart") != 0
                            });
                            continue;
                        }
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
                        Z = Int(o, "z"),
                        Hide = Int(o, "hide") != 0,
                        Tags = TagsOf(o),
                        RandomStart = Int(o, "spineRandomStart") != 0,
                        Dynamic = Flag(o, "dynamic"),
                        Name = Str(o, "name") is { Length: > 0 } objName ? objName : null,
                        Sn = Int(o, "SN0", 0)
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

    // The map's reactors as data + stage-0 art. Minimal on purpose, scoped to the Chaos
    // Zakum altar: one reactor whose stage 0 carries one item event (type 100, state 1:
    // item, count, lt/rb — the second count-like field also reads 1 in WZ, its meaning is
    // unverified and unused). Stage 0's frame children include 1x1 placeholder stubs; the
    // real canvas is the one behind the "_outlink" child ("x" on the altar), so 1x1
    // canvases are skipped and a stage with no real canvas fails the export.
    private static bool ExportReactors(WzRoot root, Wz_Node scene, MapData map, string outDir, HashSet<string> saved)
    {
        var reactorNode = scene.Nodes["reactor"];
        if (reactorNode == null || reactorNode.Nodes.Count == 0)
        {
            Console.WriteLine($"map {map.MapId}: reactor node missing");
            return false;
        }
        foreach (Wz_Node n in reactorNode.Nodes)
        {
            if (!int.TryParse(Str(n, "id"), out int id) || id <= 0)
            {
                Console.WriteLine($"map {map.MapId}: bad reactor id '{Str(n, "id")}'");
                return false;
            }
            var imgRoot = root.Find($@"Reactor\{id:D7}.img");
            var stage0 = imgRoot?.Nodes["0"];
            var ev = stage0?.Nodes["event"]?.Nodes["0"];
            int evType = ev == null ? -1 : Int(ev, "type", -1);
            int evState = ev == null ? -1 : Int(ev, "state", -1);
            bool isItemReactor = evType == 100 && evState == 1;
            bool isHitReactor = CraData.IsBattleMap(map.MapId) && evType == 9 && evState >= 1;
            bool isVisualReactor = map.MapId == PapulatusData.BattleMap && PapulatusData.IsVisualReactor(id)
                || map.MapId == PapulatusData.LobbyMap && id is >= 2208001 and <= 2208003;
            if (!isItemReactor && !isHitReactor && !isVisualReactor)
            {
                Console.WriteLine($"map {map.MapId}: reactor {id}: unsupported stage-0 event (type {evType}, state {evState})");
                return false;
            }
            var lt = isVisualReactor ? null : Vec(ev, "lt");
            var rb = isVisualReactor ? null : Vec(ev, "rb");
            int itemId = isItemReactor ? Int(ev, "0") : 0;
            int count = isItemReactor ? Int(ev, "1") : 0;
            if (!isVisualReactor && (lt == null || rb == null || (isItemReactor && (itemId <= 0 || count <= 0))))
            {
                Console.WriteLine($"map {map.MapId}: reactor {id}: bad event (item {itemId}, count {count})");
                return false;
            }
            bool flip = Int(n, "f") != 0;
            var item = new ReactorItem
            {
                Id = id,
                Name = Str(n, "name"),
                X = Int(n, "x"),
                Y = Int(n, "y"),
                Flip = flip,
                ItemId = itemId,
                Count = count,
                LtX = lt?.X ?? 0,
                LtY = lt?.Y ?? 0,
                RbX = rb?.X ?? 0,
                RbY = rb?.Y ?? 0
            };
            if (stage0 == null)
            {
                if (isVisualReactor)
                {
                    Console.WriteLine($"map {map.MapId}: visual reactor {id}: no stage0, skipped");
                    continue;
                }
                Console.WriteLine($"map {map.MapId}: reactor {id}: no stage0");
                return false;
            }
            foreach (Wz_Node child in stage0.Nodes)
            {
                if (child.Text == "event") continue;
                var (png, origin) = WzNodeUtil.ReadCanvas(root, child);
                if (png == null || (png.Width <= 1 && png.Height <= 1)) continue; // placeholder stub
                string path = $"reactor/{id}/{PathPart(child.Text)}.png";
                SaveOnce(png, Path.Combine(outDir, path), saved);
                int ox = origin?.X ?? 0, oy = origin?.Y ?? 0;
                int delay = Int(child, "delay", 100);
                if (delay <= 0)
                {
                    Console.WriteLine($"map {map.MapId}: reactor {id} frame {child.Text}: bad delay {delay}");
                    return false;
                }
                item.Frames.Add(new ReactorFrame
                {
                    Image = path,
                    Dx = flip ? -(png.Width - ox) : -ox,
                    Dy = -oy,
                    Delay = delay
                });
            }
            if (item.Frames.Count == 0)
            {
                if (isVisualReactor)
                {
                    Console.WriteLine($"map {map.MapId}: visual reactor {id}: stage 0 has no real canvas, skipped");
                    continue;
                }
                Console.WriteLine($"map {map.MapId}: reactor {id}: stage 0 has no real canvas");
                return false;
            }
            if (isHitReactor && imgRoot != null)
            {
                var states = new List<ReactorState>();
                for (int s = 0; ; s++)
                {
                    var stageNode = imgRoot.Nodes[s.ToString()];
                    if (stageNode == null) break;
                    var idle = new List<ReactorFrame>();
                    var hit = new List<ReactorFrame>();
                    foreach (Wz_Node child in stageNode.Nodes)
                    {
                        if (child.Text == "event") continue;
                        if (child.Text == "hit")
                        {
                            foreach (Wz_Node hf in child.Nodes.OrderBy(x => int.TryParse(x.Text, out int k) ? k : int.MaxValue))
                            {
                                var (hpng, horigin) = WzNodeUtil.ReadCanvas(root, hf);
                                if (hpng == null || (hpng.Width <= 1 && hpng.Height <= 1)) continue;
                                string hpath = $"reactor/{id}/s{s}_hit_{PathPart(hf.Text)}.png";
                                SaveOnce(hpng, Path.Combine(outDir, hpath), saved);
                                int hox = horigin?.X ?? 0, hoy = horigin?.Y ?? 0;
                                hit.Add(new ReactorFrame { Image = hpath, Dx = flip ? -(hpng.Width - hox) : -hox, Dy = -hoy, Delay = Math.Max(1, Int(hf, "delay", 150)) });
                            }
                            continue;
                        }
                        var (spng, sorigin) = WzNodeUtil.ReadCanvas(root, child);
                        if (spng == null || (spng.Width <= 1 && spng.Height <= 1)) continue;
                        string spath = s == 0 ? $"reactor/{id}/{PathPart(child.Text)}.png" : $"reactor/{id}/s{s}_{PathPart(child.Text)}.png";
                        SaveOnce(spng, Path.Combine(outDir, spath), saved);
                        int sox = sorigin?.X ?? 0, soy = sorigin?.Y ?? 0;
                        idle.Add(new ReactorFrame { Image = spath, Dx = flip ? -(spng.Width - sox) : -sox, Dy = -soy, Delay = Math.Max(1, Int(child, "delay", 100)) });
                    }
                    if (idle.Count == 0) break;
                    states.Add(new ReactorState { Idle = idle, Hit = hit });
                }
                if (states.Count > 1) item.States = states;
            }
            map.Reactors.Add(item);
        }
        return true;
    }

    private static string? TagsOf(Wz_Node node) => Str(node, "tags") is { Length: > 0 } tags ? tags : null;

    // A Spine map node is either the skeleton file itself (a raw .skel under
    // its holder folder) or a container holding the .skel/.json. The holder
    // folder also holds the atlas and the page images.
    private static bool TryFindMapSpine(Wz_Node? node, out Wz_Node holder, out Wz_Node skeleton)
    {
        holder = null!;
        skeleton = null!;
        node = WzNodeUtil.ResolveUol(node);
        if (node == null) return false;
        if (node.Text.EndsWith(".skel", StringComparison.OrdinalIgnoreCase) ||
            node.Text.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            if (node.ParentNode == null) return false;
            holder = node.ParentNode;
            skeleton = node;
            return true;
        }
        var child = node.Nodes.Cast<Wz_Node>()
            .FirstOrDefault(n => n.Text.EndsWith(".skel", StringComparison.OrdinalIgnoreCase) ||
                                 n.Text.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
        if (child == null) return false;
        holder = node;
        skeleton = child;
        return true;
    }

    // One map rig: select the map item's animation (or the setup pose), bake
    // the chosen animation, write its JSON and content-hashed pages.
    private static bool ExportMapSpine(WzRoot root, Wz_Node holder, Wz_Node skeleton, Wz_Node mapItem,
        int mapId, string outDir, HashSet<string> saved, Dictionary<string, string> pageCache, ref int rigIndex,
        out string spineRef, out string error)
    {
        spineRef = "";
        error = "";
        string stem = Path.GetFileNameWithoutExtension(skeleton.Text);
        var atlasNode = FindSpineChild(holder, stem, ".atlas") ?? FindSpineChild(holder.ParentNode, stem, ".atlas");
        if (atlasNode?.Value is not string atlasText)
        {
            error = "atlas missing";
            return false;
        }
        SkelReader.Rig rig;
        if (skeleton.Value is Wz_RawData raw)
        {
            var buffer = new byte[raw.Length];
            raw.CopyTo(buffer, 0);
            rig = SkelReader.Read(buffer);
        }
        else if (skeleton.Value is string jsonText) rig = JsonSkelReader.Read(jsonText);
        else
        {
            error = "skeleton has no data";
            return false;
        }
        var atlas = Atlas.Parse(atlasText);
        string animation = Str(mapItem, "spineAni");
        var baked = RigBaker.Bake(rig, atlas, 0, 0, 1, animation, applyDrawOrder: true);
        string spineDir = Path.Combine(outDir, "mapspine", mapId.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(spineDir);
        var pages = new List<string>(atlas.Pages.Count);
        foreach (var page in atlas.Pages)
        {
            var pageNode = holder.Nodes[page.Name] ?? holder.ParentNode?.Nodes[page.Name];
            if (pageNode == null)
            {
                error = $"page {page.Name} missing";
                return false;
            }
            string key = pageNode.FullPath;
            if (!pageCache.TryGetValue(key, out string? pageFile))
            {
                var (png, _) = WzNodeUtil.ReadCanvas(root, pageNode);
                if (png == null)
                {
                    error = $"page {page.Name} has no image";
                    return false;
                }
                pageFile = SaveHashedPage(png, spineDir, saved);
                pageCache[key] = pageFile;
            }
            pages.Add(pageFile);
        }
        string rigFile = $"{rigIndex++}.json";
        File.WriteAllText(Path.Combine(spineDir, rigFile), RigBaker.ToJson(baked with { Pages = pages }));
        spineRef = $"mapspine/{mapId}/{rigFile}";
        return true;
    }

    // The atlas node is named "atlas" in binary rigs, "<rig>.atlas" in JSON
    // rigs; the suffix picks the node.
    private static Wz_Node? FindSpineChild(Wz_Node? folder, string stem, string extension) =>
        folder?.Nodes[extension.TrimStart('.')] ?? folder?.Nodes[stem + extension];

    // A page is named by the SHA-256 of its PNG bytes, so equal pages stored
    // under different rigs export once and the client shares one texture.
    private static string SaveHashedPage(Wz_Png png, string dir, HashSet<string> saved)
    {
        using var bitmap = png.ExtractPng();
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        byte[] bytes = stream.ToArray();
        string name = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() + ".png";
        string path = Path.Combine(dir, name);
        if (saved.Add(path)) File.WriteAllBytes(path, bytes);
        return name;
    }
}
