using MushTown.Shared;

namespace MushTown.Client;

// The pets' auto-potions (T-20261212142947): every frame a pool below its threshold drinks its registered potion, when a
// pet is out, the character is alive and that potion's second is over. The cooldown is the potion's own id, so two pools
// holding the same potion share it; it is not saved.
public partial class MushTownGame
{
    private readonly Dictionary<int, double> _petPotionAt = new(); // potion id -> the time it may be drunk again

    private void PetPotionTick()
    {
        if (_save?.Slots[_slot] is not { } chara) return;
        ClearEmptyPetPotions(chara);
        if (_combat.Death.Dead || !PetPotion.Summoned(chara)) return;
        long maxHp = MaxHpNow(), maxMp = MaxMpNow();
        DrinkPetPotion(chara, true, maxHp, maxMp);
        DrinkPetPotion(chara, false, maxHp, maxMp); // after the HP bottle: a potion that restores both has raised MP already
        ClearEmptyPetPotions(chara); // the last bottle may have just gone
    }

    // A registration whose bottle is no longer in the bag returns the box to empty. Filling the bag again does not
    // register it again; only a new drop on the box does.
    private void ClearEmptyPetPotions(CharaSlot chara)
    {
        bool changed = false;
        foreach (bool hp in new[] { true, false })
        {
            int id = PetPotion.Of(chara, hp);
            if (id != 0 && Inventory.Count(chara, "use", id) == 0)
            {
                PetPotion.Clear(chara, hp);
                changed = true;
            }
        }
        if (!changed) return;
        if (WindowFor(HotkeyAction.Equip) is { } window) window.Dirty = true;
        SaveCharaKeepHand();
    }

    private void DrinkPetPotion(CharaSlot chara, bool hp, long maxHp, long maxMp)
    {
        int id = PetPotion.Of(chara, hp);
        if (id == 0 || !_items.TryGetValue(id, out var item) || !PetPotion.Under(chara, hp, maxHp, maxMp)) return;
        if (_petPotionAt.TryGetValue(id, out double at) && _timeMs < at) return;
        if (!DrinkPotion(chara, item, maxHp, maxMp)) return; // none left in the bag, the pool is full, or the map's potion cooldown runs
        _petPotionAt[id] = _timeMs + PetPotion.CooldownMs;
    }
}
