using MushTown.Shared;

namespace MushTown.Client;

// Peers: remote characters, their plate store, and our own plate sync.
public partial class MushTownGame
{
    private void ClearPeers()
    {
        foreach (var r in _remotes.Values) _world.RemoveChild(r.Owner);
        _remotes.Clear();
        _appearances.Clear();
        _peerChairs.Clear();
    }

    // One peer gone (left or walked to another map): the Owner leaves with
    // the dict entry. The name stays (ids never repeat).
    private void RemovePeer(int id)
    {
        _peerChairs.Remove(id);
        if (!_remotes.Remove(id, out var gone)) return;
        _world.RemoveChild(gone.Owner);
    }

    // One peer state: spawn-or-update the pose (a new peer pulls its plate
    // from the session names when the Name beat the first state).
    // The slow fall has no message: a peer's bubble is derived from its pose (fly = floating), so two cases differ from
    // what the character's own client shows (kept on purpose, no extra message): a weapon swing during the float replaces the
    // fly pose, so the peer's bubble goes out and starts again from its first frame when the swing is over; and a boost
    // during the float (Up and Jump together) plays the end effect (special) on the character's own client, while a peer sees
    // fly turn into alert and plays no end effect.
    private void ApplyRemote(RemoteEvent e)
    {
        if (!_remotes.TryGetValue(e.Id, out var p))
        {
            var o = new GameObject();
            p = o.Add(new PeerArt(e.Id, _appearances));
            var plate = o.Add(new PlateArt());
            o.Add(new FloatBubble());
            o.Add(new DeathState());
            o.Add(new PeerPets());
            o.Add(new MoveEffectFx(e.Id));
            _world.AddChild(o);
            _remotes[e.Id] = p;
            if (_peerChairs.TryGetValue(e.Id, out int pendingChair)) p.ChairId = pendingChair;
            if (_names.TryGetValue(e.Id, out var n)) { plate.HasName = true; plate.Name = n.Name; plate.Plate = n.Plate; }
        }
        if (e.Dead && !p.Death.Dead)
        {
            var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)e.X, (int)e.Y);
            p.Death.Die(e.X, ground != null ? SceneMath.FootholdY(ground, (int)e.X) : e.Y);
        }
        else if (!e.Dead && p.Death.Dead)
            p.Death.Revive();
        p.X = e.X;
        p.Y = e.Y;
        p.Action = e.Action;
        p.Bubble.Active = !e.Dead && e.Action == Net.ActFly; // the pose is all a peer sends of the slow fall
        p.Frame = e.Frame;
        p.FacingRight = e.FacingRight;
        p.Faded = e.Faded;
        if (e.Blasted && !p.Blasted) ShowExplosionHit(() => (p.X, p.Y - BodyCentreUp)); // an invincible peer is not hit, so never says so
        p.Blasted = e.Blasted;
        p.Stunned = e.Stunned;
        p.Slowed = e.Slowed;
        p.Reversed = e.Reversed;
        p.Poisoned = e.Poisoned;
        p.Sealed = (e.Extra & Net.StateSeal) != 0;
        p.Seduced = (e.Extra & Net.StateSeduce) != 0;
        p.Petrified = (e.Extra & Net.StatePetrify) != 0;
        p.Pigged = (e.Extra & Net.StatePig) != 0;
        p.BurnStacks = (e.Extra >> Net.StateBurnShift) & Net.StateBurnMask;
        p.PierreHat = (e.Extra >> Net.StateHatShift) & Net.StateHatMask;
        p.BlindSince = e.Blinded ? p.BlindSince ?? _timeMs : null;
        if (e.MinionHit != 0 && e.MinionHit != p.MinionHit) ShowMinionHit(e.MinionHit, () => (p.X, p.Y));
        p.MinionHit = e.MinionHit;
    }

    // Looks can beat the first State: store by player id, and repaint a peer
    // that already exists. A later State then spawns with the stored look.
    private void DrainAppearances()
    {
        while (_network.TryTakeAppearance(out var look))
        {
            _appearances[look.Id] = look;
            SubmitPeerLook(look); // fill the peer's textures in the background: it draws the plain body until they are up
            if (_remotes.TryGetValue(look.Id, out var p)) p.SetAppearance(look);
        }
    }

    // The doll textures one peer's look needs, handed to the background loader (only what the player's own look did not already load).
    private void SubmitPeerLook(AppearanceEvent a) =>
        SubmitLookTextures(Math.Clamp(a.Skin, 0, CharaSlot.SkinCount - 1), a.Equips.ToList(), a.CashWorn.ToList(), a.Hair, a.Face, Net.Actions);

    private bool PeerFrameAllowed(RemoteEvent e)
    {
        string action = Net.ActionName(e.Action);
        if (action == "jump" && _appearances.TryGetValue(e.Id, out var look) && look.Hair != 0)
            GetHairArt(look.Hair, action);
        return e.Frame < FrameCount(action);
    }

    // The character's plate follows the live chara (name + worn ring). Update
    // re-syncs every frame, so equips never go stale; shots sync once after
    // staging. No chara, no plate (CLI sessions).
    private void SyncCharaPlate()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null) return;
        _charaPlate.HasName = true;
        _charaPlate.Name = chara.Name;
        _charaPlate.Plate = PlateFor(chara.WornIds());
    }

    // One cast of a peer: its effect, or the block art of a shield; Rope Lift also puts the hook and chain up (the caster's place and the target height it sent).
    private void ApplyFx(SkillFxEvent f)
    {
        if (f.Map != _mapSession.Id) return; // another map's cast: not shown here
        if (f.Block) { SpawnBlockFx(_wzSkills[f.Skill], f.X, f.Y, f.FacingRight, f.Attacker); return; }
        SpawnCastFx(f.Skill, f.X, f.Y, f.FacingRight, f.Attacker);
        if (f.Skill == WzSkillData.RopeLift) _effects.TakeRope(f.X, f.Y, f.Arg, f.Attacker);
    }

    // The drops that came in: spawns put the drop on the ground (with the enhancement a dropped piece carries), takes play the pickup.
    internal void ApplyNetDrops()
    {
        while (_network.TryTakeDrop(out var d))
        {
            if (d.Map != _mapSession.Id) continue; // another map's loot: not shown here
            if (d.Spawn) ApplyDropSpawn(d.Uid, d.X, d.Y, d.FromX, d.FromY, d.Tab, d.Kind, d.Id, d.Count, d.Amount, d.Fresh, d.State, d.Owner);
            else ApplyDropTake(d.Uid, d.Taker, d.Taker == _network.Client!.PlayerId, d.Kind, d.Id, d.Count, d.Amount);
        }
    }

    // The net of one frame: send our state, then apply what came in: peers, mobs, moves, hurts, drops, casts and the world events.
    private void PumpNet()
    {
        // peers: send our state every frame (24 bytes x 60Hz is nothing on LAN,
        // so no timers), apply theirs as-is (no interpolation yet)
        if (_network.Client != null)
        {
            if (_network.Client.Connected)
            {
                _network.SendState(_mapSession.Id, _mover.X, _mover.Y, Net.ActionCode(_mover.Action), (byte)_combat.Frame, _mover.FacingRight, OwnFaded, _combat.Death.Dead, _combat.Fighter.Stunned, _combat.Fighter.Slowed, OwnBlasted, _combat.Fighter.Invincible, _combat.Fighter.Reversed, OwnStateMore, OwnStateExtra); // Ethereal Form: the others draw us see-through; the statuses: the head animations
                SendPetState(); // after our State: the server places the list by it
            }
            DrainAppearances(); // before states: a new PeerArt takes its look from the table
            DrainChairs();
            while (_network.TryTake(out var e))
                if (e.Gone)
                    RemovePeer(e.Id); // the name stays: ids never repeat, and a map-switch Gone is not a goodbye
                else if (e.Map != _mapSession.Id)
                    RemovePeer(e.Id); // peer on another map: not shown here
                else if (PeerFrameAllowed(e))
                    ApplyRemote(e); // bad frame: not ours, drop it
            while (_network.TryTakePetState(out var pets))
                ApplyPetState(pets); // after the States: a list for a peer that has none yet is dropped, and his next one follows
            DrainSocialNet();
            while (_network.TryTakeMob(out var m))
            {
                if (m.Map != _mapSession.Id) continue; // another map's fight: not shown here
                if (m.Take) ApplyMobTake(m.Uid); // a mob leaving without dying (T-20261222110325)
                else if (m.Spawn) ApplySpawnFull(m.Uid, m.Mob, m.X, m.Y, m.MaxHp, m.HpLeft, m.FacingRight, m.FirstAction, m.RegenElapsedMs);
                else ApplyHit(m.Uid, m.Damage, m.HpLeft, m.Attacker == _network.Client.PlayerId, m.Exp, m.Skill, m.Crit, m.Settle, m.MpGain, m.Dot);
            }
            while (_network.TryTakeMove(out var mv))
            {
                if (mv.Map != _mapSession.Id) continue; // another map's walk: not shown here
                ApplyMove(mv.Uid, mv.X, mv.Y, mv.FacingRight);
            }
            while (_network.TryTakeHurt(out var h))
            {
                if (h.Map != _mapSession.Id) continue; // another map's touch: not ours (we moved since)
                if (!ApplyHurt(h.Damage, h.Uid, h.Mob, status: h.Status, statusMs: h.StatusMs)) continue;
                while (_network.TryTakeHurt(out _)) { } // died: drop touches judged at the corpse
                break;
            }
            ApplyNetDrops();
            while (_network.TryTakeFx(out var f))
                ApplyFx(f);
            _events.Route(_network.TakeWorldEvents(NetEvents)); // the events of the world, after the casts they follow (see RegisterWorldEvents)
            while (_network.TryTakeBossCall(out var call))
                FollowLeaderIn(call); // last: it changes the map, and what came before it is the old map's
            if (!_network.Client.Connected && _remotes.Count > 0)
                ClearPeers(); // link lost: peers vanish, the local world takes over
            if (!_network.Client.Connected && (PartyMembers.Length > 0 || PartyAsk != null || PartyPlayers.Length > 0))
                ClearParty(); // link lost: the party is gone with it
            if (!_network.Client.Connected && _mapSession.Local == null)
            {
                StartLocalWorld(); // link lost: a fresh local world keeps the mobs working (kills come back: the drop resets the session)
                SyncPlatforms(false); // and it has no flame: the side platforms go (T-20261223194333)
            }
        }
    }
}
