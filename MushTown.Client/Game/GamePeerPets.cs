using MushTown.Shared;

namespace MushTown.Client;

// The pets in the net (T-20261212142743, the user's rule of 2026-12-16): our own list goes out as a PetState, and the lists of the others come in as
// pets that follow them on this screen. Nothing about where a pet stands or what it does is sent: the other end runs the same PetView rules on the
// feet of our State, so the pets here can stand somewhere else than they do on the owner's screen (the user accepted that). What is sent is which
// pets are out, what they wear and, as a count, our teleports of them (RecoverPets); how often is PetStateSync's rule.
public partial class MushTownGame
{
    private readonly PetStateSync _petSync = new();
    private int _petWarp; // 0..255, counts RecoverPets: a new map or a respawn puts our pets beside us with the burst, and the others do the same when it changes
    private readonly HashSet<int> _petArtMissing = new(); // pet ids another player has out that this machine has no art for (looked up once)
    private readonly HashSet<(int Gear, int Pet)> _petGearArtMissing = new();

    // Our pets as the message carries them: item id and worn equipment, in the order they went on.
    internal List<PetStateEntry> PetSnapshot() => _pets.Select(v => new PetStateEntry(v.ItemId, v.GearId)).ToList();

    // Once a frame after our State: the list when it changed or when the rule says to repeat it (a player who came into the map has it within 500 ms).
    private void SendPetState()
    {
        var pets = PetSnapshot();
        if (_petSync.Due(pets, _petWarp, _timeMs)) _network.SendPetState(_petWarp, pets);
    }

    // The player as a pet of a peer sees him: the feet of his last State, which way he faces, the ground under them, whether he is on a rope or ladder.
    private PetOwner PeerOwnerNow(PeerArt peer) =>
        new(peer.X, peer.Y, peer.FacingRight, PetFollow.OwnerGround(_mapSession.Map, peer.X, peer.Y), peer.Action is Net.ActLadder or Net.ActRope);

    // One peer's list of pets. The peer exists from his State (a list that comes first is dropped: his next one, at most 500 ms later, follows his State).
    // The views are matched by pet id in the order of the list: a pet taken back leaves, a new one comes up beside him (no burst), the others stay where
    // they walk, and the equipment on each is set at once. A pet this machine has no art for is left out. When the owner's warp count changed, the pets
    // that were already out are put beside him with the burst, as RecoverPets does for ours. Only call this outside the tree step (it adds and removes nodes).
    private void ApplyPetState(PetStateEvent e)
    {
        if (!_remotes.TryGetValue(e.Id, out var peer)) return;
        var held = peer.Owner.Get<PeerPets>()!; // spawn always hangs one
        bool warped = held.Seen && e.Warp != held.Warp;
        held.Seen = true;
        held.Warp = e.Warp;
        var before = held.Views.ToList();
        var kept = new List<PetView>();
        foreach (var entry in e.Pets)
        {
            var view = before.FirstOrDefault(v => v.ItemId == entry.Pet && !kept.Contains(v));
            if (view != null)
            {
                if (warped) view.Place(PeerOwnerNow(peer), true);
            }
            else
            {
                if (TryPetArtOf(entry.Pet) is not { } art) continue;
                view = NewPetView(art, entry.Pet, () => PeerOwnerNow(peer), 0, 0, kept.Count, e.Id);
                peer.Owner.AddChild(view.Owner);
                foreach (var frames in art.Actions.Values)
                    foreach (var frame in frames) SubmitTexture(frame.Image);
            }
            view.Index = kept.Count;
            kept.Add(view);
            SetPeerPetGear(view, entry.Gear);
        }
        foreach (var gone in before)
            if (!kept.Contains(gone)) peer.Owner.RemoveChild(gone.Owner);
        held.Views.Clear();
        held.Views.AddRange(kept);
    }

    private void SetPeerPetGear(PetView view, int gearId)
    {
        if (view.GearId == gearId) return;
        view.GearId = gearId;
        view.Gear = gearId == 0 ? null : TryPetGearArtOf(gearId, view.ItemId);
        if (view.Gear == null) return;
        foreach (var frames in view.Gear.Actions.Values)
            foreach (var frame in frames) SubmitTexture(frame.Image);
    }

    // The art of a pet another player has out: null when this machine has none (another export, or a client that is not ours), where the art of our own pets
    // is read with PetArtOf and throws. A file that exists is whole (the assets of one machine come from one export, and every end runs one build), so there is no catch here.
    private PetArt? TryPetArtOf(int itemId)
    {
        if (_petArtMissing.Contains(itemId)) return null;
        if (!_petArts.ContainsKey(itemId) && !File.Exists(Path.Combine(_assetsDir, "pet", itemId.ToString(), "art.json")))
        {
            _petArtMissing.Add(itemId);
            return null;
        }
        return PetArtOf(itemId);
    }

    private PetArt? TryPetGearArtOf(int gearId, int petId)
    {
        if (_petGearArtMissing.Contains((gearId, petId))) return null;
        if (!_petGearArts.ContainsKey((gearId, petId)) && !File.Exists(Path.Combine(_assetsDir, "pet", "equip", gearId.ToString(), petId.ToString(), "art.json")))
        {
            _petGearArtMissing.Add((gearId, petId));
            return null;
        }
        return PetGearArtOf(gearId, petId);
    }

    // The pets on the scene's draw list, back to front: on the ground behind the characters on their own line; on a climbing owner's back on his line
    // (feetY) and in front of him (PetOnBack). Walked from the last to the first, because the three on his back share one line: the pet added last draws
    // in front, and the first pet (nearest him) is last.
    private void AddPetDraws(List<(int y, ActorLayer layer, Action draw)> draws, IReadOnlyList<PetView> pets, int feetY)
    {
        for (int i = pets.Count - 1; i >= 0; i--)
        {
            var pet = pets[i];
            draws.Add(pet.OnBack ? (feetY, ActorLayer.PetOnBack, () => DrawPet(pet, _camera.X, _camera.Y))
                                 : (ActorOrder.Line(pet.Y), ActorLayer.Pet, () => DrawPet(pet, _camera.X, _camera.Y)));
        }
    }
}
