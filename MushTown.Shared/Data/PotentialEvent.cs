namespace MushTown.Shared;

// The always-on potential event (user decision 2026-12-07, no switch): every grade-up chance is doubled. One place: only
// Potential.Upgrade/UpgradeChance read it. potential.json keeps the GMS base rates of the three grade-ups (Glowing 14.1% /
// 6.06% / 2.45%, Bright 16.83% / 11.17% / 4.74%), so the event makes them 28.2% / 12.12% / 4.9% and 33.66% / 22.34% / 9.48%.
// The base rates are a community census of Reboot players (2015-2019 data, before the v239 rework), NOT an official table: GMS
// publishes no potential rate page and has no pity counter. The KMS table this file held before 2026-12-08 was 6/1.8/0.3 and
// 15/3.5/1 (see .dsh/research/gmsr-enhancement.md 5.10).
public static class PotentialEvent
{
    public const double UpgradeRateMultiplier = 2;
}
