namespace MushTown.Shared;

// The pets' auto-potions: one registration per pool (HP, MP), shared by the three pets. A registration is only the
// potion's item id and costs nothing (the bottles stay in the USE bag). When the last bottle is gone the client clears
// that registration: nothing switches to another potion.
public static class PetPotion
{
    public const int CooldownMs = 1000; // per potion: two pools holding the same potion share it

    // Whether a potion belongs in that pool's box (a potion that restores both goes in either).
    public static bool Heals(ItemData item, bool hp) => hp ? item.Hp > 0 || item.HpR > 0 : item.Mp > 0 || item.MpR > 0;

    // The potion registered for that pool (0 = none).
    public static int Of(CharaSlot chara, bool hp) => hp ? chara.PetHpPotion : chara.PetMpPotion;

    // Registers a potion for that pool, replacing what was there. False when it does not restore that pool.
    public static bool Register(CharaSlot chara, bool hp, ItemData item)
    {
        if (!Heals(item, hp)) return false;
        if (hp) chara.PetHpPotion = item.ItemId;
        else chara.PetMpPotion = item.ItemId;
        return true;
    }

    public static void Clear(CharaSlot chara, bool hp)
    {
        if (hp) chara.PetHpPotion = 0;
        else chara.PetMpPotion = 0;
    }

    // The pool is under its threshold: the pets drink below it, never at the threshold itself.
    public static bool Under(CharaSlot chara, bool hp, long maxHp, long maxMp) =>
        hp ? chara.Hp * 100 < maxHp * chara.PetHpThreshold : chara.Mp * 100 < maxMp * chara.PetMpThreshold;

    // Whether a pet is equipped: with none nothing drinks.
    public static bool Summoned(CharaSlot chara) => chara.PetSlots?.Any(p => p != null) == true;
}
