using System.Diagnostics;
using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The cash shop is a scene, not a panel over the world: the player leaves
// the map, the world keeps running, and only the shop is drawn. The server
// gets one CashShop frame and the next State re-enters the saved spot.
public partial class MushTownGame
{
    private bool _cashShopScene;
    private float _localTickRestMs; // the part of a millisecond the local world has not been given yet

    internal bool CashShopOpen => _cashShopWindow.Show;

    // Called by CashShopWindow.OnShown, after Show is set.
    internal void EnterCashShop()
    {
        StandUpFromChair();
        CancelRopeLift(); // a rise stops on entering the shop (the same as a toggle turning off)
        ClearMoveFx();
        _cashShopScene = true;
        _combat.Fighter.Toggles.Clear(); // a toggle skill (Inferno Aura) is turned off by entering the shop (the user's call, 2026-12-01, the same as Ifrit)
        ClearHeld(); // first: a worn piece or skin in hand goes back and the equipment window repaints; the Return below takes the rest
        _hand.Return();
        _uiScene.ClearHover();
        if (_shot.Path != null) return; // shots have no world/session to leave

        if (_network.Client != null && _network.Client.Connected)
        {
            _network.SendCashShop();
            ClearPeers(); // the peer states are map events: idle while away
            ClearMobs();
            ClearDrops();
        }
        else if (_mapSession.Local == null)
        {
            StartLocalWorld(); // a solo session still has a world to tick
        }
        long beforeMusic = _shopEntry == null ? 0 : Stopwatch.GetTimestamp();
        PlayScreenBgm();
        if (_shopEntry != null)
        {
            _shopEntry.Shown = Stopwatch.GetTimestamp();
            _shopEntry.MusicTicks = _shopEntry.Shown - beforeMusic;
        }
    }

    // Called by CashShopWindow.OnClosed: come back at the saved spot.
    internal void LeaveCashShop()
    {
        if (!_cashShopScene) return;
        _shopEntry = null;
        _cashShopScene = false;
        if (_shot.Path == null && _network.Client != null && _network.Client.Connected)
        {
            ClearPeers();
            ClearMobs();
            ClearDrops();
            DropNumbers();
            DropFx();
            _network.SendState(_mapSession.Id, _mover.X, _mover.Y, Net.ActStand, 0, _mover.FacingRight, OwnFaded, _combat.Death.Dead, _combat.Fighter.Stunned, _combat.Fighter.Slowed, invincible: _combat.Fighter.Invincible, reversed: _combat.Fighter.Reversed, more: OwnStateMore, extra: OwnStateExtra);
        }
        PlayScreenBgm();
    }

    // The shop is open: drain the social queues (chat, party, announcements),
    // discard map events, and tick the solo world without a player.
    private void UpdateCashShop(float dt, int dtMs, GameTime gameTime)
    {
        if (_network.Client != null)
        {
            DrainSocialNet();
            DiscardMapNet();
            if (!_network.Client.Connected)
            {
                ClearPeers();
                ClearParty();
                if (_mapSession.Local == null) StartLocalWorld();
            }
        }
        else if (_mapSession.Local == null)
        {
            StartLocalWorld();
        }
        TickLocalWorld(dtMs, withPlayer: false);
        _uiScene.Update(dt);
        _cashShopWindow.UpdatePreview(dtMs);
        base.Update(gameTime);
    }

    // The social half of the net drain, shared by the world and the shop.
    private void DrainSocialNet()
    {
        DrainAppearances();
        while (_network.TryTakeName(out var n))
        {
            _names[n.Id] = n;
            if (_remotes.TryGetValue(n.Id, out var p))
            {
                var plate = p.Owner.Get<PlateArt>()!;
                plate.HasName = true;
                plate.Name = n.Name;
                plate.Plate = n.Plate;
            }
        }
        while (_network.TryTakeChat(out var chat)) _chatWindow.AddLine(chat.Name, chat.Text);
        while (_network.TryTakeParty(out var party)) SetPartyMembers(party.Members);
        while (_network.TryTakePartyPlayers(out var players)) SetPartyPlayers(players.Players);
        while (_network.TryTakePartyAsk(out var ask)) SetPartyAsk(ask);
        while (_network.TryTakeExp(out long exp))
        {
            LogEvent($"party share +{exp} exp");
            GainExp(exp);
        }
        // Quest events drain before mob hits: a level-up inside ApplyHit
        // re-syncs, and the sync must carry the counters this frame's kills
        // pushed (not wipe them on the server's copy).
        while (_network.TryTakeQuest(out var q))
        {
            if (q.Kill) ApplyQuestKill(q);
            else ApplyQuestOk(q);
        }
    }

    private void DiscardMapNet()
    {
        while (_network.TryTake(out _)) { }
        while (_network.TryTakeMob(out _)) { }
        while (_network.TryTakeMove(out _)) { }
        while (_network.TryTakeHurt(out _)) { }
        while (_network.TryTakeDrop(out _)) { }
        while (_network.TryTakeFx(out _)) { }
        while (_network.TryTakeBossCall(out _)) { } // we are not in the lobby: the leader goes without us
        _network.TakeWorldEvents(ShopDiscardedEvents);
    }

    // The local world's one step. The shop calls it with no player: mobs keep
    // moving and respawning, but nothing can hit the player who is away.
    private void TickLocalWorld(float dtMs, bool withPlayer)
    {
        if (_mapSession.Local == null) return;
        _localTickRestMs += dtMs; // the world steps in whole ms: what a frame leaves over goes to the next (a 60 Hz frame is 16.67 ms)
        int ms = (int)_localTickRestMs;
        _localTickRestMs -= ms;
        var players = new List<(int id, int map, float x, float y)>();
        if (withPlayer) players.Add((0, _mapSession.Id, _mover.X, _mover.Y));
        _mapSession.Local.Players.SetProne(0, _mover.Action == "prone"); // the hit box of the hurts
        var ev = _mapSession.Local.Tick(ms, players);
        _mapSession.Local.DiscardChangeQueues(); // a local world reads stacks and DoT icons from the world, so the queues are not sent anywhere
        foreach (var s in ev.Strikes) ApplyHit(s.hit.Uid, s.hit.Damage, s.hit.HpLeft, true, s.hit.Exp, s.hit.Skill, s.hit.Crit, s.hit.Settle, s.hit.MpGain, s.hit.Dot); // the balls that arrived
        if (ev.Strikes.Count > 0) DrainDrops(_mapSession.Local);
        ApplyWorldFx(_mapSession.Local); // a ball that landed now may have started Ignite's wall
        foreach (var mv in ev.Moves) ApplyMove(mv.Uid, mv.X, mv.Y, mv.FacingRight);
        foreach (var h in ev.Hurts)
            if (ApplyHurt(h.Damage, h.Uid, h.Mob, status: h.Status, statusMs: h.StatusMs))
                break;
        ApplySpawns(ev.Spawns);
        foreach (var t in ev.Takes)
        {
            _localCashDrops.Remove(t.uid);
            if (_drops.Remove(t.uid, out var gone)) _world.RemoveChild(gone.Owner);
        }
        foreach (var t in ev.MobTakes) ApplyMobTake(t.uid); // mobs leaving without dying: the view goes, a same-uid drop stays (T-20261222110325)
    }
}
