using MushTown.Shared;

namespace MushTown.Client;

// The pets' own pickup (T-20261215142552): each equipped pet has its own rectangle around its feet and its own 40 ms spacing (5x the old 200 ms, T-20261220005101),
// takes only a monster drop owned by its player, and never walks to it. Three different pets of one set widen the up/down of
// every pet's box. Local play takes from the local world; net play asks the server (which checks the widest legal box).
public partial class MushTownGame
{
    // A pet's ask marks the drop for the ask window, even after the pickup interval got shorter: Z leaves the drop alone and a take flies to that pet. The mark
    // is gone when the pet is gone (taken back, swapped, a new map) or the window ran out with no answer (the server said no, or the frame was lost).
    private bool PetAskLive(DropArt d) => d.PetPicker != null && _pets.Contains(d.PetPicker) && _timeMs < d.PetAskMs + PetPickup.AskWindowMs;

    private void PetPickupTick()
    {
        if (_combat.Death.Dead || !HasJudge()) return;
        var chara = _save?.Slots[_slot];
        if (chara == null || _pets.Count == 0) return;
        bool wide = PetSetRule.MaxCount(chara, _items) >= 3;
        var claimed = new HashSet<int>();
        foreach (var pet in _pets)
        {
            if (PetEquipment.At(chara, pet.Slot)?.Uid != pet.Uid) continue;
            if (_timeMs < pet.NextPickupMs) continue;
            int best = 0;
            float bestD2 = float.MaxValue;
            foreach (var kv in _drops)
            {
                var d = kv.Value;
                if (d.State != DropState.Resting || claimed.Contains(kv.Key)) continue;
                if (_pickupSent.Contains(kv.Key)) continue; // Z asked for it already: it flies to the player
                if (PapulatusData.IsInstantPickupItem(d.Id)) continue;
                if (!PetPickup.Mine(d.OwnerId, MyId)) continue;
                if (!PetPickup.Inside(pet.X, pet.Y, d.X, d.Y, wide)) continue;
                if (!CanTakeDrop(d, chara)) continue;
                float dx = d.X - pet.X, dy = d.Y - pet.Y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = kv.Key; }
            }
            if (best == 0) continue;
            claimed.Add(best);
            if (!PetAskLive(_drops[best])) { _drops[best].PetPicker = pet; _drops[best].PetAskMs = _timeMs; } // the first live ask stays: it is the one the server answers
            pet.NextPickupMs = _timeMs + PetPickup.IntervalMs;
            if (_network.Client != null && _network.Client.Connected) _network.SendPetPickup(best, pet.X, pet.Y);
            else if (_mapSession.Local != null)
            {
                var d = _mapSession.Local.PickupPet(best, _mapSession.Id, pet.X, pet.Y, MyId);
                if (d != null) ApplyDropTake(d.Uid, -1, true, d.Kind, d.Id, d.Count, d.Amount);
            }
        }
    }
}
