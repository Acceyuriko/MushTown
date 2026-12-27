using MushTown.Shared;

namespace MushTown.Client;

// Peer pose + name plates, one per live peer (moved to tree children in
// S7; the character's plate rides the player object). Plates stay sibling
// components, not child objects: the tree has no transforms, so the
// anchor math lives in Draw. Peers snap on net events and advance their
// death animation each frame. Plates fill on Name events, and the character plate syncs once per
// frame (live-derived from worn gear). The game removes the Owner
// alongside the dict.
public sealed class PeerArt : Component
{
    // Spawn from the look table: the look may have arrived before the State.
    public PeerArt(int id, IReadOnlyDictionary<int, AppearanceEvent> looks)
    {
        Id = id;
        if (looks.TryGetValue(id, out var look)) SetAppearance(look);
    }

    public int Id;
    public float X;
    public float Y;
    public byte Action;
    public byte Frame;
    public bool FacingRight;
    public bool Faded; // drawn see-through (the State flag: Ethereal Form)
    public bool Stunned; // the State flags of the status animations
    public bool Slowed;
    public bool Reversed;
    public bool Poisoned;
    public bool Sealed;
    public bool Seduced;
    public bool Petrified;
    public bool Pigged;
    public int BurnStacks;
    public int PierreHat;
    public int ChairId;
    public float ChairElapsedMs;
    public double? BlindSince; // TimeMs when the State first said he is blind (the cloth plays from then; null: he is not)
    public int MinionHit; // the State's summon whose hit picture plays on him (0: none)
    public bool Blasted; // the State flag of the explosion's hit on him
    public int Skin;
    public int Hair = ItemData.DefaultHair;
    public int Face = ItemData.DefaultFace;
    public List<int>? CashWorn;
    public List<int>? Equips;
    public (float X, float Y)? LastMovePos;
    public DeathState Death => Owner.Get<DeathState>()!;
    public override void Update(float dt)
    {
        Death.Tick(dt * 1000f);
        if (ChairId != 0) ChairElapsedMs += dt * 1000f;
    }
    public FloatBubble Bubble => Owner.Get<FloatBubble>()!; // the slow fall's bubble: spawn always hangs one
    public MoveEffectFx MoveFx => Owner.Get<MoveEffectFx>()!;

    // A look can arrive before the first State: the table entry is applied to
    // this component as soon as either arrives.
    public void SetAppearance(AppearanceEvent a)
    {
        Skin = Math.Clamp(a.Skin, 0, CharaSlot.SkinCount - 1);
        Hair = a.Hair;
        Face = a.Face;
        CashWorn = a.CashWorn.ToList();
        Equips = a.Equips.ToList();
    }
}

// One name plate: a peer's Name event, or the character's synced tag. HasName
// gates the draw (a peer shows no plate until its Name arrives, even if
// a foreign client sends an empty one).
public sealed class PlateArt : Component
{
    public bool HasName;
    public string Name = "";
    public int Plate;
}
