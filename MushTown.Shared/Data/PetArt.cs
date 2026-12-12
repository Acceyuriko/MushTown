namespace MushTown.Shared;

// Origins are the WZ frame's own anchor; null delay means WZ has no delay node.
public sealed class PetArt
{
    public int PetId { get; set; }
    public int EquipId { get; set; } // zero for the pet itself
    public Dictionary<string, List<PetArtFrame>> Actions { get; set; } = new();
}

public sealed class PetArtFrame
{
    public string Image { get; set; } = "";
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int? Delay { get; set; }
}
