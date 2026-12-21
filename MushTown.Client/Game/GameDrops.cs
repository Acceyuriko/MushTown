using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Drops: ground loot views, spawn/take application.
public partial class MushTownGame
{
    // Ground meso art: the four tiers and their WZ origins live in MesoArt (Shared).
    private static readonly string[] MesoImages = Enumerable.Range(0, MesoArt.Ids.Length).Select(MesoArt.Image).ToArray();
    private readonly Dictionary<int, CashPiece> _localCashDrops = new();
    private readonly List<SacrificeShadow> _sacrificeShadows = new(); // eaten offerings still fading on the ground (T-20261221230603)

    private void ClearDrops()
    {
        foreach (var d in _drops.Values) _world.RemoveChild(d.Owner);
        _drops.Clear();
        foreach (var s in _sacrificeShadows) _world.RemoveChild(s.Owner);
        _sacrificeShadows.Clear();
        _pickupSent.Clear();
    }

    // One ground drop: items stand on their texture centre, mesos on their WZ
    // origin. Both spin while falling, bob at rest, and fly to the taker.
    private void DrawDrop(DropArt d)
    {
        bool mesos = d.Kind == DropKind.Mesos;
        int tier = mesos ? MesoArt.Tier(d.Amount) : 0;
        string image = mesos ? MesoImages[tier] : _items[d.Id].Image;
        var tex = _textures[image];
        float x = d.X, y = d.Y;
        if (d.State == DropState.Falling)
        {
            float t = Math.Min(1f, d.SpawnMs / DropArt.FallMs);
            x = MathHelper.Lerp(d.FromX, d.X, t);
            y = MathHelper.Lerp(d.FromY, d.Y, t) - 40f * MathF.Sin(MathF.PI * t);
        }
        else if (d.State == DropState.Taken)
        {
            float t = Math.Min(1f, d.SpawnMs / DropArt.TakeMs);
            var (tx, ty) = TakerPos(d);
            x = MathHelper.Lerp(d.X, tx, t);
            y = MathHelper.Lerp(d.Y, ty - 30f, t) - 20f * MathF.Sin(MathF.PI * t);
        }
        float bob = d.State == DropState.Resting ? MathF.Sin(d.SpawnMs / 250f + d.BobPhase) * 2f : 0f;
        var centre = new Vector2(tex.Width / 2f, tex.Height / 2f);
        if (mesos)
        {
            var origin = new Vector2(MesoArt.Origins[tier].X, MesoArt.Origins[tier].Y);
            var topLeft = new Vector2(x - _camera.X - origin.X, y - _camera.Y - origin.Y + bob);
            _spriteBatch.Draw(tex, topLeft + centre, null, Color.White,
                d.Rotation, centre, 1f, SpriteEffects.None, 0f);
        }
        else
        {
            _spriteBatch.Draw(tex,
                new Vector2(x - _camera.X, y - _camera.Y - tex.Height / 2f + bob), null, Color.White,
                d.Rotation, centre, 1f, SpriteEffects.None, 0f);
        }
    }

    // The live feet of the player a take flies to. Our own takes fly to us, or to the pet that took it;
    // a remote taker missing from this map ends at the drop point instead.
    private (float X, float Y) TakerPos(DropArt d)
    {
        if (d.PetPicker is { } pet && _pets.Contains(pet)) return (pet.X, pet.Y); // a pet taken back during the flight: it ends at the player
        if (d.Taker > 0 && d.Taker != _network.Client?.PlayerId)
            return _remotes.TryGetValue(d.Taker, out var r) ? (r.X, r.Y) : (d.X, d.Y);
        return (_mover.X, _mover.Y);
    }

    // One drop landed: mesos draw their amount tier, items their own icon. Fresh
    // kill drops land in view: every local judge drains right after striking
    // (net play gets them pushed instead).
    private void DrainDrops(MobWorld world, bool animate = true)
    {
        foreach (var d in world.TakeDrops())
            ApplyDropSpawn(d.Uid, d.X, d.Y, d.FromX, d.FromY, d.Tab, d.Kind, d.Id, d.Count, d.Amount, animate, null, d.Owner);
    }

    // enhance is the enhancement a dropped piece carries on the wire: the drop holds a piece (Uid 0, the taker gives it its own) with it.
    private void ApplyDropSpawn(int uid, float x, float y, float fromX, float fromY, string tab,
        int kind, int id, int count, long amount, bool animate = true, EquipEnhance? enhance = null, int owner = -1)
    {
        // A refused sacrifice lands its ordinary Eye here: the local shadow of the
        // guess is replaced by the real drop. (A landed sacrifice spawns no drop, so
        // nothing replaces its shadow; it fades out on its own.)
        for (int i = _sacrificeShadows.Count - 1; i >= 0; i--)
        {
            var s = _sacrificeShadows[i];
            if (s.ItemId == id && InAltarBox(id, s.X, s.Y))
            {
                _world.RemoveChild(s.Owner);
                _sacrificeShadows.RemoveAt(i);
            }
        }
        var o = new GameObject();
        _drops[uid] = o.Add(new DropArt
        {
            FromX = fromX,
            FromY = fromY,
            X = x,
            Y = y,
            SpawnMs = 0,
            State = animate ? DropState.Falling : DropState.Resting,
            Rotation = 0,
            BobPhase = uid * 0.73f,
            OwnerId = owner,
            Tab = tab,
            Kind = kind,
            Id = id,
            Count = count,
            Amount = amount,
            Piece = enhance == null ? null : new EquipPiece { ItemId = id, Enhance = enhance },
            CashPiece = _localCashDrops.GetValueOrDefault(uid),
        });
        _world.AddChild(o);
    }

    // One drop gone: everyone sees the take animation, the taker claims the
    // loot. taker 0 means expired: remove at once, no pickup animation.
    private void ApplyDropTake(int uid, int taker, bool mine, int kind, int id, int count, long amount)
    {
        if (_drops.TryGetValue(uid, out var gone))
        {
            if (taker == 0)
            {
                _drops.Remove(uid);
                _world.RemoveChild(gone.Owner);
            }
            else
            {
                gone.State = DropState.Taken;
                gone.SpawnMs = 0;
                gone.Rotation = 0;
                gone.Taker = taker;
                if (!mine || !PetAskLive(gone)) gone.PetPicker = null; // another player won the race, or no live ask of our pet: it flies to him / to us
            }
        }
        _localCashDrops.Remove(uid);
        var chara = _save?.Slots[_slot];
        if (!mine || chara == null) return;
        PlaySfx("pickup");
        if (kind == DropKind.Mesos)
        {
            chara.Mesos += amount;
            LogEvent($"picked up {amount} mesos");
        }
        else // the server only drops known ids
        {
            // An Arcane Symbol never enters the bag (T-20261208224304): it goes straight into its area's slot, or adds a point
            // of exp to the symbol already there, wherever the pickup happened.
            if (ArcaneLoadout.Gain(chara, id))
            {
                LogEvent($"picked up {_items[id].Name}");
                SymbolSetChanged();
                return;
            }
            // A Medal of Honor never enters the bag either (T-20261210111044): the pickup adds its Honor EXP at once. The open reroll window and the ability page redraw (AbilityChanged).
            if (_items[id].HonorExp > 0)
            {
                InnerAbility.AddHonor(chara, _items[id].HonorExp * count);
                LogEvent($"You have gained Honor EXP (+{_items[id].HonorExp * count})");
                AbilityChanged();
                return;
            }
            string tab = DropBagRule.FromSource(gone?.Tab ?? "", _items[id]);
            var piece = gone?.Piece;
            var cashPiece = gone?.CashPiece;
            bool added = cashPiece != null ? Inventory.AddCashPiece(chara, cashPiece) : Inventory.TakeIn(chara, tab, id, count, piece, _items, _rng);
            if (!added)
            {
                // A second pickup can arrive before the first bag update:
                // put the item back on the ground instead of losing it.
                if (_network.Client != null && _network.Client.Connected) _network.SendDropItem(id, count, tab, piece?.Enhance);
                else if (_mapSession.Local != null)
                {
                    if (cashPiece != null) DropCashToGround(cashPiece);
                    else DropToGround(tab, id, count, piece);
                }
                return;
            }
            if (tab == "cash" && Inventory.IsCashPiece(id)) SaveChara();
            LogEvent($"picked up {_items[id].Name} x{count}");
        }
    }

    // The eaten offering still lies on the ground 1 s fading (T-20261221230603; the
    // altar-reactor fade of T-20261221213322 is gone): the judge eats the Eye the same
    // beat it leaves the bag, so without this shadow the drop would vanish at once.
    // Offline the judge is synchronous; online the sacrificer shows it on a guess and
    // the refused real drop replaces it (ApplyDropSpawn). Other clients get no signal
    // until the body arrives and fades in. Local only, never pickupable.
    private void SpawnSacrificeShadow(int itemId, float x, float y)
    {
        var o = new GameObject();
        var shadow = o.Add(new SacrificeShadow { ItemId = itemId, X = x, Y = y });
        _world.AddChild(o);
        _sacrificeShadows.Add(shadow);
    }

    // The shadow rests like a landed drop icon, fading by its age.
    private void DrawSacrificeShadow(SacrificeShadow s)
    {
        var tex = _textures[_items[s.ItemId].Image];
        _spriteBatch.Draw(tex,
            new Vector2(s.X - _camera.X, s.Y - _camera.Y - tex.Height / 2f), null,
            new Color(1, 1, 1, s.Alpha), 0f, new Vector2(tex.Width / 2f, tex.Height / 2f), 1f, SpriteEffects.None, 0f);
    }

    // Finished shadows leave the world and the list (swept beside DropArt's sweep).
    private void CollectDeadShadows()
    {
        for (int i = _sacrificeShadows.Count - 1; i >= 0; i--)
            if (_sacrificeShadows[i].Owner.Dead)
            {
                _world.RemoveChild(_sacrificeShadows[i].Owner);
                _sacrificeShadows.RemoveAt(i);
            }
    }

    private bool InAltarBox(int itemId, float x, float y)
    {
        foreach (var r in _mapSession.Reactors)
            if (r.Reactor.ItemId == itemId && r.Reactor.Contains(x, y)) return true;
        return false;
    }

    // Would this bag drop feed an altar judge on this map (the same item, count and box
    // the server checks)? The online shadow's gate.
    private bool AltarSacrificeLooks(string tab, int id, int count)
    {
        if (tab != "etc") return false;
        foreach (var r in _mapSession.Reactors)
            if (r.Reactor.ItemId == id && r.Reactor.Count == count && r.Reactor.Contains(_mover.X, _mover.Y)) return true;
        return false;
    }

    // One item of this game's own bag on the local ground. A dropped piece stays on its drop, so whoever picks it up gets the same piece back.
    // Only a deliberate bag drop passes judgeAltar: the offline local world then judges
    // the altar the same way the server does, and a fired sacrifice leaves no ground
    // drop (the bag already paid for it). A put-back of a pickup the bag could not take
    // lands again even inside the altar's box, unjudged.
    private void DropToGround(string tab, int id, int count, EquipPiece? piece, bool judgeAltar = false)
    {
        if (judgeAltar && _mapSession.Local!.TryAltarSacrifice(_mapSession.Id, _mover.X, _mover.Y, tab, id, count))
        {
            // The fired altar starts the boss fight's wait (T-20261220213446): the
            // local world plants the body 1 s later (T-20261221230603), its spawn and
            // stage-1 BossState arriving with that tick like every local spawn (the
            // stage is stored, then the spawn wears it — see ApplyBossState).
            _mapSession.Local.SummonBossBody(_mapSession.Id);
            SpawnSacrificeShadow(id, _mover.X, _mover.Y); // the eaten Eye fades on the ground while the body waits
            return;
        }
        var drop = _mapSession.Local!.DropItem(_mapSession.Id, _mover.X, _mover.Y, tab, DropKind.Item, id, count, state: piece?.Enhance?.Encode()); // the state is for a replay after a map change
        DrainDrops(_mapSession.Local);
        _drops[drop.Uid].Piece = piece;
    }

    private void DropCashToGround(CashPiece piece)
    {
        var drop = _mapSession.Local!.DropItem(_mapSession.Id, _mover.X, _mover.Y, "cash", DropKind.Item, piece.ItemId, 1);
        _localCashDrops[drop.Uid] = piece;
        DrainDrops(_mapSession.Local);
    }

    // The drop-z shot (T-20261221002830): one item from the bag through the same DropToGround a bag click uses, and one monster
    // drop resting beside it, both on the player's feet line so the picture shows both drawn in front of him.
    private void PoseDropZ()
    {
        DropToGround("use", 2000001, 1, null);
        ApplyDropSpawn(9101, _mover.X + 20f, _mover.Y, _mover.X + 20f, _mover.Y - 30f, "equip",
            DropKind.Item, 1040012, 1, 0, false, null, 0);
        SnapCamera();
    }

    // The drop Z asks for: the nearest resting one inside the judge box that the bag can take (a full bag leaves it on the ground; the client
    // pre-filters the box, so a nearer-but-out drop never blocks one), and 0 for none. A drop already asked for while Z is held, or one that a
    // pet asked for first (it flies to that pet), is not asked for again.
    private int ZPickupTarget()
    {
        _pickupSent.RemoveWhere(uid => !_drops.ContainsKey(uid));
        var chara = _save?.Slots[_slot];
        int best = 0;
        float bestD2 = float.MaxValue;
        foreach (var kv in _drops)
        {
            if (kv.Value.State != DropState.Resting) continue;
            if (_pickupSent.Contains(kv.Key)) continue; // one request per drop
            if (PetAskLive(kv.Value)) continue; // a pet asked for it first: it stays the pet's
            float dx = kv.Value.X - _mover.X, dy = kv.Value.Y - _mover.Y;
            if (Math.Abs(dx) > MobWorld.PickDx || Math.Abs(dy) > MobWorld.PickDy) continue;
            if (chara != null && !CanTakeDrop(kv.Value, chara)) continue;
            float d2 = dx * dx + dy * dy;
            if (d2 < bestD2) { bestD2 = d2; best = kv.Key; }
        }
        return best;
    }

    // A pickup only goes out when the bag can take it: the ground drop stays
    // put on a full tab. An Arcane Symbol and a Medal of Honor need no bag room: neither enters the bag.
    private bool CanTakeDrop(DropArt d, CharaSlot chara)
    {
        if (d.Kind == DropKind.Mesos) return true;
        if (ArcaneSymbol.AreaOf(d.Id) >= 0 || _items[d.Id].HonorExp > 0) return true;
        return Inventory.CanAdd(chara, d.Tab, d.Id, d.Count);
    }
}
