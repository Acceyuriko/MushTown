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
    private readonly List<EyeThrow> _eyeThrows = new(); // Eyes on their way down: judged on landing (T-20261222100913)

    private void ClearDrops()
    {
        foreach (var d in _drops.Values) _world.RemoveChild(d.Owner);
        _drops.Clear();
        foreach (var s in _sacrificeShadows) _world.RemoveChild(s.Owner);
        _sacrificeShadows.Clear();
        foreach (var t in _eyeThrows) RefundEyeThrow(t); // an Eye still in flight has nowhere to land (map change, disconnect): back to the bag, saved
        foreach (var t in _eyeThrows) _world.RemoveChild(t.Owner);
        _eyeThrows.Clear();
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
            // Papulatus instant runOnPickup items: curse time adjusters (2437606 x2, 2437607 /2) and roulette time-travel items (2437659..2437664).
            if (PapulatusData.IsInstantPickupItem(id))
            {
                if (_mapSession.Local?.ApplyPapulatusTimeItem(0, _mapSession.Id, id) == true)
                {
                    if (PapulatusData.IsTimeTravelItem(id))
                        LogEvent($"Time hand moved +{PapulatusData.TimeTravelLabel(id)}!");
                    else
                        LogEvent(id == PapulatusData.TimeDoubleItemId ? "Your time doubled!" : "Your time was halved!");
                }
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
            if (MedalCollection.IsMedalId(id) && MedalCollection.HasCopy(chara, id))
            {
                LogEvent("You already have this medal.");
                if (_network.Client != null && _network.Client.Connected) _network.SendDropItem(id, count, tab, piece?.Enhance, price: amount);
                else if (_mapSession.Local != null) DropToGround(tab, id, count, piece, amount);
                return;
            }
            bool added = cashPiece != null ? Inventory.AddCashPiece(chara, cashPiece) : Inventory.TakeIn(chara, tab, id, count, piece, _items, _rng, amount); // an item's amount is its own sell price
            if (!added)
            {
                // A second pickup can arrive before the first bag update:
                // put the item back on the ground instead of losing it.
                if (_network.Client != null && _network.Client.Connected) _network.SendDropItem(id, count, tab, piece?.Enhance, price: amount);
                else if (_mapSession.Local != null)
                {
                    if (cashPiece != null) DropCashToGround(cashPiece);
                    else DropToGround(tab, id, count, piece, amount);
                }
                return;
            }
            if (tab == "cash" && Inventory.IsCashPiece(id)) SaveChara();
            LogEvent($"picked up {_items[id].Name} x{count}");
        }
    }

    // One Eye of Fire leaving the bag toward an altar (T-20261222100913): it first plays
    // the normal drop throw — popped from the feet, spinning down to the ground below
    // (the server drop's own landing math) — and only on landing does the altar flow
    // start (ResolveEyeLanding): judged, eaten, and fading as a shadow, or an ordinary
    // ground drop. Local only: in no drop dict, unpickable in flight.
    private void StartEyeThrow(string tab, int id, int count)
    {
        var map = _mapSession.Map;
        float landX = Math.Clamp(_mover.X, map.Info.VrLeft, map.Info.VrRight);
        var ground = SceneMath.GroundBelow(map.Footholds, (int)Math.Floor(landX), (int)Math.Ceiling(_mover.Y));
        float landY = ground == null ? _mover.Y : SceneMath.FootholdY(ground, (int)Math.Floor(landX));
        var o = new GameObject();
        _eyeThrows.Add(o.Add(new EyeThrow { Tab = tab, ItemId = id, Count = count, FromX = _mover.X, FromY = _mover.Y, X = landX, Y = landY }));
        _world.AddChild(o);
    }

    // The throw in flight: the same pop as a Falling drop (DrawDrop) — from the feet to
    // the landing point over FallMs with the 40 px arc, two turns of spin.
    private void DrawEyeThrow(EyeThrow t)
    {
        var tex = _textures[_items[t.ItemId].Image];
        float k = Math.Min(1f, t.ElapsedMs / DropArt.FallMs);
        float x = MathHelper.Lerp(t.FromX, t.X, k);
        float y = MathHelper.Lerp(t.FromY, t.Y, k) - 40f * MathF.Sin(MathF.PI * k);
        var centre = new Vector2(tex.Width / 2f, tex.Height / 2f);
        _spriteBatch.Draw(tex,
            new Vector2(x - _camera.X, y - _camera.Y - tex.Height / 2f), null, Color.White,
            k * MathF.PI * 4f, centre, 1f, SpriteEffects.None, 0f);
    }

    // Landed Eyes are judged (the sweep beside CollectDeadShadows): the throw is over,
    // the altar flow starts now.
    private void ResolveLandedEyes()
    {
        for (int i = _eyeThrows.Count - 1; i >= 0; i--)
        {
            var t = _eyeThrows[i];
            if (!t.Landed) continue;
            _eyeThrows.RemoveAt(i);
            _world.RemoveChild(t.Owner);
            ResolveEyeLanding(t);
        }
    }

    // One landed Eye: does the altar take it here? Offline the local world judges at the
    // landing point (a hit fires the fight's wait and the shadow fades; a refusal lands
    // it as an ordinary resting drop where it fell). Online the wire goes out now, with
    // the sacrifice flag when the landing looks like the altar's; the server judges with
    // its sighting of the sender then, and a hit shows our shadow (a refused real drop
    // replaces it, ApplyDropSpawn). No world to judge or send into (the link dropped, or
    // the local world stopped mid-flight): the Eye goes back to the bag, saved — never
    // eaten by a missing judge (T-20261222100913 rework).
    private void ResolveEyeLanding(EyeThrow t)
    {
        if (_network.Client != null && _network.Client.Connected)
        {
            bool looks = AltarLooksAt(t.Tab, t.ItemId, t.Count, t.X, t.Y);
            if (!_network.SendDropItem(t.ItemId, t.Count, t.Tab, null, sacrifice: looks))
            {
                RefundEyeThrow(t); // the send died mid-flight: the Eye goes back to the bag
                return;
            }
            if (looks) SpawnSacrificeShadow(t.ItemId, t.X, t.Y);
            return;
        }
        if (_mapSession.Local == null) { RefundEyeThrow(t); return; } // no link and no local world: back to the bag
        if (_mapSession.Local.TryAltarSacrifice(_mapSession.Id, t.X, t.Y, t.Tab, t.ItemId, t.Count))
        {
            // The fired altar starts the boss fight's wait (T-20261220213446): the
            // local world plants the body 1 s later (T-20261221230603), its spawn and
            // stage-1 BossState arriving with that tick like every local spawn (the
            // stage is stored, then the spawn wears it — see ApplyBossState).
            _mapSession.Local.SummonBossBody(_mapSession.Id);
            SpawnSacrificeShadow(t.ItemId, t.X, t.Y); // the eaten Eye fades on the ground while the body waits
            return;
        }
        var drop = _mapSession.Local.DropItem(_mapSession.Id, t.X, t.Y, t.Tab, DropKind.Item, t.ItemId, t.Count);
        DrainDrops(_mapSession.Local);
        if (_drops.TryGetValue(drop.Uid, out var art)) { art.State = DropState.Resting; art.SpawnMs = 0; art.Rotation = 0; } // it already landed: rest where it fell
    }

    // An Eye whose throw cannot be judged or sent (link dropped, local world stopped,
    // drops cleared in flight) goes back to the bag instead of vanishing, and the bag
    // count is saved right away — the throw already paid it out at bag-drop time.
    private void RefundEyeThrow(EyeThrow t)
    {
        if (_save?.Slots[_slot] is { } chara) Inventory.Add(chara, t.Tab, t.ItemId, t.Count);
        SaveChara();
    }

    // The eaten offering still lies on the ground 1 s fading (T-20261221230603; the
    // altar-reactor fade of T-20261221213322 is gone): the judge eats the Eye the beat
    // its throw lands (ResolveEyeLanding), so without this shadow the landed Eye would
    // vanish at once. Other clients get no signal until the body arrives and fades in.
    // Local only, never pickupable.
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

    // Would a drop of this item/count at this point feed an altar judge on this map (the
    // same item, count and box the server checks)? The Eye throw's landing gate.
    private bool AltarLooksAt(string tab, int id, int count, float x, float y)
    {
        if (tab != "etc") return false;
        foreach (var r in _mapSession.Reactors)
            if (r.Reactor.ItemId == id && r.Reactor.Count == count && r.Reactor.Contains(x, y)) return true;
        return false;
    }

    // Would a deliberate bag drop feed an altar judge (at the dropper's feet, where its
    // throw starts)? The Eye throw's start gate.
    private bool AltarSacrificeLooks(string tab, int id, int count) =>
        AltarLooksAt(tab, id, count, _mover.X, _mover.Y);

    // One item of this game's own bag on the local ground. A dropped piece stays on its drop, so whoever picks it up gets the same piece back.
    // Altar sacrifices never come through here: a deliberate Eye drop starts an EyeThrow
    // instead (HudInventory.DropFromBag) and is judged on landing. A put-back of a pickup
    // the bag could not take lands again even inside the altar's box, unjudged.
    private void DropToGround(string tab, int id, int count, EquipPiece? piece, long price = 0)
    {
        var drop = _mapSession.Local!.DropItem(_mapSession.Id, _mover.X, _mover.Y, tab, DropKind.Item, id, count, price, piece?.Enhance?.Encode()); // the state is for a replay after a map change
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
        if (ArcaneSymbol.AreaOf(d.Id) >= 0 || _items[d.Id].HonorExp > 0 || PapulatusData.IsInstantPickupItem(d.Id)) return true;
        if (MedalCollection.IsMedalId(d.Id) && MedalCollection.HasCopy(chara, d.Id)) return false;
        return Inventory.CanAdd(chara, d.Tab, d.Id, d.Count, d.Amount);
    }
}
