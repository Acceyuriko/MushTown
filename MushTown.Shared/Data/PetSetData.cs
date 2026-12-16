namespace MushTown.Shared;

// The pet sets' Buff bar art (assets/pet/set/sets.json, T-20261216115107; the official Buff bar shows these set skill icons): for each set its WZ name and the three hidden set skills
// (one per count of different pets, 1..3), whose 32x32 icons are assets/pet/set/<skill id>.png.
public sealed class PetSetsData
{
    public List<PetSetEntry> Sets { get; set; } = new();
}

public sealed class PetSetEntry
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<int> Skills { get; set; } = new();
}
