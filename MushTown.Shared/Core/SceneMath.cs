namespace MushTown.Shared;

// Pure scene math shared by the exporter, the client, and the tests.
// No files, images, or game-library types here: numbers in, numbers out.
public static class SceneMath
{
    // WZ back "type" (Patches2/BackItem.cs:77-91) as four flags.
    public static (bool TileH, bool TileV, bool ScrollH, bool ScrollV) BackTileMode(int type) => type switch
    {
        1 => (true, false, false, false),
        2 => (false, true, false, false),
        3 => (true, true, false, false),
        4 => (true, false, true, false),
        5 => (false, true, false, true),
        6 => (true, true, true, false),
        7 => (true, true, false, true),
        _ => (false, false, false, false)
    };

    // Where one background lands: parallax anchor (X, Y), tile step (Cx, Cy),
    // and the tile index range that covers the camera rect.
    // Mirrors FrmMapRender2.SceneRendering.cs:807-814,845-903. A scrolling axis
    // drifts with time (rate * 100 * ms / 20000, wrapped by tile step) instead
    // of following the camera (SceneRendering.cs:816-824).
    public static (int X, int Y, int Cx, int Cy, int Left, int Right, int Top, int Bottom) BackLayout(
        BackItem b, int imgW, int imgH, int cameraX, int cameraY, int viewW, int viewH, double timeMs)
        => BackLayout(b, 0, 0, imgW, imgH, cameraX, cameraY, viewW, viewH, timeMs);

    // The same layout for a Spine rig: X/Y is the skeleton origin and the
    // bounds are its first-frame rectangle relative to it (y down).
    public static (int X, int Y, int Cx, int Cy, int Left, int Right, int Top, int Bottom) BackLayout(
        BackItem b, int boundsLeft, int boundsTop, int boundsWidth, int boundsHeight,
        int cameraX, int cameraY, int viewW, int viewH, double timeMs)
    {
        var (tileH, tileV, scrollH, scrollV) = BackTileMode(b.Type);

        int cx = b.Cx, cy = b.Cy;
        if ((tileH || tileV) && (cx == 0 || cy == 0))
        {
            if (cx == 0) cx = boundsWidth;
            if (cy == 0) cy = boundsHeight;
        }

        float centerX = cameraX + viewW / 2f;
        float centerY = cameraY + viewH / 2f;
        int x = (int)Math.Floor(b.X + (scrollH ? ScrollOffset(b.Rx, cx, timeMs) : centerX * (100 + b.Rx) / 100f));
        int y = (int)Math.Floor(b.Y + (scrollV ? ScrollOffset(b.Ry, cy, timeMs) : centerY * (100 + b.Ry) / 100f));

        int left = 0, right = 1, top = 0, bottom = 1;
        if (tileH && cx > 0)
        {
            left = (int)Math.Floor((cameraX - x - boundsLeft - boundsWidth) / (float)cx) - 1;
            right = (int)Math.Ceiling((cameraX + viewW - x - boundsLeft) / (float)cx) + 2;
        }
        if (tileV && cy > 0)
        {
            top = (int)Math.Floor((cameraY - y - boundsTop - boundsHeight) / (float)cy) - 1;
            bottom = (int)Math.Ceiling((cameraY + viewH - y - boundsTop) / (float)cy) + 2;
        }

        return (x, y, cx, cy, left, right, top, bottom);
    }

    // Time drift of one scrolling back axis, wrapped by tile step.
    public static float ScrollOffset(int rate, int tile, double timeMs) =>
        tile <= 0 ? 0f : (float)(rate * 100.0 * timeMs / 20000.0 % tile);

    // Arrival ground shared by exporter proof and client landing: the ground
    // at/below the portal, searched from above the portal point.
    public static FootholdItem? ArrivalGround(List<FootholdItem> footholds, int x, int y) =>
        GroundBelow(footholds, x, y - PortalRules.ArrivalLookUp);

    // Portal catch for a fresh Up press: skips NoTarget tms (boat scripts and
    // other non-walkable portals) unless the portal is a Return door or explicitly
    // enabled by allowNoTarget (e.g. Gollux lobby in01), nearest in x wins.
    public static PortalItem? FindPortal(List<PortalItem> portals, float px, float py, Func<PortalItem, bool>? allowed = null, Func<PortalItem, bool>? allowNoTarget = null)
    {
        PortalItem? best = null;
        foreach (var p in portals)
        {
            if (p.Pt == PortalRules.Contact) continue; // contact portals travel on entering their rectangle, never on Up
            if (p.Tm == PortalRules.NoTarget && !p.Return && !(allowNoTarget?.Invoke(p) ?? false)) continue;
            if (allowed != null && !allowed(p)) continue;
            if (Math.Abs(px - p.X) > 25 || Math.Abs(py - p.Y) > 30) continue;
            if (best != null && Math.Abs(px - p.X) >= Math.Abs(px - best.X)) continue;
            best = p;
        }
        return best;
    }

    // Contact portal catch (pt=3): the feet inside the WZ rectangle
    // [X-hRange/2, X+hRange/2) x [Y-vRange/2, Y+vRange/2). This is a tentative
    // project rule, not verified against the original client (T-20261230002256).
    // Three assumptions wait for an in-game check: the half-open rectangle, the
    // integer-division half ranges, and the later portal winning an overlap
    // (reverse file order).
    public static PortalItem? FindContactPortal(List<PortalItem> portals, float px, float py, Func<PortalItem, bool>? allowed = null)
    {
        for (int i = portals.Count - 1; i >= 0; i--)
        {
            var p = portals[i];
            if (p.Pt != PortalRules.Contact || p.Tm == PortalRules.NoTarget) continue;
            if (allowed != null && !allowed(p)) continue;
            int halfW = p.HRange / 2, halfH = p.VRange / 2;
            if (px < p.X - halfW || px >= p.X + halfW || py < p.Y - halfH || py >= p.Y + halfH) continue;
            return p;
        }
        return null;
    }

    // Ladder catch for a held Up/Down key, nearest in x wins. The y range
    // covers standing at the foot/top (grounds sit 2px off each end) and
    // grabbing mid-air after a jump.
    public static LadderItem? FindLadder(List<LadderItem> ladders, float px, float py)
    {
        LadderItem? best = null;
        foreach (var l in ladders)
        {
            if (Math.Abs(px - l.X) > 10) continue;
            if (py < l.Y1 - 10 || py > l.Y2 + 10) continue;
            if (best != null && Math.Abs(px - l.X) >= Math.Abs(px - best.X)) continue;
            best = l;
        }
        return best;
    }

    // Ladder-top mount: the platform at the top usually sits ~2px above Y1.
    // Mounts when the nearest ground at/below Y1-10 lands within
    // [Y1-10, Y1+maxDrop]; a tall ladder may extend above its platform, so
    // the caller can allow a larger drop. Ground farther below (or none)
    // means no mount.
    public static FootholdItem? MountTop(List<FootholdItem> footholds, int x, int y1, int maxDrop = 2)
    {
        var g = GroundBelow(footholds, x, y1 - 10);
        return g != null && FootholdY(g, x) <= y1 + maxDrop ? g : null;
    }

    // Camera clamp that also works when the map is smaller than the view.
    public static int ClampCamera(int target, int min, int max, int viewSize) =>
        Math.Clamp(target, min, Math.Max(min, max - viewSize));

    // Scales the game image up to fill the screen, keeping the aspect ratio:
    // the rect (X, Y, W, H) of the image inside the screen.
    public static (int X, int Y, int W, int H) BlitRect(int screenW, int screenH, int viewW, int viewH)
    {
        float scale = Math.Min((float)screenW / viewW, (float)screenH / viewH);
        int w = (int)(viewW * scale);
        int h = (int)(viewH * scale);
        return ((screenW - w) / 2, (screenH - h) / 2, w, h);
    }

    // Which part names survive, per AvatarCanvas.cs:718-745. A beginner calls it
    // with face from the body frame, earType 0, no hair cover, no shade, weapon 0.
    public static bool PartVisible(string name, bool face, int earType, bool hairCover,
        bool showHairShade, int weaponIndex, bool multiWeapon) => name switch
        {
            "face" => face,
            "ear" => earType == 1,
            "lefEar" => earType == 2,
            "highlefEar" => earType == 3,
            "hairOverHead" or "backHairOverCape" or "backHair" => !hairCover,
            "hair" or "backHairBelowCap" => hairCover,
            // showHairShade=true also needs the hairShade/child-0 lookup (AvatarCanvas.cs:707-714)
            "hairShade" => showHairShade,
            _ when multiWeapon && name.StartsWith("weapon") =>
                name == "weapon" + (weaponIndex == 0 ? "" : weaponIndex.ToString()),
            _ => true
        };

    // Y of a foothold line at x. The foothold must be non-vertical and cover x.
    public static int FootholdY(FootholdItem f, int x) => f.Y1 == f.Y2 ? f.Y1
        : f.Y1 + (int)Math.Round((f.Y2 - f.Y1) * (double)(x - f.X1) / (f.X2 - f.X1));

    // Drop landing height: the first ground at or below the point, else the
    // height itself (a void drop fades where it fell).
    public static float LandY(List<FootholdItem> footholds, float x, float y)
    {
        var g = GroundBelow(footholds, (int)Math.Floor(x), (int)Math.Ceiling(y));
        return g == null ? y : FootholdY(g, (int)Math.Floor(x));
    }

    // Nearest foothold at or below y covering x. Null when none is at or below.
    public static FootholdItem? GroundBelow(List<FootholdItem> footholds, int x, int y)
    {
        FootholdItem? best = null;
        int bestY = int.MaxValue;
        foreach (var f in footholds)
        {
            int minX = Math.Min(f.X1, f.X2), maxX = Math.Max(f.X1, f.X2);
            if (x < minX || x > maxX || f.X1 == f.X2) continue;
            int fy = FootholdY(f, x);
            if (fy < y || fy >= bestY) continue;
            bestY = fy;
            best = f;
        }
        return best;
    }

    // The height for something put at a point: the point itself, or, when no ground is at or below it (the point is under the floor), the lowest ground covering x.
    public static float NotUnderFloor(List<FootholdItem> footholds, float x, float y)
    {
        int at = (int)Math.Floor(x);
        if (GroundBelow(footholds, at, (int)Math.Floor(y)) != null) return y;
        var covering = footholds.Where(f => f.X1 != f.X2 && at >= Math.Min(f.X1, f.X2) && at <= Math.Max(f.X1, f.X2)).ToList();
        return covering.Count == 0 ? y : covering.Max(f => FootholdY(f, at));
    }

    // Ground under spawn: foothold covering spawnX, at or below the portal, closest to its y.
    // Null when no foothold is at or under the spawn point.
    public static int? SpawnGroundY(List<FootholdItem> footholds, int spawnX, int portalY)
    {
        var g = GroundBelow(footholds, spawnX, portalY);
        return g == null ? null : FootholdY(g, spawnX);
    }

    // Nearest foothold covering x within 1px of y. Prefers same level, then a
    // 1px rise, then a 1px drop. Anything further counts as walked off the edge.
    // Null when the player truly walked off the edge.
    public static FootholdItem? StepTo(List<FootholdItem> footholds, int x, int y)
    {
        FootholdItem? best = null;
        int bestRank = 3;
        foreach (var f in footholds)
        {
            int minX = Math.Min(f.X1, f.X2), maxX = Math.Max(f.X1, f.X2);
            if (x < minX || x > maxX || f.X1 == f.X2) continue;
            int fy = FootholdY(f, x);
            int rank = fy == y ? 0 : fy == y - 1 ? 1 : fy == y + 1 ? 2 : -1;
            if (rank < 0 || rank >= bestRank) continue;
            bestRank = rank;
            best = f;
        }
        return best;
    }

    // The stretch of floor a walker standing at x (feet height y) can reach on both sides, at most reach px each way: the same steps a mob takes (StepTo),
    // so a ledge, a gap or a drop of more than a pixel ends it. Used where something spreads over the floor and stops at the platform edge (Creeping Toxin's pool).
    public static (int Left, int Right) PlatformSpan(List<FootholdItem> footholds, int x, int y, int reach)
    {
        int Walk(int dir)
        {
            int gx = x, gy = y;
            for (int i = 0; i < reach; i++)
            {
                var step = StepTo(footholds, gx + dir, gy);
                if (step == null) break;
                gx += dir;
                gy = FootholdY(step, gx);
            }
            return gx;
        }
        return (Walk(-1), Walk(1));
    }

    // A wall is a vertical foothold (WZ cuts a tall wall into pieces: the pieces that touch end to end at one x are one wall).
    // Walking or teleporting from x0 toward x1 with the feet at height y, the first wall ahead (after x0, up to and including
    // x1) whose span holds the feet height (top < y <= bottom) stops us 1 px before it; that x is returned (x1 when there is
    // no wall, x0 when we already stand against it). A wall that ends above the feet (the end cap of a floating platform) or
    // starts at the feet (the edge of the platform we stand on) does not stop. step is how high a wall may rise above the
    // feet and still be stepped over: the walk passes 1 (a 1 px seam in the floor is no wall, Mover.WalkStepUp); Teleport passes
    // its reach, so it jumps a low cliff and stops only at a wall that rises above that.
    public static float StopBeforeWall(List<FootholdItem> footholds, float x0, float x1, float y, int step = 0)
    {
        int dir = Math.Sign(x1 - x0);
        float stop = x1;
        foreach (var w in footholds)
        {
            if (w.X1 != w.X2 || (w.X1 - x0) * dir <= 0 || (w.X1 - x1) * dir > 0) continue;
            if (WallTop(footholds, w) >= y - step || y > Math.Max(w.Y1, w.Y2)) continue;
            if ((w.X1 - dir - stop) * dir < 0) stop = w.X1 - dir;
        }
        return (stop - x0) * dir < 0 ? x0 : stop;
    }

    // The top of the whole wall w belongs to: the pieces above it at the same x that touch end to end.
    private static int WallTop(List<FootholdItem> footholds, FootholdItem w)
    {
        int top = Math.Min(w.Y1, w.Y2);
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var o in footholds)
            {
                if (o.X1 != o.X2 || o.X1 != w.X1 || Math.Max(o.Y1, o.Y2) != top || Math.Min(o.Y1, o.Y2) >= top) continue;
                top = Math.Min(o.Y1, o.Y2);
                grew = true;
            }
        }
        return top;
    }

    // Frame timer: add dt, walk past spent delays, loop. Delays are checked > 0
    // at load (the exporter fails, the client throws), so this loop always ends.
    public static (int frame, float timer) AdvanceFrame(int frame, float timer, float dtMs, List<int> delays)
    {
        timer += dtMs;
        while (timer >= delays[frame])
        {
            timer -= delays[frame];
            frame = (frame + 1) % delays.Count;
        }
        return (frame, timer);
    }

    // Left edge of a part mirrored around feetX (DrawTexture flips inside the rect).
    public static int FlipDrawX(int feetX, int partX, int texWidth) => feetX - partX - texWidth;

    // Where an NPC's name tag and bubbles hang: the middle of its first stand frame and that
    // frame's top edge. Only frame 0 counts: the later frames each carry their own origin and
    // size, so an anchor read from the playing frame shakes left and right (and up and down).
    // widthOf(i) is the picture width of frame i.
    public static (int CenterX, int TopY) NpcAnchor(int feetX, int feetY, bool facingRight, IReadOnlyList<Origin> origins, Func<int, int> widthOf)
    {
        int w = widthOf(0);
        int left = facingRight ? FlipDrawX(feetX, -origins[0].X, w) : feetX - origins[0].X;
        return (left + w / 2, feetY - origins[0].Y);
    }

    // Bar fill width, integer math (a float ratio can round a boundary
    // pixel the other way). Same expression the legacy draws used, so
    // corrupt saves break exactly like before (loud, not clamped).
    public static int BarWidth(int fillW, long value, long max) => (int)((long)fillW * value / max);

    // Camera viscosity: critically damped spring (Damp = 2*sqrt(Stiff)), so the
    // camera lags about 70 px while walking and settles without overshoot.
    // Hand-tuned feel.
    private const float CamStiff = 16f;
    private const float CamDamp = 8f;
    public static (float x, float v) SpringStep(float x, float v, float target, float dt)
    {
        v += ((target - x) * CamStiff - v * CamDamp) * dt;
        x += v * dt;
        return (x, v);
    }
}
