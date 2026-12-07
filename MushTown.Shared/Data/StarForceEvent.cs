using System.Collections.Immutable;

namespace MushTown.Shared;

// The Sunny Sunday Star Force event, always on (user decision 2026-12-07; no switch). One place: StarForce.Step, Charge and
// CanSafeguard read these numbers and nothing else does, so setting GuaranteedAt to empty and the two percents to 0 turns the
// event off. The table (starforce.json) stays the official one. Sources: .dsh/research/sunny-sunday-enhance.md (fan sites and
// the wiki; no official GMS text was read).
public static class StarForceEvent
{
    // The star counts at which the next enhancement always succeeds (5->6, 10->11, 15->16: the event "100% success on 5, 10 and
    // 15 Star Force"). 20 (20->21) is a custom perk the user asked for: it is NOT official (no source has a 20).
    public static readonly ImmutableArray<int> GuaranteedAt = ImmutableArray.Create(5, 10, 15, 20);

    public static bool IsGuaranteed(int stars) => GuaranteedAt.Contains(stars);

    // The meso cost is multiplied by (100 - this) / 100 ("30% off", multiplicative, no star limit). The Safeguard extra cost (200% of
    // the base) is not discounted. The discounted cost is rounded to 100 meso (the research report's 3.1) with a .5 rounding up (1050 -> 1100); the
    // report does not say how a .5 goes, and no source gives the rounding: unverified (未核实).
    public const int CostDiscountPct = 30;

    // The destroy chance is multiplied by (100 - this) / 100 while the star count is below DestroyCutBelow ("30% reduced chance of
    // destruction below 21 Stars", GMS reading: 0 to 20 stars, 21->22 is not cut; KMS reads "21 or lower"). The cut part is added
    // to the fail chance: an inference, no source says where it goes (未核实).
    public const int DestroyCutPct = 30;
    public const int DestroyCutBelow = 21;
}
