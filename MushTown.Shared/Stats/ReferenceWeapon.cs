namespace MushTown.Shared;

// The reference weapon correction of the Combat Power (research/character-stats.md section 4.1): the weapon's own attack
// (base + Star Force attack) is swapped for the attack of a reference bow of the same tier with the same stars:
//   correction = (bow base + the star attack that bow gets) - (weapon base + the star attack the weapon gets)
// A mage's weapon counts with its magic attack, the others with attack. The flame and potential attack of the weapon stay in the
// panel number (they are not the weapon's "same enhancement": UNVERIFIED reading of the wiki's "same-star").
// The bow base of a tier is the WZ incPAD of the bow of that tier. Only the 140 tier (Utgard Bow, 115) is in the table, because it
// is the only tier of weapon this game has that is not a starter weapon. The wiki lists Absolab (160) 192, Arcane Umbra / Genesis
// (200) 276 / 318 and Destiny (250) 349; add a row when a weapon of that tier is built (200 has two grades: pick by item).
// UNVERIFIED: 115 is the WZ attack of the Utgard Bow, and the correction is the equivalent form of the wiki (a mage is read by magic attack against the
// bow's attack too).
// A weapon with no row, no weapon, or no attack of the kind asked (a sword read for a mage) has no correction.
public static class ReferenceWeapon
{
    private static int? BowAttack(ItemData weapon) => weapon.ReqLevel == 140 ? 115 : null;

    public static long Correction(IReadOnlyList<EquipPiece> gear, IReadOnlyDictionary<int, ItemData> items, bool magic)
    {
        if (WornGear.WeaponPiece(gear, items) is not { } piece) return 0;
        var weapon = items[piece.ItemId];
        int own = magic ? weapon.Mad : weapon.Atk;
        if (own == 0 || BowAttack(weapon) is not { } bow) return 0;
        int stars = piece.Enhance?.Stars ?? 0;
        var ownStar = StarForce.Gain(weapon, stars);
        var bowItem = new ItemData { Slot = "Wp", ReqLevel = weapon.ReqLevel, Atk = bow };
        var bowStar = StarForce.Gain(bowItem, stars);
        return bow + bowStar.Attack - (own + (magic ? ownStar.MagicAttack : ownStar.Attack));
    }
}
