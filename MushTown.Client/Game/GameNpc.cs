using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// NPC talk: the action (nearest in reach) and the click (the clicked NPC).
public partial class MushTownGame
{
    // Is this NPC close enough to talk?
    private bool InTalkReach(NpcArt a) =>
        Math.Abs(a.Spawn.X - _mover.X) <= QuestLog.TalkDx && Math.Abs(a.Spawn.Cy - _mover.Y) <= QuestLog.TalkDy;

    // The Talk action talks to the nearest NPC in reach.
    private void TalkNearest()
    {
        NpcArt? best = null;
        float bestD = float.MaxValue;
        foreach (var a in _mapSession.NpcArts)
        {
            if (!InTalkReach(a)) continue;
            float dx = a.Spawn.X - _mover.X, dy = a.Spawn.Cy - _mover.Y;
            float d = dx * dx + dy * dy;
            if (d < bestD) { bestD = d; best = a; }
        }
        if (best == null) return;
        OpenTalk(best.Spawn.NpcId);
    }

    // The frame playing now: where it lands in the world and which picture it
    // is. The raw art faces left, so the flipped draw mirrors around the origin
    // (avatar parts do the same). The feet stay put: the top left moves with
    // each frame's own origin.
    private (Point Top, string Image) NpcFrame(NpcArt a)
    {
        var stand = a.Owner.Get<LifeStand>()!;
        int frame = stand.IndexAt();
        var image = stand.Art.Images[frame];
        var origin = stand.Art.Origins[frame];
        var n = a.Spawn;
        int x = n.FacingRight
            ? SceneMath.FlipDrawX(n.X, -origin.X, _textures[image].Width)
            : n.X - origin.X;
        return (new Point(x, n.Cy - origin.Y), image);
    }

    // The fixed spot the name tag and the bubbles hang on (first frame, in the world).
    // The click box and the tips keep the playing frame: they follow the pixels drawn.
    private (int CenterX, int TopY) NpcAnchor(NpcArt a)
    {
        var art = a.Owner.Get<LifeStand>()!.Art;
        var n = a.Spawn;
        return SceneMath.NpcAnchor(n.X, n.Cy, n.FacingRight, art.Origins, i => _textures[art.Images[i]].Width);
    }

    // Where an NPC's head is on the screen: the middle of its first frame, its top edge.
    private Point NpcHead(NpcArt a)
    {
        var (x, y) = NpcAnchor(a);
        return new Point(x - _camera.X, y - _camera.Y + ShakeY);
    }

    // The talk panel opens on this NPC. A mouse-opened dialog ignores the
    // distance rule for as long as it stays open; the Space action still
    // picks only a near NPC.
    private void OpenTalk(int npcId, bool byMouse = false)
    {
        if (_heldBy != 0) return; // in an arm's hand he can only drink potions: no dialogue (Amon would take him out)
        PlaySfx("click");
        if ((npcId == AdobisNpc && _mapSession.Id == ZakumLobbyMap)
            || (npcId is GolluxGuardianNpc or GolluxHeartNpc && _mapSession.Id == GolluxLobbyMap))
        {
            ShowWindow(HotkeyAction.BossEnter); // lobby entry NPC opens the Boss Entry window, no dialogue
            return;
        }
        if (npcId == CygnusData.LobbyNpc && _mapSession.Id == CygnusData.LobbyMap)
        {
            _bossEnterWindow.OpenForFamily(CygnusData.Family);
            return;
        }
        if (npcId == PrincessNoData.LobbyNpc && _mapSession.Id == PrincessNoData.LobbyMap)
        {
            _bossEnterWindow.OpenForFamily(PrincessNoData.Family);
            return;
        }
        if (npcId == PinkBeanData.LobbyNpc && _mapSession.Id == PinkBeanData.LobbyMap)
        {
            _bossEnterWindow.OpenForFamily(PinkBeanData.Family);
            return;
        }
        if (npcId == PapulatusData.LobbyNpc && _mapSession.Id == PapulatusData.LobbyMap)
        {
            _bossEnterWindow.OpenForFamily(PapulatusData.Family);
            return;
        }
        if (_shops.TryGetValue(npcId, out var shop) && shop.Direct && NpcQuestIcon(npcId) is not (0 or 2))
        {
            OpenShop(npcId);
            return;
        }
        _talkNpc = npcId;
        _talkQuest = 0;
        _talkReward = 0;
        _talkPage = 0;
        _talkByMouse = byMouse;
    }

    // The NPC under the mouse: the topmost sprite by draw order. The whole
    // frame is the target, and there is no distance rule.
    private NpcArt? NpcAt(int gx, int gy)
    {
        NpcArt? hit = null;
        int hitCy = int.MinValue;
        foreach (var a in _mapSession.NpcArts) // draw order: high feet on top, clicks match
        {
            var (top, image) = NpcFrame(a);
            var tex = _textures[image];
            var rect = new Rectangle(top.X - _camera.X, top.Y - _camera.Y, tex.Width, tex.Height);
            if (HitRect(rect, gx, gy) && a.Spawn.Cy > hitCy)
            {
                hit = a;
                hitCy = a.Spawn.Cy;
            }
        }
        return hit;
    }

    // Click an NPC anywhere on its picture: the dialog opens. No reach test.
    private void NpcClick(int gx, int gy)
    {
        var npc = NpcAt(gx, gy);
        if (npc != null) OpenTalk(npc.Spawn.NpcId, byMouse: true);
    }

    private int _reactorClickId;
    private double _reactorClickAt = -1000;

    // Clickable world Reactor under the mouse (skips empty frames, item-sacrifice altars like Zakum, and hidden Von Bon 1058017).
    internal ReactorItem? ReactorAt(int gx, int gy)
    {
        foreach (var r in _mapSession.Reactors)
        {
            if (r.Reactor.Frames.Count == 0 || r.Reactor.ItemId > 0) continue;
            if (_mapSession.Id == PapulatusData.LobbyMap && r.Reactor.Id is >= 2208001 and <= 2208003) continue;
            if ((_mapSession.Id == CraData.VonBonMap && _bossStage > 0 && r.Reactor.Id == CraData.VonBonReactor)
                || (_mapSession.Id == CraData.QueenMap && _bossStage > 0 && r.Reactor.Id == CraData.QueenReactor)
                || (_mapSession.Id == CraData.VellumMap && _bossStage > 0 && r.Reactor.Id == CraData.VellumReactor)) continue;
            if (r.CurrentFrame is not { } f) continue;
            if (!_textures.ContainsKey(f.Image)) continue;
            var tex = _textures[f.Image];
            var rect = new Rectangle(r.Reactor.X + f.Dx - _camera.X, r.Reactor.Y + f.Dy - _camera.Y, tex.Width, tex.Height);
            if (HitRect(rect, gx, gy)) return r.Reactor;
        }
        return null;
    }

    // Single-click on Queen's multi-state mirror reactor (1058019) advances her face immediately; other reactors keep 350ms double-click.
    private bool ReactorClick(int gx, int gy)
    {
        var r = ReactorAt(gx, gy);
        if (r == null) return false;
        if (r.Id == CraData.QueenReactor)
        {
            if (_network.Client is { Connected: true }) _network.SendReactorClick(r.Id);
            else _mapSession.Local?.TryClickReactor(_mapSession.Id, r.Id);
            return true;
        }
        double now = TimeMs;
        if (_reactorClickId == r.Id && now - _reactorClickAt <= 350)
        {
            _reactorClickId = 0;
            _reactorClickAt = -1000;
            if (_network.Client is { Connected: true }) _network.SendReactorClick(r.Id);
            else _mapSession.Local?.TryClickReactor(_mapSession.Id, r.Id);
            return true;
        }
        _reactorClickId = r.Id;
        _reactorClickAt = now;
        return true;
    }

    private string _portalClickPn = "";
    private double _portalClickAt = -1000;

    // Clickable boss-room exit portal under the mouse (e.g. out00 on Gollux Head/Heart, hid00 returning to lobby, Return portal).
    internal PortalItem? PortalAt(int gx, int gy)
    {
        if (!IsBossBattleMap(_mapSession.Id)) return null;
        foreach (var p in _mapSession.Portals)
        {
            var portal = p.Portal;
            if (!IsClickableBossExitPortal(_mapSession.Id, portal)) continue;
            if (_mapSession.Id == GolluxData.HeadMap && !GolluxData.PortalEnabledForPhase(portal.Pn, _bossStage)) continue;
            Rectangle rect;
            if (portal.Frames.Count > 0 && _textures.ContainsKey(portal.Frames[p.Frame].Image))
            {
                var f = portal.Frames[p.Frame];
                var tex = _textures[f.Image];
                rect = new Rectangle(portal.X + f.Dx - _camera.X, portal.Y + f.Dy - _camera.Y, tex.Width, tex.Height);
            }
            else
            {
                // Invisible hid00 exit portals share position with the glowing Gate NPC.
                rect = new Rectangle(portal.X - 36 - _camera.X, portal.Y - 96 - _camera.Y, 72, 96);
            }
            if (HitRect(rect, gx, gy)) return portal;
        }
        return null;
    }

    internal static bool IsClickableBossExitPortal(int mapId, PortalItem p)
    {
        if (p.Return) return true;
        if (p.Pn is "hid00" or "out00" or "pt_nohimeOut" && p.Tm != PortalRules.NoTarget) return true;
        if (mapId == GolluxData.HeadMap && p.Tm == GolluxData.HeartMap) return true;
        if (mapId == GolluxData.HeartMap && p.Tm == GolluxData.LobbyMap) return true;
        if (mapId == PinkBeanData.BanishMap && p.Pn == "in00" && p.Tm == PinkBeanData.BattleMap) return true;
        return false;
    }

    // Double-click (350ms window) on a boss-room exit portal triggers its official leave flow (respecting Gollux stacks >= 1).
    internal bool PortalClick(int gx, int gy)
    {
        var portal = PortalAt(gx, gy);
        if (portal == null) return false;
        double now = TimeMs;
        if (_portalClickPn == portal.Pn && now - _portalClickAt <= 350)
        {
            _portalClickPn = "";
            _portalClickAt = -1000;
            ActivatePortal(portal);
            return true;
        }
        _portalClickPn = portal.Pn;
        _portalClickAt = now;
        return true;
    }
}
