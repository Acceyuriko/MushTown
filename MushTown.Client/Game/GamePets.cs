using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The pets beside the player (T-20261212142742): one view per Pet page box, the art of its kind read once, the list the scene draws,
// and the shots that pose them. The pets are the local player's own; showing them to other players is T-20261212142743.
public partial class MushTownGame
{
    private readonly List<PetView> _pets = new(); // the live views, in the order they went on, pressed together by list position
    private readonly Dictionary<int, PetArt> _petArts = new();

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
    }

    private void AddPet(int slot, CashPiece piece)
    {
        var art = PetArtOf(piece.ItemId);
        var o = new GameObject();
        var view = o.Add(new PetView { Game = this, Slot = slot, Index = _pets.Count, Uid = piece.Uid, ItemId = piece.ItemId, Data = art });
        view.Place(OwnerNow); // beside the player at once: it never walks in from the corner of the map
        _world.AddChild(o);
        _pets.Add(view);
        foreach (var frames in art.Actions.Values)
            foreach (var frame in frames) LoadTexture(frame.Image);
    }

    private void DropPet(PetView view)
    {
        _world.RemoveChild(view.Owner);
        _pets.Remove(view);
    }

    private void DropPets()
    {
        foreach (var view in _pets.ToList()) DropPet(view);
    }

    // The pets are put beside the player at once: a new map, a respawn, and the moment one is equipped. A pet that walked after him keeps
    // its place (the walk, the jump and the 700 px rule are PetView's own), and a Teleport or a Blink leaves the pets on their platform:
    // they walk, jump or drop their way back to him (T-20261212142949).
    private void RecoverPets()
    {
        var owner = OwnerNow;
        foreach (var view in _pets) view.Place(owner);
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

    // One pet: the frame that plays, on its WZ origin at its feet (the raw art faces left; FacingRight mirrors it, like the doll).
    private void DrawPet(PetView view)
    {
        var f = view.Now;
        var tex = _textures[f.Image];
        float ox = view.FacingRight ? tex.Width - f.OriginX : f.OriginX;
        _spriteBatch.Draw(tex, new Vector2(MathF.Round(view.X) - _camera.X, MathF.Round(view.Y) - _camera.Y), null, Color.White, 0f,
            new Vector2(ox, f.OriginY), 1f, view.FacingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // The pet shots (a --shot whose file name starts with pet-): the demo wears three pets of three sets through the real Pet page path
    // and they stand beside him from the first picture. A shot never steps the world, so the pose the rest of the name asks for is made
    // here by the real code: -walk steps the feet and the pets with their own Update, -turn makes the player turn round and steps the pets
    // to the back-of-the-head frame of their turn, -rope hangs the player on the map's rope and steps the pets once (they go to his back),
    // and -jump / -drop / -try / -back move the player's feet (as a Teleport's land does) and step the pet until the picture shows the
    // diagonal jump up, the drop off the edge, the jump toward a platform out of reach (it falls back and tries again) or the walk back
    // after a Teleport (T-20261212142949, T-20261214230020).
    private void PosePetShot(string name)
    {
        var chara = _save!.Slots[_slot]!;
        bool cross = name.EndsWith("-jump") || name.EndsWith("-drop") || name.EndsWith("-try") || name.EndsWith("-back");
        foreach (int id in cross ? new[] { 5002197 } : new[] { 5002197, 5002561, 5002665 }) // one pet reads: which one is in the air
        {
            Inventory.Add(chara, "cash", id, 1);
            PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
        }
        SyncPets(); // three views, each beside the player already
        // A shot steps no world, so the pets are stepped here: a spot past the end of the player's platform is put back on its edge, and
        // this walks them the last few px out over the same floor (the floor is cut into 90 px pieces, which the walk crosses).
        void Settle()
        {
            for (int i = 0; i < 20; i++)
                foreach (var view in _pets) view.Update(1f / 60);
        }
        // The feet on the ground under that point, the way a Teleport's land moves them.
        void MoveTo(float x, float y)
        {
            var ground = SceneMath.GroundBelow(_map.Footholds, (int)x, (int)y) ?? throw new InvalidDataException($"{name} needs the ground under {x}, {y} of its map");
            _mover.Land(x, SceneMath.FootholdY(ground, (int)x), ground);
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
            RecoverPets(); // the walk is what catches up here, not a placing: start it exactly on its spot
            MoveTo(spots.EndX, spots.EndY);
            var view = _pets[0];
            // The air shots stop on the height the picture needs (on the way up, 50 px up on the way to a floor out of reach, part way
            // down); -back stops on the frame count.
            bool byFrames = name.EndsWith("-back");
            for (int i = 0; i < (byFrames ? 30 : 240); i++)
            {
                view.Update(1f / 60);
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
        if (name.EndsWith("-turn"))
        {
            // Each pet turns where it stands, held on the frame that shows the back of its head (the frame the mirror swaps on).
            Settle();
            _mover.FacingRight = !_mover.FacingRight;
            foreach (var view in _pets) view.FacingRight = !_mover.FacingRight; // they all looked the old way, so every one turns
            foreach (var view in _pets)
                for (int i = 0; i < 150 && !(view.Action == "stand1" && view.Frame >= PetView.TurnFlipFrame); i++) view.Update(1f / 60);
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
                foreach (var view in _pets) view.Update(1f / 60);
            }
            _shownAction = _mover.Action;
            _frame = 2; // the walk cycle is a stride on 0 and 2 and the feet together on 1 and 3
            SnapCamera();
            return;
        }
        if (!name.EndsWith("-rope")) return;
        var rope = _map.Ladders.FirstOrDefault(l => !l.Ladder) ?? throw new InvalidDataException($"{name} needs a map with a rope");
        _mover.X = rope.X;
        _mover.Y = (rope.Y1 + rope.Y2) / 2;
        _mover.Climb = rope;
        _mover.Ground = null;
        _mover.ClimbMoving = false;
        _mover.FacingRight = true;
        _shownAction = _mover.Action = "rope";
        _frame = 0;
        foreach (var view in _pets) view.Update(0f);
        SnapCamera();
    }
}

// The player as a pet sees him this frame (PetView reads it every step): the feet, which way he faces, the ground he stands on, and
// whether he is on a rope or ladder (a pet on his back instead of the ground).
internal readonly record struct PetOwner(float X, float Y, bool FacingRight, FootholdItem? Ground, bool OnRope);
