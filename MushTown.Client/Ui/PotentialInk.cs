using Microsoft.Xna.Framework;

namespace MushTown.Client;

// The four potential grade colors (UIToolTip.img/Item/Equip/font/potential/<grade>), written once: the equipment tooltip's potential block takes them for the grade
// title, and the flame page and the Black flame's keep/replace screen take them for a line of flame tier T4 to T7 (T-20261208093339).
public static class PotentialInk
{
    public static readonly Color[] Grade = { new(102, 255, 255), new(187, 119, 255), new(255, 204, 0), new(204, 255, 0) }; // rare, epic, unique, legendary

    // The color of a flame line's text: T4, T5, T6, T7 are Rare, Epic, Unique, Legendary; T1 to T3 are the plain color the caller passes.
    public static Color OfFlameTier(int tier, Color plain) => tier >= 4 ? Grade[tier - 4] : plain;
}
