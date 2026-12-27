namespace MushTown.Shared;

// Effect/DebuffEffect.img/<name> (e.g. CapEffect for Pierre falling hats,
// DropStone for Vellum stalactites): areaWarning -> start -> loop -> end.
public sealed class DebuffEffectData
{
    public string Name { get; set; } = "";
    public int LtX { get; set; }
    public int LtY { get; set; }
    public int RbX { get; set; }
    public int RbY { get; set; }
    public UiFramesData AreaWarning { get; set; } = new();
    public UiFramesData Start { get; set; } = new();
    public UiFramesData Loop { get; set; } = new();
    public UiFramesData End { get; set; } = new();
}

// Effect/BasicEff.img/ObtacleAtom/<id> (e.g. 22/23/24 for Von Bon clocks):
// start -> ing (falling loop) -> end (impact).
public sealed class ObtacleAtomData
{
    public int Id { get; set; }
    public UiFramesData Start { get; set; } = new();
    public UiFramesData Ing { get; set; } = new();
    public UiFramesData End { get; set; } = new();
}
