namespace MushTown.Shared;

// Reusable boss combat formulas shared by CRA C3-C6 and future bosses.
public static class BossRules
{
    public const int HatNone = 0;
    public const int HatRed = 1;
    public const int HatBlue = 2;

    // Splits a damageSharingTime attack (e.g. Queen Flame Breath) evenly across participants.
    public static long DamageShare(long totalDamage, int participantCount) =>
        totalDamage <= 0 ? 0 : totalDamage / Math.Max(1, participantCount);

    // Pierre red/blue hat multiplier (MobSkill 189/190 x=200):
    //   same color -> 0x (converted to heal), opposite color -> 2x, neutral/purple/no hat -> 1x.
    public static double PierreHatDamageFactor(int playerHat, int bossHat)
    {
        if (playerHat == HatNone || bossHat == HatNone) return 1.0;
        return playerHat == bossHat ? 0.0 : 2.0;
    }

    // Pierre same-color attack heal amount (100% of raw damage, capped at boss maxHp by caller).
    public static long PierreHatHealAmount(long rawDamage, int playerHat, int bossHat) =>
        rawDamage > 0 && playerHat != HatNone && playerHat == bossHat ? rawDamage : 0;
}
