using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The pets beside the player (T-20261212142742): one view per Pet page box, the art of its kind read once, the list the scene draws,
// and the shots that pose them. These are the local player's own; the pets of the other players are GamePeerPets (T-20261212142743).
public partial class MushTownGame
{
    private readonly List<PetView> _pets = new(); // the live views, in the order they went on, pressed together by list position
    private readonly Dictionary<int, PetArt> _petArts = new();
    private readonly Dictionary<(int Gear, int Pet), PetArt> _petGearArts = new();
    private UiFramesData? _petTeleport;

    // The player as a pet sees him this frame: the feet, which way he faces, the ground he stands on, whether he is on a rope or ladder.
    internal PetOwner OwnerNow => new(_mover.X, _mover.Y, _mover.FacingRight, _mover.Ground, _mover.Climb != null);

    // One view per equipped pet, in the order they went on and pressed together by list position. It runs every frame, so a pet taken
    // back, a swap, another character and a relog leave no view behind: the Pet page is the only truth. Only call this outside the tree
    // step (it adds and removes nodes).
    private void SyncPets()
    {
        var slots = Chara?.PetSlots;
        for (int i = _pets.Count - 1; i >= 0; i--)
            if (slots == null || slots[_pets[i].Slot] is not { } piece || piece.Uid != _pets[i].Uid || piece.ItemId != _pets[i].ItemId)
                DropPet(_pets[i]);
        if (slots == null) return;
        for (int slot = 0; slot < PetEquipment.Capacity; slot++)
            if (slots[slot] is { } pet && !_pets.Any(p => p.Slot == slot))
                AddPet(slot, pet);
        for (int i = 0; i < _pets.Count; i++) _pets[i].Index = i; // the order they went on, pressed together: an empty box moves the rest up
        foreach (var view in _pets) // the equipment on the page shows on its pet at once, and a take-off clears it (the view itself stays where it walks)
        {
            int gearId = slots![view.Slot]!.Gear?.ItemId ?? 0;
            if (gearId != view.GearId) SetPetGear(view, gearId);
        }
    }

    private void AddPet(int slot, CashPiece piece)
    {
        var art = PetArtOf(piece.ItemId);
        var view = NewPetView(art, piece.ItemId, () => OwnerNow, slot, piece.Uid, _pets.Count, 0);
        _world.AddChild(view.Owner);
        _pets.Add(view);
        foreach (var frames in art.Actions.Values)
            foreach (var frame in frames) LoadTexture(frame.Image);
    }

    // One pet view beside the player the master gives (the local player, or a peer: GamePeerPets), on this map, with its burst: put beside him at once
    // (it never walks in from the corner of the map, and that is not a teleport), straight onto his back when he is on a rope, so the first Update does
    // not start a burst. The caller adds its object to the tree.
    private PetView NewPetView(PetArt art, int itemId, Func<PetOwner> master, int slot, int uid, int index, int randomOwnerId)
    {
        var o = new GameObject();
        var fx = o.Add(new PetTeleportFx()); // stepped before the view, so a teleport started this frame still draws its first frame
        var view = o.Add(new PetView { Master = master, Map = () => _mapSession.Map, Teleport = fx, Slot = slot, Index = index, Uid = uid, ItemId = itemId, RandomOwnerId = randomOwnerId, Data = art });
        var owner = master();
        view.Place(owner, false);
        if (owner.OnRope)
        {
            view.OnBack = true; // equipped on a rope: straight onto his back, so the first Update does not start a burst
            view.X = owner.X;
            view.Y = owner.Y;
        }
        return view;
    }

    // A pet beside the cash shop's preview actor (T-20261212200505): the same view and rules as a world pet, but it follows the given
    // player on the given map and lives outside the world tree; the shop steps it (TreeUpdate.UpdateObject on its Owner) and draws it.
    internal PetView PreviewPet(int itemId, Func<PetOwner> master, Func<MapData> map)
    {
        var art = PetArtOf(itemId);
        var o = new GameObject();
        var fx = o.Add(new PetTeleportFx());
        var view = o.Add(new PetView { Master = master, Map = map, Teleport = fx, Slot = 0, ItemId = itemId, Data = art });
        view.Place(master(), false);
        foreach (var frames in art.Actions.Values)
            foreach (var frame in frames) LoadTexture(frame.Image);
        return view;
    }

    // Puts one equipment (0 = none) on a pet view, with its frames loaded.
    internal void SetPetGear(PetView view, int gearId)
    {
        view.GearId = gearId;
        view.Gear = gearId == 0 ? null : PetGearArtOf(gearId, view.ItemId);
        if (view.Gear != null)
            foreach (var frames in view.Gear.Actions.Values)
                foreach (var frame in frames) LoadTexture(frame.Image);
    }

    // A pet in a UI tree: the map point (mapX, mapY) is drawn at feetX/feetY on the screen.
    internal void DrawPetOnScreen(PetView view, int feetX, int feetY, float mapX, float mapY) =>
        DrawPet(view, (int)mapX - feetX, (int)mapY - feetY);

    private void DropPet(PetView view)
    {
        _world.RemoveChild(view.Owner);
        _pets.Remove(view);
    }

    private void DropPets()
    {
        foreach (var view in _pets.ToList()) DropPet(view);
    }

    // A new map and a respawn put the pets beside the player and play the teleport burst; equipping one is not a teleport. A pet that
    // walked after him keeps its place (the walk, the jump and the 400 px rule are PetView's own), and a Teleport or a Blink leaves the
    // pets on their platform: they walk, jump or drop their way back to him (T-20261212142949).
    private void RecoverPets()
    {
        var owner = OwnerNow;
        foreach (var view in _pets) view.Place(owner, true);
        _petWarp = (_petWarp + 1) % 256; // the peers put our pets beside us with the burst too (PetState carries the count)
    }

    // The art of one pet kind, read once (a pet is a few KB of frames and the game shows three at a time).
    private PetArt PetArtOf(int itemId)
    {
        if (_petArts.TryGetValue(itemId, out var art)) return art;
        art = LoadJson<PetArt>(Path.Combine(_assetsDir, "pet", itemId.ToString(), "art.json"));
        foreach (string action in PetView.Actions)
            if (!art.Actions.ContainsKey(action)) throw new InvalidDataException($"pet {itemId} has no {action} art");
        _petArts[itemId] = art;
        return art;
    }

    // The frames of one pet equipment on one pet, read once (T-20261212142948). They line up with the pet's own art (the same five
    // actions with the same number of frames, because the equipment plays the frame the pet plays): the test
    // EighteenGearArtGroups_LineUpFrameForFrameWithTheirPets proves it for every pair the game has.
    private PetArt PetGearArtOf(int gearId, int petId)
    {
        if (_petGearArts.TryGetValue((gearId, petId), out var art)) return art;
        art = LoadJson<PetArt>(Path.Combine(_assetsDir, "pet", "equip", gearId.ToString(), petId.ToString(), "art.json"));
        _petGearArts[(gearId, petId)] = art;
        return art;
    }

    // One pet: the frame that plays, on its WZ origin at its feet (the raw art faces left; FacingRight mirrors it, like the doll), then the
    // frame of its equipment on the same feet with the equipment's own origin (drawn over the pet: the frame numbers line up), and the
    // teleport burst at the same feet, drawn right after it on the same layer (T-20261214104050). (camX, camY) is the map point at the
    // screen's top-left: the world passes its camera, the cash shop preview its own (T-20261212200505).
    private void DrawPet(PetView view, int camX, int camY)
    {
        DrawPetFrame(view, view.Now, camX, camY);
        // This guard only matters for the pets of other players: their equipment comes from their message and this machine's export, which may lack a frame
        // (a network input). The equipment of our own pets lines up frame for frame, which the test EighteenGearArtGroups_LineUpFrameForFrameWithTheirPets proves.
        if (view.Gear != null && view.Gear.Actions.TryGetValue(view.Action, out var gearFrames) && view.Frame < gearFrames.Count)
            DrawPetFrame(view, gearFrames[view.Frame], camX, camY);
        DrawPetTeleport(view, camX, camY);
    }

    private void DrawPetFrame(PetView view, PetArtFrame f, int camX, int camY)
    {
        var tex = _textures[f.Image];
        float ox = view.FacingRight ? tex.Width - f.OriginX : f.OriginX;
        _spriteBatch.Draw(tex, new Vector2(MathF.Round(view.X) - camX, MathF.Round(view.Y) - camY), null, Color.White, 0f,
            new Vector2(ox, f.OriginY), 1f, view.FacingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // The teleport burst's frame for the age it is in, anchored on the pet's feet; the art is loaded the first time it is drawn.
    private void DrawPetTeleport(PetView view, int camX, int camY)
    {
        if (!view.Teleport.Playing) return;
        if (_petTeleport == null)
        {
            _petTeleport = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "effect", "petteleport.json"));
            foreach (var frame in _petTeleport.Frames) LoadTexture(frame.Image);
        }
        float age = view.Teleport.AgeMs;
        var f = _petTeleport.Frames[0];
        foreach (var frame in _petTeleport.Frames)
        {
            f = frame;
            if (age < frame.Delay) break;
            age -= frame.Delay;
        }
        _spriteBatch.Draw(_textures[f.Image], new Vector2(MathF.Round(view.X) - camX, MathF.Round(view.Y) - camY), null, Color.White, 0f,
            new Vector2(f.Ox, f.Oy), 1f, SpriteEffects.None, 0f);
    }

    // The pets of a pet-setbuff-* shot (T-20261216115107): -1, -2 and -3 wear that many different pets of the Lil Glowy Butterfly set (5002197..9),
    // -mix two of that set and one Lil Time pet, -sets one pet of each of the three sets.
    private static int[] SetBuffPets(string name) => name.Split('-')[^1] switch
    {
        "1" => new[] { 5002197 },
        "2" => new[] { 5002197, 5002198 },
        "3" => new[] { 5002197, 5002198, 5002199 },
        "mix" => new[] { 5002197, 5002198, 5002561 },
        "sets" => new[] { 5002197, 5002561, 5002665 },
        _ => throw new InvalidDataException($"{name}: a pet-setbuff shot ends with -1, -2, -3, -mix or -sets"),
    };

    // The pet shots (a --shot whose file name starts with pet-): the demo wears three pets of three sets through the real Pet page path
    // and they stand beside him from the first picture. A shot never steps the world, so the pose the rest of the name asks for is made
    // here by the real code: -walk steps the feet and the pets with their own Update, -turn makes the player turn round and steps the pets
    // to the back-of-the-head frame of their turn, -rope hangs the player on the map's rope, steps the pets once (they go to his back) and
    // clears the burst so that older shot stays burst-free, -jump / -drop / -try / -back move the player's feet (as a Teleport's land does)
    // and step the pet until the picture shows the
    // diagonal jump up, the drop off the edge, the jump toward a platform out of reach (it falls back and tries again) or the walk back
    // after a Teleport (T-20261212142949, T-20261214230020). -teleport steps the pet onto the rope's back until the teleport burst is on its
    // middle frame; -recall moves the player 670 px along the town floor, leaving the pet 710 px behind (over the 400 px rule), and steps the pet until its 400 px
    // recall burst is on the middle frame (T-20261214104050). pet-look-* wears the pet equipment on the same three pets (T-20261212142948).
    // pet-peer-*: the pets of ANOTHER player on our screen (T-20261212142743). The demo above wore them (the owner's side: his Pet page, the real wear
    // path). Here his list goes through the wire format (the frame the server relays, read back by the reader NetClient uses), the pets leave this
    // player, and he becomes peer 2 standing where he stood, with us 150 px to his left; his State goes through ApplyRemote and the list through
    // ApplyPetState, so every pet in the picture came from the net path and the follow rules of the screen that looks (the owner's screen and
    // this one are one process here, and the net between them is only the bytes). -stand and -look (-look-generic) stand beside him,
    // -walk walks him 20 frames (as -walk does for his own pets), -rope hangs him on the rope (the pets go to his back, no burst: the older picture),
    // -recall puts him 450 px away in one State (his pet stands 40 px behind him: a 490 px line, over the 400 px rule) and steps the pet until its burst is on the middle frame.
    private void PosePeerPets(string name, Action<float, float> moveTo, Action hangOnRope)
    {
        var chara = _save!.Slots[_slot]!;
        bool rope = name.EndsWith("-rope", StringComparison.Ordinal), recall = name.EndsWith("-recall", StringComparison.Ordinal), walk = name.EndsWith("-walk", StringComparison.Ordinal);
        if (recall) moveTo(0, 274);
        if (rope) hangOnRope();
        byte[] frame = Net.PetStateFrame(new PetStateEvent(2, _petWarp, PetSnapshot().ToArray())); // as the server relays it
        PetStateEvent heard;
        using (var ms = new MemoryStream(frame, 5, frame.Length - 5)) // the length header and the type byte, then what NetClient reads
        using (var r = new BinaryReader(ms))
            heard = Net.ReadPetState(r, r.ReadInt32());
        DropPets();
        for (int i = 0; i < chara.PetSlots!.Count; i++) chara.PetSlots[i] = null; // nothing of ours may bring a pet back into the picture
        ShowCasterAsPeer(); // peer 2 at the demo's feet, we stand 150 px to his left
        var peer = _remotes[2];
        ApplyPetState(heard);
        var views = peer.Owner.Get<PeerPets>()!.Views;
        if (views.Count != heard.Pets.Length) throw new InvalidDataException($"{name}: {views.Count} pets came up for a list of {heard.Pets.Length}");
        void Step(int frames)
        {
            for (int i = 0; i < frames; i++) TreeUpdate.UpdateObject(peer.Owner, 1f / 60);
        }
        void Send(float x, float y, byte action, byte animFrame) =>
            ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, x, y, action, animFrame, true));
        if (rope)
        {
            Step(1); // onto his back
            foreach (var view in views) view.Teleport.Stop();
        }
        else if (recall)
        {
            moveTo(300, 274); // we stand 150 px to the left of where he lands
            Send(450, peer.Y, Net.ActStand, 0);
            for (int i = 0; i < 120 && !(views[0].Teleport.Playing && views[0].Teleport.AgeMs >= 160f); i++) Step(1);
        }
        else if (walk)
        {
            float x = peer.X;
            for (int i = 0; i < 20; i++)
            {
                x += 140f / 60;
                var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)x, (int)peer.Y - 2) ?? throw new InvalidDataException($"{name} needs the ground under {x}");
                Send(x, SceneMath.FootholdY(ground, (int)x), Net.ActWalk, (byte)(i / 6 % 4));
                Step(1);
            }
            Send(peer.X, peer.Y, Net.ActWalk, 2);
            moveTo(peer.X - 150, peer.Y);
        }
        else Step(20); // a spot past the end of his platform is put back on its edge, and this walks them the last few px out
        SnapCamera();
    }

    private void PosePetShot(string name)
    {
        var chara = _save!.Slots[_slot]!;
        bool cross = name.EndsWith("-jump") || name.EndsWith("-drop") || name.EndsWith("-try") || name.EndsWith("-back");
        bool onePet = cross || name.EndsWith("-teleport") || name.EndsWith("-recall");
        int[] pets = name.StartsWith("pet-setbuff-", StringComparison.Ordinal) ? SetBuffPets(name)
            : onePet ? new[] { 5002197 } : new[] { 5002197, 5002561, 5002665 }; // one pet reads: which one is in the air or the burst
        foreach (int id in pets)
        {
            Inventory.Add(chara, "cash", id, 1);
            PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
        }
        SyncPets(); // three views, each beside the player already
        if (name.StartsWith("pet-look-", StringComparison.Ordinal) || name.StartsWith("pet-peer-look", StringComparison.Ordinal))
        {
            // The equipment goes on through the real Pet page path (T-20261212142948): each pet wears the piece of its own set, or all three
            // wear the Luna Crystal Key (-generic). A piece that does not fit its pet is a broken pose, not a picture without equipment.
            int[] own = { 1802771, 1802969, 1803035 };
            for (int slot = 0; slot < PetEquipment.Capacity; slot++)
            {
                int gearId = name.Contains("-generic", StringComparison.Ordinal) ? 1802653 : own[slot];
                Inventory.Add(chara, "cash", gearId, 1);
                if (!PetEquipment.WearGear(chara, slot, chara.CashPieces!.Last().Uid, _items))
                    throw new InvalidDataException($"{name}: piece {gearId} does not fit the pet in box {slot}");
            }
            SyncPets();
        }
        // A shot steps no world, so the pets are stepped here: a spot past the end of the player's platform is put back on its edge, and
        // this walks them the last few px out over the same floor (the floor is cut into 90 px pieces, which the walk crosses).
        void Settle()
        {
            for (int i = 0; i < 20; i++)
                foreach (var view in _pets) TreeUpdate.UpdateObject(view.Owner, 1f / 60);
        }
        // The feet on the ground under that point, the way a Teleport's land moves them.
        void MoveTo(float x, float y)
        {
            var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)x, (int)y) ?? throw new InvalidDataException($"{name} needs the ground under {x}, {y} of its map");
            _mover.Land(x, SceneMath.FootholdY(ground, (int)x), ground);
        }
        // The player hangs on the map's rope, the way the game puts him on it; the next pet step takes the pets to his back.
        void HangOnRope()
        {
            var rope = _mapSession.Map.Ladders.FirstOrDefault(l => !l.Ladder) ?? throw new InvalidDataException($"{name} needs a map with a rope");
            _mover.X = rope.X;
            _mover.Y = (rope.Y1 + rope.Y2) / 2;
            _mover.Climb = rope;
            _mover.Ground = null;
            _mover.ClimbMoving = false;
            _mover.FacingRight = true;
            _combat.ShownAction = _mover.Action = "rope";
            _combat.Frame = 0;
        }
        if (name.StartsWith("pet-peer-", StringComparison.Ordinal))
        {
            PosePeerPets(name, MoveTo, HangOnRope);
            return;
        }
        if (name.StartsWith("pet-pickup-fly", StringComparison.Ordinal))
        {
            // The demo stands clear of his own kill's drops (--drop), on their left. Three drops spread across the kill's row (the left, the middle and the
            // right one) are the ones taken, one pet each by the real scan (the local world judges it, ApplyDropTake starts the flight), one pet at a
            // time with the other drops held out of its reach: pet i is put on the right of its drop, 160, 200 and 240 px away, so the player is on the
            // other side. The taken drops then fly 100 ms of their 200 ms, so the picture shows each one halfway to its pet; the drops no pet took are taken off the ground (T-20261216115107).
            if (!_shot.Drop) throw new InvalidDataException($"{name} needs --drop: the drops are the kill's");
            Settle();
            DropNumbers(); // the kill's damage number would cover the flights
            var row = _drops.Values.Where(d => d.State == DropState.Resting).OrderBy(d => d.X).ToList();
            if (row.Count < _pets.Count) throw new InvalidDataException($"{name}: the kill left fewer drops than pets");
            for (int i = 0; i < _pets.Count; i++)
            {
                var target = row[i * (row.Count - 1) / (_pets.Count - 1)];
                float x = target.X + 160f + 40f * i;
                var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)x, (int)target.Y - 200) ?? throw new InvalidDataException($"{name} needs the ground under {x} of its map");
                _pets[i].X = x;
                _pets[i].Y = SceneMath.FootholdY(ground, (int)x);
                _pets[i].Ground = ground;
                foreach (var pet in _pets) pet.NextPickupMs = pet == _pets[i] ? 0 : double.MaxValue; // only this pet scans now
                foreach (var d in row.Where(d => d != target && d.State == DropState.Resting)) d.State = DropState.Falling; // out of its reach for this scan
                PetPickupTick();
                foreach (var d in row.Where(d => d != target && d.State == DropState.Falling)) d.State = DropState.Resting;
            }
            foreach (var (uid, d) in _drops.ToList())
            {
                if (d.State == DropState.Taken) d.Update(0.1f);
                else { _drops.Remove(uid); _world.RemoveChild(d.Owner); } // the drops no pet could reach would crowd the flights: the picture shows only the three taken
            }
            return;
        }
        if (name == "pet-pickup")
        {
            // Three pets beside the demo, three drops resting on his ground, and the bag open for the DEMO DATA mark
            // (T-20261215142552). The pets do not take them in a shot: this picture only shows the pieces; the frame-step
            // tests prove the automatic pickup.
            Settle();
            _showInv = true;
            float DropY(float x)
            {
                var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)x, (int)_mover.Y) ?? throw new InvalidDataException($"{name} needs the ground under {x}, {_mover.Y} of its map");
                return SceneMath.FootholdY(ground, (int)x);
            }
            float x1 = _mover.X + 70f, x2 = _mover.X + 125f, x3 = _mover.X + 180f;
            ApplyDropSpawn(9001, x1, DropY(x1), x1, _mover.Y, "", DropKind.Mesos, 0, 1, 2500, false, null, 0);
            ApplyDropSpawn(9002, x2, DropY(x2), x2, _mover.Y, "use", DropKind.Item, 2000002, 1, 0, false, null, 0);
            ApplyDropSpawn(9003, x3, DropY(x3), x3, _mover.Y, "equip", DropKind.Item, 1040012, 1, 0, false, null, 0);
            SnapCamera();
            return;
        }
        if (cross)
        {
            // The player's feet are moved and the pet crosses to them by itself (T-20261214230020). In 1010000 the 95 floor is 60 px above
            // the 155 floor and runs 231..399; its right segment is 321..399. -jump the pet walks to the 155 floor's right edge (309) and
            // jumps 67 px right onto the 95 floor, toward him at 399. The 95 floor is 120 px above the 215 floor at column 399, and the 155
            // floor ends at 309, so nothing is between them at that column: over the 75.1 px jump, -try the pet jumps toward it, falls back
            // and jumps again, and the shot catches it 50 px up. The -85 floor is 300 px above the 215 floor, and the drop: the pet's spot
            // (660) is 9 px from the right end (669) against 429 px from the left (231); both ends can be dropped from: the 95 floor lies
            // 180 px under the left end, the 215 floor 300 px under the right. The last one walks on the town floor (1000000) after a
            // Teleport.
            (float StartX, float StartY, float EndX, float EndY) spots = name.EndsWith("-jump") ? (309, 155, 399, 95)
                : name.EndsWith("-drop") ? (600, -85, 700, 215)
                : name.EndsWith("-try") ? (399, 215, 399, 95)
                : (620, 274, 430, 274);
            MoveTo(spots.StartX, spots.StartY);
            Settle();
            foreach (var pet in _pets) pet.Place(OwnerNow, false); // the walk is what catches up here: start it exactly on its spot, with no burst
            MoveTo(spots.EndX, spots.EndY);
            var view = _pets[0];
            // The air shots stop on the height the picture needs (on the way up, 50 px up on the way to a floor out of reach, part way
            // down); -back stops on the frame count.
            bool byFrames = name.EndsWith("-back");
            for (int i = 0; i < (byFrames ? 30 : 240); i++)
            {
                TreeUpdate.UpdateObject(view.Owner, 1f / 60);
                if (byFrames) continue;
                if (view.Action != "jump") continue;
                // The jump shot stops above the player's platform line; the drop shot half way down, in the open air.
                bool atHeight = name.EndsWith("-jump") ? view.Y < spots.EndY - 14
                    : name.EndsWith("-try") ? view.Y < spots.StartY - 50
                    : view.Y > (spots.StartY + spots.EndY) / 2;
                if (atHeight) break;
            }
            SnapCamera();
            return;
        }
        if (name.EndsWith("-teleport"))
        {
            // Going onto the rope is a teleport: the burst starts at the pet's feet at age 0; stop on its middle frame (160..250 ms).
            HangOnRope();
            foreach (var pet in _pets) TreeUpdate.UpdateObject(pet.Owner, 0f);
            var view = _pets[0];
            for (int i = 0; i < 120 && !(view.Teleport.Playing && view.Teleport.AgeMs >= 160f); i++)
                TreeUpdate.UpdateObject(view.Owner, 1f / 60);
            SnapCamera();
            return;
        }
        if (name.EndsWith("-recall"))
        {
            // 400 px or more is a teleport: start at -130 on the town floor with the pet on its spot at -170, move the player to 540 (710 px away),
            // and stop on the burst's middle frame (160..250 ms).
            MoveTo(-130, 274);
            _pets[0].Place(OwnerNow, false); // exactly on its spot; this placing is not a teleport
            MoveTo(540, 274);
            var view = _pets[0];
            for (int i = 0; i < 120 && !(view.Teleport.Playing && view.Teleport.AgeMs >= 160f); i++)
                TreeUpdate.UpdateObject(view.Owner, 1f / 60);
            SnapCamera();
            return;
        }
        if (name.EndsWith("-turn"))
        {
            // Each pet turns where it stands, held on the frame that shows the back of its head (the frame the mirror swaps on).
            Settle();
            _mover.FacingRight = !_mover.FacingRight;
            foreach (var view in _pets) view.FacingRight = !_mover.FacingRight; // they all looked the old way, so every one turns
            foreach (var view in _pets)
                for (int i = 0; i < 150 && !(view.Action == "stand1" && view.Frame >= PetView.TurnFlipFrame); i++)
                    TreeUpdate.UpdateObject(view.Owner, 1f / 60);
            return;
        }
        if (name == "pet-follow-async")
        {
            // T-20261221002830: the player turns and each pet waits for its own time before it starts its turn. Stop where one is
            // on the back-of-the-head frame of its turn and another stands facing front, so the picture shows the three are not
            // in step.
            Settle();
            _mover.FacingRight = !_mover.FacingRight;
            for (int i = 0; i < 240; i++)
            {
                foreach (var view in _pets) TreeUpdate.UpdateObject(view.Owner, 1f / 60);
                bool turning = _pets.Any(p => p.Action == "stand1" && p.Frame == PetView.TurnFlipFrame);
                bool standing = _pets.Any(p => p.Action == "stand0");
                if (turning && standing) break;
            }
            SnapCamera();
            return;
        }
        if (!name.EndsWith("-walk") && !name.EndsWith("-rope"))
        {
            Settle();
            return;
        }
        if (name.EndsWith("-walk"))
        {
            _mover.Input = new PlayerInput { Dir = 1, Walk = OwnWalk(), Jump = OwnJump() };
            for (int i = 0; i < 20; i++)
            {
                _mover.Update(1f / 60);
                foreach (var view in _pets) TreeUpdate.UpdateObject(view.Owner, 1f / 60);
            }
            _combat.ShownAction = _mover.Action;
            _combat.Frame = 2; // the walk cycle is a stride on 0 and 2 and the feet together on 1 and 3
            SnapCamera();
            return;
        }
        if (!name.EndsWith("-rope")) return;
        HangOnRope();
        foreach (var view in _pets) TreeUpdate.UpdateObject(view.Owner, 0f);
        foreach (var view in _pets) view.Teleport.Stop(); // the older rope shot keeps its pets without a burst
        SnapCamera();
    }
}

// The player as a pet sees him this frame (PetView reads it every step): the feet, which way he faces, the ground he stands on, and
// whether he is on a rope or ladder (a pet on his back instead of the ground).
internal readonly record struct PetOwner(float X, float Y, bool FacingRight, FootholdItem? Ground, bool OnRope);
