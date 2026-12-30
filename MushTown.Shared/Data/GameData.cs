using System.Text.Json.Serialization;

namespace MushTown.Shared;

// OS cursor hotspot (assets/ui/cursor.json): the WZ origin of Cursor state 0.
public sealed class CursorData
{
    public int X { get; set; }
    public int Y { get; set; }
}

// One animated cursor set (assets/ui/cursor_{hover,click,item}.json): WZ
// Cursor state frames with per-frame hotspots (origins) and delays.
public sealed class CursorAnimData
{
    public List<CursorAnimFrame> Frames { get; set; } = new();
}

public sealed class CursorAnimFrame
{
    public string Image { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Delay { get; set; }
}

// Exported map file: assets/maps/{id}.json
public sealed class MapData
{
    public int MapId { get; set; }
    public MapInfo Info { get; set; } = new();
    public List<BackItem> Backs { get; set; } = new();
    public List<TileItem> Tiles { get; set; } = new();
    public List<ObjItem> Objs { get; set; } = new();
    public List<FootholdItem> Footholds { get; set; } = new();
    public List<PortalItem> Portals { get; set; } = new();
    public List<LadderItem> Ladders { get; set; } = new();
    public List<LifeItem> Life { get; set; } = new();
    public List<NpcSpawn> Npcs { get; set; } = new();
    // WZ reactor placements (today only the Chaos Zakum altar on 280030000: the exporter reads
    // reactors for that map only, every other map exports an empty list).
    public List<ReactorItem> Reactors { get; set; } = new();
    public MiniMapData MiniMap { get; set; } = new();
}

public sealed class MapInfo
{
    // Camera clamp rect.
    public int VrLeft { get; set; }
    public int VrTop { get; set; }
    public int VrRight { get; set; }
    public int VrBottom { get; set; }

    // Where the player appears. SpawnY is the ground under the spawn portal.
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }

    // Raw WZ info/bgm ("Bgm58/The Beginnig of The Adventure"): the client
    // turns it into a file key with SoundKey.FromBgm.
    public string Bgm { get; set; } = "";

    // WZ info/returnMap: the map a dead player revives on (the town the map
    // belongs to). A town points at itself.
    public int ReturnMap { get; set; }

    // WZ info/barrierArc: the Arcane Power the map asks for (0 = none).
    public int BarrierArc { get; set; }

    // Boss field metadata from WZ info (omitted when default so normal map JSONs stay unchanged).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int BossMobId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FieldType { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ForcedReturn { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReviveCurFieldOfNoTransfer { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReviveX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReviveY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReviveNotDamagedMs { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ConsumeItemCoolTime { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideMinimap { get; set; } // WZ info/hideMinimap (e.g. Von Bon 105200510 bakes 9 purple circles into its minimap PNG)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsDecView { get; set; } // WZ info/isDecView: dark circle sight restriction (e.g. Von Bon realm 105200520)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsFixDec { get; set; } // WZ info/isFixDec: periodic fixed % HP drain (e.g. Von Bon realm 105200520)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DecHpr { get; set; } // WZ info/decHPr: % max HP drained per tick
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DecIntervalMs { get; set; } // WZ info/decInterval: ms between drain ticks
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoChair { get; set; } // WZ info/noChair: sitting on chairs is forbidden on this map
}

// WZ miniMap node: the canvas plus the world rect it covers. The rect's
// top-left is (-CenterX, -CenterY) (the names lie), size Width x Height.
// Same mapping as WzComparerR2's minimap renderer (UIMiniMap.cs).
public sealed class MiniMapData
{
    public string Image { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int CenterX { get; set; }
    public int CenterY { get; set; }

    public string Mark { get; set; } = ""; // the icon in the big header (MapHelper.img/mark)

    // The pixel size of the canvas art. Width/Height are world units; the
    // minimap window is sized to these instead.
    public int ArtW { get; set; }
    public int ArtH { get; set; }

    // World point to a dot inside a drawn box of drawW x drawH.
    public (int X, int Y) ToDot(float wx, float wy, int drawW, int drawH) =>
        ((int)((wx + CenterX) / Width * drawW), (int)((wy + CenterY) / Height * drawH));
}

// One row of the official minimap filter: the name, where it sits and where
// its checkbox sits, all read from UIMap.img/MiniMap/filter.
public sealed class MinimapFilterRow
{
    public string Row { get; set; } = "";
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int CheckX { get; set; }
    public int CheckY { get; set; }
}

public sealed class BackItem
{
    // Draw position of the image top-left corner: the WZ origin is already taken off.
    // It is a parallax anchor, not a world position (see Type).
    public int X { get; set; }
    public int Y { get; set; }
    public string Image { get; set; } = "";

    // Baked map Spine clip under assets/ (null for an image background).
    // X/Y are the skeleton origin, not the image top-left.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Spine { get; set; }

    // True when the background is drawn in front of the map and characters.
    public bool Front { get; set; }

    // Mirrored horizontally (WZ "f").
    public bool Flip { get; set; }

    // WZ "type": 0 none, 1 tile horizontal, 2 tile vertical, 3 both,
    // 4/6 = horizontal axis drifts with time, 5/7 = vertical axis does.
    public int Type { get; set; }

    // Tile step in pixels (WZ "cx"/"cy"); 0 means "the image's own size".
    public int Cx { get; set; }
    public int Cy { get; set; }

    // Parallax rate in percent (WZ "rx"/"ry"): 0 = pinned to the screen, -100 = pinned to the map.
    public int Rx { get; set; }
    public int Ry { get; set; }

    // WZ "spineRandomStart": the client picks a random starting time on entry.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RandomStart { get; set; }
}

public sealed class TileItem
{
    // Draw position of the image top-left corner.
    public int X { get; set; }
    public int Y { get; set; }
    public string Image { get; set; } = "";

    // Map layer 0-7 (WZ layer group). Layers are drawn in order, 0 first.
    public int Layer { get; set; }

    // Image layer inside the map layer (WZ "z"); bigger Z is drawn later.
    public int Z { get; set; }
}

// One map object: same Layer/Z rules as TileItem.
public sealed class ObjItem
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Image { get; set; } = "";

    // Baked map Spine clip under assets/ (null for an image object).
    // X/Y are the skeleton origin, not the image top-left.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Spine { get; set; }

    // Mirrored horizontally (WZ "f").
    public bool Flip { get; set; }

    public int Layer { get; set; }
    public int Z { get; set; }

    // WZ "hide": the default map state does not draw this object.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hide { get; set; }

    // WZ "tags": kept for map events (not implemented yet).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tags { get; set; }

    // WZ "spineRandomStart": the client picks a random starting time on entry.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RandomStart { get; set; }

    // WZ dynamic platform metadata (e.g. Princess No 811000500 NH0..NH4 with SN0 linking foothold/4/*).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Dynamic { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Sn { get; set; }
}

// The Chaos Zakum map's side platforms (T-20261220213448): its layer-5 footholds and objs. They stand only
// while the fight's flame stands, and in stage 2's charges.
public static class ZakumPlatforms
{
    public const int Map = 280030000;
    public const int Layer = 5;
}

// One ground line segment. Layer groups footholds (higher layer = drawn in front).
public sealed class FootholdItem
{
    public int X1 { get; set; }
    public int Y1 { get; set; }
    public int X2 { get; set; }
    public int Y2 { get; set; }
    public int Layer { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Sn { get; set; } // WZ foothold id (used to match dynamic obj SN0)
}

// Portal number rules shared by exporter proof and client use (the two must
// agree, so they live here, not as magic numbers at each site).
public static class PortalRules
{
    public const int NoTarget = 999999999; // tm with no target (spawns, one-way entrances, return doors with Return set)
    public const int ArrivalLookUp = 10; // arrival search starts this far above the portal point
    public const int Visible = 2; // pt of a portal the minimap draws
    public const int Contact = 3; // pt of a contact portal: entering its hRange/vRange rectangle travels (never Up)
    public const int ContactDefaultRange = 100; // fallback when a contact portal omits hRange/vRange; unverified
}

// One portal: ↑ walks into (Tm, Tn), unless Tm is NoTarget (a dead end).
// A pt=3 contact portal has no art: entering [X-HRange/2, X+HRange/2) x
// [Y-VRange/2, Y+VRange/2) travels by itself, separate from the Up doors.
// A Return portal with Tm == NoTarget goes back to BossReturnMap instead.
// Live Up doors also carry art frames; dead ones and contact doors have no Frames.
public sealed class PortalItem
{
    public string Pn { get; set; } = "";
    public int Pt { get; set; } // the portal type: 0 spawn, 1 hidden, 2 visible, 3 contact, 6/7/10 script (the minimap draws only 2)
    public int X { get; set; }
    public int Y { get; set; }
    public int Tm { get; set; }
    public string Tn { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Return { get; set; } // the boss field's way back to the map the player entered from
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HRange { get; set; } // pt=3: WZ hRange, full width of the automatic rectangle centered on X
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int VRange { get; set; } // pt=3: WZ vRange, full height of the automatic rectangle centered on Y
    public List<PortalFrame> Frames { get; set; } = new();
}

public sealed class PortalFrame
{
    public string Image { get; set; } = "";
    public int Dx { get; set; }
    public int Dy { get; set; }
    public int Delay { get; set; }
}

// One climbable ladder or rope: a vertical bar from Y1 to Y2 at X.
// Ladder is true for ladders (climb pose), false for ropes (hang pose).
public sealed class LadderItem
{
    public int X { get; set; }
    public int Y1 { get; set; }
    public int Y2 { get; set; }
    public bool Ladder { get; set; }
}

// One mob spawn point: the WZ life node with type "m" (NPCs live in MapData.Npcs).
// X/Cy is the feet point (the simulator places life at x,cy: FrmMapRender.cs:1612).
public sealed class LifeItem
{
    public int MobId { get; set; }
    public int X { get; set; }
    public int Cy { get; set; }
}

// One WZ reactor placed on a map: its art frames, and the one item event of its stage 0
// (the item it accepts, how many, and the lt/rb box around its point). The box stays
// relative to (X, Y) exactly as WZ stores it; Contains is the only reader.
public sealed class ReactorItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public bool Flip { get; set; }
    public int ItemId { get; set; } // the event's item (WZ event/0/0)
    public int Count { get; set; } // how many of it one sacrifice takes (WZ event/0/1)
    public int LtX { get; set; }
    public int LtY { get; set; }
    public int RbX { get; set; }
    public int RbY { get; set; }
    public List<ReactorFrame> Frames { get; set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ReactorState>? States { get; set; } // multi-state reactors (e.g. Queen 1058019 states 0..3 with hit transitions)

    // A world point inside the event box (both edges inclusive, as every lt/rb box here).
    public bool Contains(float x, float y) =>
        x >= X + LtX && x <= X + RbX && y >= Y + LtY && y <= Y + RbY;
}

public sealed class ReactorState
{
    public List<ReactorFrame> Idle { get; set; } = new();
    public List<ReactorFrame> Hit { get; set; } = new();
}

public sealed class ReactorFrame
{
    public string Image { get; set; } = "";
    // Draw offset from the reactor point: -origin, flip already folded in at export
    // (the same rule ObjItem.X uses), so the client just draws at (X+Dx, Y+Dy).
    public int Dx { get; set; }
    public int Dy { get; set; }
    public int Delay { get; set; }
}

// One NPC placed on a map (life type "n", hide=1 skipped at export).
public sealed class NpcSpawn
{
    public int NpcId { get; set; }
    public int X { get; set; }
    public int Cy { get; set; }
    public bool FacingRight { get; set; }
}

// A mob's touch box (T-20261224104736): the WZ lt/rb of the idle action's first frame, px from the mob's feet, as drawn facing left.
public readonly record struct MobTouchBox(int Left, int Top, int Right, int Bottom);

// Exported mob file: assets/mob/{id}.json. Stats come from the WZ info node;
// only Aggro is a v1 feel number (the WZ has no chase range).
public sealed class MobData
{
    public int MobId { get; set; }
    public string Name { get; set; } = "";
    public int Level { get; set; } = 0; // WZ info/level; 0 = unknown/neutral (old JSON)
    public string ElemAttr { get; set; } = ""; // WZ info/elemAttr, e.g. "F2I3"; empty = neutral
    public long MaxHp { get; set; }
    public long MaxMp { get; set; } // WZ info/maxMP: the MP MP Eater absorbs from this mob (0 = has none)
    public double Def { get; set; } // fraction of damage blocked, 0-1 (PDRate/100)
    public long Exp { get; set; } // kill award (the WZ exp node)
    public int Acc { get; set; } // WZ info/acc: the accuracy that cuts the player's dodge chance (0 = old JSON)
    public long Touch { get; set; } // contact damage (flat: mobs roll no variance in v1)
    public int Speed { get; set; } // walk px/s (100 + the WZ speed percent); a flying mob's flight px/s (100 + the WZ flySpeed)
    public int Aggro { get; set; } // chase range in x px (0 = never chases)
    public bool Boss { get; set; } // a boss: long grave, fat purse, wide touch, HP bar
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Gage { get; set; } // WZ UIWindow2.img/MobGage/Mob/<id> exists: this mob wears the top boss bar (arms do not)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HpTagColor { get; set; } // WZ info/hpTagColor, the MobGage fill strip index (1..22); fill use unverified
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HpTagBgcolor { get; set; } // WZ info/hpTagBgcolor, the MobGage background strip index; background use unverified
    public string GageIcon { get; set; } = ""; // exported icon path the MobGage entry points at (ui/boss_icon_<family>.png); "" = none
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoFlip { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobTouchBox? TouchBox { get; set; } // null: no WZ box (a Spine mob, or an old mob json), the sim's box around the feet stands
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BodyAttack { get; set; } // WZ info/bodyAttack: its body hurts who it touches. A mob without it bumps nobody (T-20261222220534)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Mad { get; set; } // WZ info/MADamage
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double MDef { get; set; } // WZ info/MDRate/100
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Eva { get; set; } // WZ info/eva
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HpRecovery { get; set; } // WZ info/hpRecovery
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MpRecovery { get; set; } // WZ info/mpRecovery
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FirstAttack { get; set; } // WZ info/firstAttack
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MbookId { get; set; } // WZ info/mbookID
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RemoveAfter { get; set; } // WZ info/removeAfter (seconds)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideHp { get; set; } // WZ info/hideHP
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideName { get; set; } // WZ info/hideName
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FixedBodyAttackDamageR { get; set; } // WZ info/fixedBodyAttackDamageR
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long FixedDamage { get; set; } // WZ info/fixedDamage (e.g. Gollux reward heart 9601461)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Invincible { get; set; } // WZ info/invincible (e.g. purified reward heart 9601463)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SpecialDieAction { get; set; } // WZ info/specialDieAction: 1 = play the dieF action on death (T-20261230002333)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? Revive { get; set; } // WZ info/revive/*
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobSelfDestruction? SelfDestruction { get; set; } // WZ info/selfDestruction
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobAttackDef>? Attacks { get; set; } // WZ info/attack/*
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobSkillRef>? Skills { get; set; } // WZ info/skill/*
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobTransDef? Trans { get; set; } // WZ info/trans (e.g. Pierre hat color shift)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobLinkDef? LinkMob { get; set; } // WZ info/linkMob (e.g. Pierre twin revive lock)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? BindRemoveMob { get; set; } // WZ info/bindRemoveMob (summons cleared on bind)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ClearAreaWarningOnBind { get; set; } // WZ info/clearAreaWarningOnBind or any attack
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool StopByBossBind { get; set; } // WZ info/stopByBossBind
    public List<MobAction> Actions { get; set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobAction>? AreaWarnings { get; set; } // WZ <action>/info/areaWarning: the picture an attack shows on the ground, Name = the action (the Zakum body's box and rock, T-20261222220533)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobAction>? AttackEffects { get; set; } // WZ <action>/info/effect: exported for Gollux attack effects (Name = "attack<N>")
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobAction>? AttackHits { get; set; } // WZ <action>/info/hit: exported for Gollux/CRA hit sparks (Name = "attack<N>")
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MobAction>? AttackBalls { get; set; } // WZ <action>/info/ball: projectile frames (Name = "attack<N>")
    public MobSpine? Spine { get; set; } // optional Spine rig; null for the normal per-frame path

    // The idle action: stand whenever the mob has one (a single picture stands
    // still), else move, else fly (e.g. Chaos Puco/Punco/Cuzco/Opachu).
    [JsonIgnore]
    public string Idle => Spine != null ? Spine.Idle
        : Actions.Any(a => a.Name == "stand") ? "stand"
        : Actions.Any(a => a.Name == "move") ? "move"
        : Actions.Any(a => a.Name == "fly") ? "fly"
        : "move";

    // A mob with a fly action flies (the Zakum summons 8800112..8800116): the server moves it straight at a player, off the footholds.
    [JsonIgnore]
    public bool Flies => Actions.Any(a => a.Name == "fly");

    // The body height over the feet: the Spine rig's height, or the idle frame's origin.
    // Floors, marks and hit points all read this instead of a current action's frame.
    [JsonIgnore]
    public float BodyHeight
    {
        get
        {
            if (Spine != null) return Spine.Height;
            return Actions.FirstOrDefault(a => a.Name == Idle)?.Frames.FirstOrDefault()?.OriginY ?? 0;
        }
    }
}

public sealed class MobSelfDestruction
{
    public int Action { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RemoveAfter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Hp { get; set; }
}

// One entry of WZ Mob/<id>.img/info/attack/<idx>, enriched with timing/range
// metadata from the corresponding attack<Action>/info node when present.
public sealed class MobAttackDef
{
    public int Index { get; set; }
    public int Action { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Type { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackRatio { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Cooltime { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ConMp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Magic { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int BulletSpeed { get; set; } // WZ info/attack/<idx>/bulletSpeed (type 2 shots, px/s)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FixAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FixDamR { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FixDamRType { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DamageSharingTime { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnlyAfterAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AfterAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AfterAttackCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Knockback { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int IgnoreStance { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DoFirst { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool StopByBind { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string ElemAttr { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Disease { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Level { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobCallSkill? CallSkill { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackAfter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int EffectAfter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AfterDelay { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int OneWay { get; set; } // -1 = left only, +1 = right only, 0 = unpinned
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MpBurn { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NotMissAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Tremble { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int TrembleForce { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RandDelayAttack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ClearAreaWarningOnBind { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnlyFsm { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RotateMinAngle { get; set; } // WZ attack<action>/info/rotateMinAngle (type 7; the angle is a project rule: WZ has no algorithm)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RotateMaxAngle { get; set; } // WZ attack<action>/info/rotateMaxAngle
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RotateMinDistance { get; set; } // WZ attack<action>/info/rotateMinDistance: the dead zone around sp (px)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MobAttackRange? Range { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Speak { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }
}

public sealed class MobCallSkill
{
    public int Skill { get; set; }
    public int Level { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Delay { get; set; }
}

// An all-zero rect (lt/rb = 0,0) may be a WZ empty placeholder; check bounds before using it as a hit area.
public sealed class MobAttackRange
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LtX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LtY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RbX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RbY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SpX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SpY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int R { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Start { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AreaCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Reverse { get; set; }
}

// One entry of WZ Mob/<id>.img/info/skill/<idx>.
public sealed class MobSkillRef
{
    public int Skill { get; set; }
    public int Level { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Action { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int EffectAfter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SkillAfter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SkillForbid { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnlyFsm { get; set; }
}

// WZ Mob/<id>.img/info/trans (e.g. Pierre 8900000/8900001/8900002 color shift).
public sealed class MobTransDef
{
    public List<int> Targets { get; set; } = new();
    public int TimeSec { get; set; }
    public int CooltimeSec { get; set; }
    public bool LinkHp { get; set; }
    public int HpTriggerOn { get; set; }
    public int HpTriggerOff { get; set; }
    public int WithMob { get; set; }
    public List<MobSkillRef> Skills { get; set; } = new();
}

// WZ Mob/<id>.img/info/linkMob (e.g. Pierre split twins 5s mutual revive).
public sealed class MobLinkDef
{
    public int Mob { get; set; }
    public int Skill { get; set; }
    public int SkillLevel { get; set; }
    public bool LinkRevive { get; set; }
    public int ReviveDelaySec { get; set; }
    public int ReviveHpPct { get; set; }
    public int HpTriggerOn { get; set; }
    public int HpTriggerOff { get; set; }
    public int ForcePartnerReviveTimeMs { get; set; }
}

// One exported Spine 2.1 mob: the rig it draws with, its WZ action names and
// the body page keys ("" is the main atlas page, otherwise a phaseAtlas key).
public sealed class MobSpine
{
    public string Rig { get; set; } = ""; // relative to assets/, e.g. spineboss/8800102/rig.json
    public Dictionary<string, string> Actions { get; set; } = new(); // WZ action -> skeleton animation
    public string Idle { get; set; } = "";
    public float Width { get; set; }
    public float Height { get; set; }
    public bool NoFlip { get; set; }
    public List<string> Looks { get; set; } = new();
    public MobHitBlend? HitBlend { get; set; } // WZ HitBlendEffect: flash these slots for a hit
    public List<MobSpineEffect> Effects { get; set; } = new(); // WZ spine_effect sub rigs, loaded on trigger
    public List<MobSpineEffectTrigger> EffectTriggers { get; set; } = new(); // inferred event -> sub rig animation
}

// WZ HitBlendEffect on a Spine mob: alpha/red/green/blue are the raw WZ
// numbers (0..255). The original client's loop timing is not documented.
public sealed class MobHitBlend
{
    public int Alpha { get; set; }
    public int Red { get; set; }
    public int Green { get; set; }
    public int Blue { get; set; }
    public int LoopCount { get; set; }
    public int DelayMs { get; set; }
    public List<string> Slots { get; set; } = new();
    public int Groups { get; set; } // HitBlendEffect/HitPartsToSlot group count
    public int EmptyGroups { get; set; }
    public List<string> MissingSlots { get; set; } = new(); // mapped slots the rig does not have
}

// One WZ spine_effect child: a self-contained rig. The trigger is game data
// (not in the WZ); the rig and its animation names are all the client needs.
public sealed class MobSpineEffect
{
    public string Name { get; set; } = "";
    public string Rig { get; set; } = ""; // relative to assets/
    public List<string> Animations { get; set; } = new();
}

// A main-skeleton event that starts a sub-rig animation: the event frame's string names the animation (EventString, the Zakum arms' "effect" and "buffeffect" events), or
// the event's own name is the animation name (EventString "", the body's bust_1..4: WZ has no field for it). Source records which.
public sealed class MobSpineEffectTrigger
{
    public string Event { get; set; } = "";
    public string EventString { get; set; } = "";
    public string Effect { get; set; } = "";
    public string Animation { get; set; } = "";
    public string Source { get; set; } = "";
}

// Drop kinds on the DropSpawn wire shape (mesos pay an amount, items an id+count).
public static class DropKind
{
    public const int Mesos = 0;
    public const int Item = 1;
}

// The WZ origin of one picture: this pixel of the frame sits on the feet.
public readonly record struct Origin(int X, int Y);

public sealed class MobAction
{
    public string Name { get; set; } = ""; // stand, move, hit1, die1
    public List<MobFrame> Frames { get; set; } = new();
}

public sealed class MobFrame
{
    public string Image { get; set; } = "";

    // Frame time in ms, from the WZ delay node (180 when a single-frame action has none).
    public int Delay { get; set; }

    // The frame's anchor in the picture (the WZ origin): this pixel lands on the
    // mob's feet. Frames differ, so it is per frame, not a constant.
    public int OriginX { get; set; }
    public int OriginY { get; set; }

    // The WZ lt/rb of this frame: its hit box, px from the feet, facing left (null: the frame has none, nothing meets the mob in it). MobBox.
    public MobTouchBox? Box { get; set; }
}

// Item def: assets/item/{id}.json. Potions heal (Hp/Mp from the WZ spec
// node); equips wear (Slot + bonuses from the WZ info node). v1 gear rules:
// a worn weapon's Atk is the attack (no weapon = 0), Def is defense points
// 1:1, Str/Dex add; level/job reqs ignored (official Lv10+ fits no v1 char).
// Icons are the WZ info/icon canvas.
public sealed class ItemData
{
    // Ids the code branches on (drops, shop stock, demo bags, swing sound,
    // tests). The roster itself is the scanned item dir: adding an item
    // means exporting it, no list edit here. (1040038 skipped: its official
    // name is unfit.)
    public const int RedPotion = 2000000; // +50 HP (spec hp)
    public const int BluePotion = 2000003; // +100 MP (spec mp)
    public const int PowerElixir = 2000005;
    public const int EyeOfFire = 4001017; // ETC item: the Zakum Chaos entry sacrifice
    public const int WeeklyPowerCrystal = 4001928; // ETC item: Intense Power Crystal (Weekly), dropped by the Chaos Zakum body with its own sell price
    public const int GolluxCoin = 4310288; // ETC item: Gollux Coin (Hard Gollux reward drop & Lucia 9390123 shop currency)
    // The dummy of the boss weapons not made yet (T-20261220213451): the warrior sword Zakum's Poisonic, exported with the name and text "未实现".
    public const int UnimplementedWeapon = 1302312;
    public const int Nodestone = 2439869; // Nodestone (Use): double-click gives 1 V point; every new character starts with SaveStore.NewCharaNodestones
    public const int Mop = 1442004; // Janitor's Mop (Wp, PAD 47)
    public const int Sergeant = 1040039; // Red Sergeant (Ma, DEX 1/PDD 25): orange rare
    public const int BambooRing = 1112134; // Bamboo Name Tag Ring (Ri, plate 58): cash shop (later)
    public const int InkRing = 1112135; // Ink-and-Wash Painting Name Tag Ring (Ri, plate 59): cash shop (later)
    public const int IslandRing = 1112162; // Island Travel Name Tag Ring (Ri, plate 129): cash shop (later)

    public const int LongSword = 1302007; // Long Sword (Wp, PAD 27): the shop of Sid (11000)
    public const int LolicoArmor = 1040015; // Brown Lolico Armor (Ma, PDD 15): the shop of Pan (21000)

    // The classic beginner kit (sword, undershirt, boxers, shoes). New
    // characters no longer wear it, but its exported defs and art stay; the
    // sword and shoes are worth 0 in the WZ.
    public static readonly int[] BeginnerKit = { 1302000, 1040002, 1060026, 1072833 };

    public const int TransparentHat = 1002186;
    public const int TransparentShoes = 1072153;
    public const int TransparentWeapon = 1702585;

    // The starter kit of the Fire/Poison Mage: the 140-level Pensalir
    // Magician set (setItemID 448), six pieces with base stats only, plus the
    // five pieces no boss drops (T-20261208115323): the emblem, the medal, the
    // secondary weapon, the heart and the badge. All eleven carry the default
    // Epic potential (EquipDefaults); flame lines only on the parts that take
    // them (the shield, the medal and the badge take none).
    public const int StarterHat = 1004230; // Pensalir Mage Sallet (Cp)
    public const int StarterOverall = 1052800; // Pensalir Robe (MaPn)
    public const int StarterGloves = 1082609; // Pensalir Gloves (Gv)
    public const int StarterShoes = 1072968; // Pensalir Boots (So)
    public const int StarterCape = 1102719; // Pensalir Cape (Sr)
    public const int StarterWand = 1372207; // Utgard Wand (Wp, short staff)
    public const int StarterEmblem = 1190301; // Gold Maple Leaf Emblem (Em), icon-only
    public const int StarterMedal = 1142100; // Maple Lover (Me), icon-only, worth 0 in the WZ
    public const int StarterSecondary = 1092089; // Deimos Sage Shield (Si), INT +10, tuc 8
    public const int StarterHeart = 1672079; // Fairy Heart (Hc), icon-only
    public const int StarterBadge = 1182306; // Shackles of Resentment (Ba), icon-only
    // The three totems of the Red Beryl Totem Set (T-20261208121122): in GMS an event rents them; here a new character wears them. Each is +30 on the four stats, +15 attack and +15 Magic ATT.
    public const int StarterTotem1 = 1202326; // Arthur Totem (To)
    public const int StarterTotem2 = 1202327; // Flash Totem (To)
    public const int StarterTotem3 = 1202328; // Red Beryl Totem (To)
    public static readonly int[] StarterEquips =
    {
        StarterHat, StarterOverall, StarterGloves, StarterShoes, StarterCape, StarterWand,
        StarterEmblem, StarterMedal, StarterSecondary, StarterHeart, StarterBadge,
        StarterTotem1, StarterTotem2, StarterTotem3,
    };

    // What a new character of this job wears. Only the Fire/Poison Mage has a kit; any other class throws, so a new class
    // has to bring its own case instead of silently starting with nothing worn (T-20261208115323).
    public static int[] StarterEquipsOf(int job) => job switch
    {
        StatTables.FirePoisonMage => StarterEquips,
        _ => throw new NotSupportedException($"job {job} has no starter kit"),
    };

    // Demo/test gear for the extended slots: in --wear the demo bag fills the
    // slots the starter kit leaves empty with these, and the tests use the same
    // ids to cover every extended slot. The kit already fills Cp, Gv, Sr, Em,
    // Me, Si, Hc and Ba, so DemoHat, DemoGloves, DemoCape, DemoMedal, DemoShield
    // and DemoBadge are no longer worn; StarterEmblem and StarterHeart stay in
    // the table so every extended slot keeps one row. Some have only icons in
    // this WZ version; their boxes show the icon and the doll draws no art.
    public const int DemoHat = 1000025; // Pilgrim Hat (Cp)
    public const int DemoGloves = 1082000; // Steel Fingerless Gloves (Gv)
    public const int DemoCape = 1103725; // Challenger Cape (Sr), wide enough to see beside the body
    public const int DemoShield = 1092003; // Stolen Fence (Si)
    public const int DemoFace = 1012091; // Charm (Af)
    public const int DemoEye = 1022271; // Frost Fiends Mask (Ay)
    public const int DemoEarring = 1032020; // Gold Drop Earrings (Ae), large enough to see beside the head
    public const int DemoPendant = 1122013; // Pendant (Pe), icon-only
    public const int DemoBelt = 1132017; // Belt (Be), icon-only
    public const int DemoMedal = 1140002; // Medal (Me), icon-only
    public const int DemoPocket = 1162000; // Pocket (Po), icon-only
    public const int DemoBadge = 1182000; // Badge (Ba), icon-only
    public const int DemoShoulder = 1152196; // Arcane Umbra Knight Shoulder (Sh), icon-only
    public static readonly int[] DemoSlotGear =
    {
        DemoHat, DemoGloves, DemoCape, DemoShield, DemoFace, DemoEye, DemoEarring,
        DemoPendant, DemoBelt, DemoMedal, DemoPocket, DemoBadge, DemoShoulder, StarterEmblem, StarterHeart,
    };

    // Local permanent skin items, outside the WZ item range. The cosmetic uses the same ID
    // so the default tone (skin 0) is distinct from a non-cosmetic item.
    public const int DefaultSkinItem = 1_000_000_000;
    public static string SkinName(int skin) => skin == 0 ? "Default Skin" : $"Skin {skin}";
    public static int SkinItem(int skin) => DefaultSkinItem + skin;
    public static bool IsSkinItem(int id) => id is >= DefaultSkinItem and < DefaultSkinItem + CharaSlot.SkinCount;

    // The four free default hair/face coupons (Cash/0515.img). They are all
    // ordinary items now: no gender decides which pair a new character gets.
    public const int HairCoupon = 5157257; // Messy Hair Coupon, cosmetic 30020
    public const int HairCouponAlt = 5157258; // cosmetic 33390
    public const int FaceCoupon = 5158151; // Defiant Face Coupon, cosmetic 20000
    public const int FaceCouponAlt = 5158152; // cosmetic 20002
    public const int DefaultHair = 30020;
    public const int AltHair = 33390;
    public const int DefaultFace = 20000;
    public const int AltFace = 20002;

    // Beginner img per worn slot: the export and item validation use this row
    // to know which beginner art a gear slot replaces. The beginner
    // top, pants, shoes and sword are the pieces a later item of the same
    // slot replaces. An overall replaces the beginner longcoat and locks the
    // Bottom box, so no pants are worn under it.
    public static readonly Dictionary<string, string> BeginnerImgs = new()
    {
        ["Wp"] = "01302000",
        ["Ma"] = "01050287",
        ["MaPn"] = "01050287",
        ["Pn"] = "01060026",
        ["So"] = "01072833",
    };

    // The balloon style of the worn rings: the first chat ring wins, 0 is the
    // plain balloon. A name-tag ring names no style.
    public static int WornBalloonStyle(List<int>? worn, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (worn == null) return 0;
        foreach (int id in worn)
            if (defs.TryGetValue(id, out var d) && d.ChatBalloon != 0)
                return d.ChatBalloon;
        return 0;
    }

    // Worn bonuses: the weapon's attack, the armour's stats and max HP/MP.
    public static (int weapon, int str, int dex, int def, int hp, int mp) EquipBonus(List<int>? worn, IReadOnlyDictionary<int, ItemData> defs)
    {
        int weapon = 0, str = 0, dex = 0, def = 0, hp = 0, mp = 0;
        if (worn == null) return (weapon, str, dex, def, hp, mp);
        foreach (int id in worn)
        {
            if (!defs.TryGetValue(id, out var d) || d.Slot == null) continue;
            if (d.Slot == "Wp") weapon = Math.Max(weapon, d.Atk);
            str += d.Str;
            dex += d.Dex;
            def += d.Def;
            hp += d.MaxHp;
            mp += d.MaxMp;
        }
        return (weapon, str, dex, def, hp, mp);
    }

    // The Equipment records of the worn gear, the weapon's physical attack too (T-20261211095050: ATT is summed over every piece like MATT, so a totem's or a badge's
    // attack counts; WornGear no longer adds the weapon alone). Every number is a sum over the worn pieces. WZ incSpeed / incJump are
    // percent points of the base value, so they are PERCENT records, and so are incMHPr / incMMPr (as in set effects); bdR is boss damage points (as a
    // flame line's); the rest are FLAT.
    // incMDD / incACC / incEVA are not here: no stat key or formula reads them yet. incARC / incAUT (the totems') go to Arcane Power and Sacred Power, and the combat
    // reads them too (the map's Arcane Force; the user decided 2026-12-11). An Arcane Symbol has no slot, so it is not summed here: SymbolStats gives its ARC.
    public static IEnumerable<StatModifier> EquipModifiers(List<int>? worn, IReadOnlyDictionary<int, ItemData> defs)
    {
        var gear = (worn ?? new List<int>()).Select(id => defs.GetValueOrDefault(id)).Where(d => d?.Slot != null).Select(d => d!).ToList();
        yield return new(StatKey.STR, StatValueType.FLAT, gear.Sum(d => d.Str), StatSource.Equipment);
        yield return new(StatKey.DEX, StatValueType.FLAT, gear.Sum(d => d.Dex), StatSource.Equipment);
        yield return new(StatKey.INT, StatValueType.FLAT, gear.Sum(d => d.Int), StatSource.Equipment);
        yield return new(StatKey.LUK, StatValueType.FLAT, gear.Sum(d => d.Luk), StatSource.Equipment);
        yield return new(StatKey.MAX_HP, StatValueType.FLAT, gear.Sum(d => d.MaxHp), StatSource.Equipment);
        yield return new(StatKey.MAX_MP, StatValueType.FLAT, gear.Sum(d => d.MaxMp), StatSource.Equipment);
        yield return new(StatKey.MAX_HP, StatValueType.PERCENT, gear.Sum(d => d.MaxHpPct), StatSource.Equipment);
        yield return new(StatKey.MAX_MP, StatValueType.PERCENT, gear.Sum(d => d.MaxMpPct), StatSource.Equipment);
        yield return new(StatKey.BOSS_PCT, StatValueType.FLAT, gear.Sum(d => d.BossPct), StatSource.Equipment);
        foreach (var d in gear)
            if (d.IedPct > 0)
                yield return new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 1.0 - d.IedPct / 100.0, StatSource.Equipment);
        yield return new(StatKey.DEF, StatValueType.FLAT, gear.Sum(d => d.Def), StatSource.Equipment);
        yield return new(StatKey.ATT, StatValueType.FLAT, gear.Sum(d => d.Atk), StatSource.Equipment);
        yield return new(StatKey.MATT, StatValueType.FLAT, gear.Sum(d => d.Mad), StatSource.Equipment);
        yield return new(StatKey.SPEED, StatValueType.PERCENT, gear.Sum(d => d.Speed), StatSource.Equipment);
        yield return new(StatKey.JUMP, StatValueType.PERCENT, gear.Sum(d => d.Jump), StatSource.Equipment);
        yield return new(StatKey.ARCANE_POWER, StatValueType.FLAT, gear.Sum(d => d.Arc), StatSource.Equipment);
        yield return new(StatKey.SACRED_POWER, StatValueType.FLAT, gear.Sum(d => d.Aut), StatSource.Equipment);
    }

    public int ItemId { get; set; }
    public string Name { get; set; } = ""; // String.wz name (Consume/Eqp): the exporter fails loud when missing
    public string Desc { get; set; } = ""; // the flavour text of String.wz: potions, cash coupons and cash rings have one
    public string Image { get; set; } = "";
    public int IconW { get; set; } // width of the info/icon PNG, px (the drop row layout uses it)
    public long Hp { get; set; }
    public long Mp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HpR { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MpR { get; set; }
    public long Price { get; set; } // WZ info/price: what the shop charges (sell pays half, min 1); 0 = free (the exporter refuses a piece with no price node)
    public bool NoPotential { get; set; } // WZ info/noPotential: this piece can never carry potential
    public bool FixedPotential { get; set; } // WZ info/fixedPotential: its potential lines are given and the cube can not reroll them
    public int ReqLevel { get; set; } // WZ info/reqLevel: the level it asks for (0 = none, and v1 does not enforce it)
    public string? Slot { get; set; } // equip slot (WZ islot); null = consumable
    public int Atk { get; set; } // WZ incPAD
    public int Attack { get; set; } = 1; // WZ info/attack: the swing action (missing = 1, the one-handed sword)
    public int AttackSpeed { get; set; } // WZ info/attackSpeed of a weapon: 2 is the fastest, 9 the slowest (0 = none)
    public int Def { get; set; } // WZ incPDD
    public int Str { get; set; } // WZ incSTR
    public int Dex { get; set; } // WZ incDEX
    public int Int { get; set; } // WZ incINT (shown only: no formula reads it yet)
    public int Luk { get; set; } // WZ incLUK (shown only)
    public int Mad { get; set; } // WZ incMAD (shown only)
    public int Mdd { get; set; } // WZ incMDD (shown only)
    public int Acc { get; set; } // WZ incACC (shown only)
    public int Eva { get; set; } // WZ incEVA (shown only)
    public int Speed { get; set; } // WZ incSpeed (shown only)
    public int Jump { get; set; } // WZ incJump (shown only)
    public int ReqStr { get; set; } // WZ reqSTR (shown only)
    public int ReqDex { get; set; } // WZ reqDEX
    public int ReqInt { get; set; } // WZ reqINT
    public int ReqLuk { get; set; } // WZ reqLUK
    public int SetId { get; set; } // WZ info/setItemID: the equipment set this piece belongs to (assets/set/<id>.json; 0 = none)
    public string Category { get; set; } = ""; // the tooltip's category line (ItemCategory)
    public int ReqJob { get; set; } // WZ info/reqJob bit mask: 1 Warrior, 2 Magician, 4 Bowman, 8 Thief, 16 Pirate (0 = any)
    public int MaxHp { get; set; } // WZ incMHP: the max HP a worn equip adds (Hp above is a potion's heal)
    public int MaxMp { get; set; } // WZ incMMP
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MaxHpPct { get; set; } // WZ incMHPr
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MaxMpPct { get; set; } // WZ incMMPr
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int BossPct { get; set; } // WZ bdR: boss damage points
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int IedPct { get; set; } // WZ imdR: ignore enemy defense points (multiplicative per piece)
    public int NameTag { get; set; } // WZ info/nameTag: UI NameTag.img node (0 = plain black box)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MedalTag { get; set; } // WZ info/medalTag: UI NameTag.img/medal node (0 = none)
    public int ChatBalloon { get; set; } // WZ info/chatBalloon: the style of the speech balloon (0 = the plain one)
    public bool HasArt { get; set; } // the exporter wrote doll frames for this equip (rings carry none)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MoveEffectDef? MoveEffect { get; set; } // WZ info/effect (Effect/CharacterEff.img/*)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetSetId { get; set; } // WZ Pet info/setItemID, separate from equipment sets
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetNameTag { get; set; } // pet name tag, not the character's ring
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetChatBalloon { get; set; } // pet speech balloon, not the character's ring
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? CompatiblePets { get; set; } // numeric pet animation nodes of Character/PetEquip; null for other items
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetUpgradeSlots { get; set; } // WZ info/tuc
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PetitEquip { get; set; } // WZ info/petitEqp
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoPetEquipStatMove { get; set; } // WZ info/noPetEquipStatMoveItem
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetWonderGrade { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PetSweepForDrop { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PetPickupItem { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PetMultiPet { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PetAutoBuff { get; set; }
    public bool Cash { get; set; } // WZ info/cash: cash-shop cosmetic or utility, not normal gear or a consumable
    public bool FlameAdvantaged { get; set; } // a Boss piece: flame tiers +2 and the Advantaged weapon coefficients (gmsr-enhancement.md 4.7); no exported item sets it yet
    public int Cosmetic { get; set; } // WZ hair/face look or local skin item ID (0 = not a coupon)
    public int DamageSkin { get; set; } // the damage skin a coupon gives (Etc/DamageSkin.img id; 0 = not a damage skin coupon)
    public int VPoints { get; set; } // the V points one use gives (Etc/VCore.img coreGemstone vPoint; 0 = not a V point item)
    public int HonorExp { get; set; } // the Honor EXP one pickup gives (a Medal of Honor: used on pickup, never in the bag; the wiki's number, the WZ has none; 0 = not a medal)
    public int Arc { get; set; } // WZ info/incARC: an Arcane Symbol gives this much Arcane Power at level 1 (0 = not a symbol); a worn totem gives it as it is (EquipModifiers)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] // not written for the many pieces that have none: their jsons stay as they were
    public int Aut { get; set; } // WZ info/incAUT: a totem's Authentic Power, summed into Sacred Power by EquipModifiers
    public int OpenCore { get; set; } // the common node the first use unlocks (coreGemstone openCore; 0 = none): it then gives no V points, the rest of the uses do
    public int GemAnim { get; set; } // which open animation the box plays (coreGemstone animationID: 0 ani, 1 ani1, 2 ani2, 3 ani3)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Chair { get; set; } // WZ Item/Install/0301*.img chair (assets/chair/<id>.json)

    public static bool IsChairId(int id) => id / 10000 == 301;
}

// Exported chair definition (assets/chair/<id>.json, T-20261227160006).
// Layer Z < 0 draws behind the sitting character; Z >= 0 draws in front of the character.
public sealed class ChairData
{
    public int ItemId { get; set; }
    public int BodyRelMoveX { get; set; }
    public int BodyRelMoveY { get; set; }
    public int RecoveryHp { get; set; }
    public int RecoveryMp { get; set; }
    public List<ChairLayer> Layers { get; set; } = new();
}

public sealed class ChairLayer
{
    public string Name { get; set; } = "";
    public int Z { get; set; }
    public List<ChairFrame> Frames { get; set; } = new();
}

public sealed class ChairFrame
{
    public string Image { get; set; } = "";
    public int Ox { get; set; }
    public int Oy { get; set; }
    public int Delay { get; set; } = 150;
}

// Equipment movement/idle particle effect from Character info/effect + Effect/CharacterEff.img/*.
public sealed class MoveEffectDef
{
    public string Path { get; set; } = "";
    public bool GenOnMove { get; set; }
    public bool Follow { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Right { get; set; }
    public int Bottom { get; set; }
    public int Dx { get; set; }
    public int Dy { get; set; }
    public int Delay { get; set; }
    public int Interval { get; set; }
    public int Z { get; set; } = -1;
    public List<MoveEffectGroup> Groups { get; set; } = new();
}

public sealed class MoveEffectGroup
{
    public List<MoveEffectFrame> Frames { get; set; } = new();
}

public sealed class MoveEffectFrame
{
    public string Image { get; set; } = "";
    public int Ox { get; set; }
    public int Oy { get; set; }
    public int Delay { get; set; } = 100;
    public int A0 { get; set; } = 255;
    public int A1 { get; set; } = 255;
}

// Basic damage skin digits: assets/effect/dmg.json (BasicEff.img NoRed0,
// the set that also carries Miss/guard words, so it is the combat font).
// Digits[d] is the art for digit d; Oy aligns baselines at draw time.
public sealed class DmgData
{
    public List<DmgDigit> Digits { get; set; } = new();

    // The other WZ sets of a collected skin (assets/effect/dmg<id>.json):
    // Digits is NoRed0; Red1, Cri0 and Cri1 are the big normal, small
    // critical and big critical digits. The base skin carries Cri0, Cri1 and
    // Effect3 (NoCri1/effect) so it can show a critical number too.
    public List<DmgDigit> Red1 { get; set; } = new(); // NoRed1
    public List<DmgDigit> Cri0 { get; set; } = new(); // NoCri0
    public List<DmgDigit> Cri1 { get; set; } = new(); // NoCri1
    public List<DmgWord> Words { get; set; } = new(); // NoRed0 Miss/guard/resist/shot/counter (a skin may lack some)
    public DmgDigit? Effect3 { get; set; } // NoCri1/effect3: the picture a critical hit adds
    public DmgDigit? Sample { get; set; } // the preview picture; Ox/Oy are 0 when the WZ node has no origin
    public DmgUnit? Unit { get; set; } // NoCustom/NoRed0 of a unit skin ("1.2B"); null = plain digits
}

// One digit or picture: Ox/Oy is the WZ origin, the pixel that lands on the anchor.
public sealed class DmgDigit
{
    public string Image { get; set; } = "";
    public int Ox { get; set; }
    public int Oy { get; set; }
}

// A word picture of NoRed0 (Miss, guard, ...), drawn centered on its origin.
public sealed class DmgWord
{
    public string Name { get; set; } = "";
    public string Image { get; set; } = "";
    public int Ox { get; set; }
    public int Oy { get; set; }
}

// The unit skin data: the four unit pictures (WZ NoCustom/NoRed0 0..3: dot, K, M, B)
// and the dot gap.
// A critical number uses the same four pictures from NoCustom/NoCri0 (CriImages) and its own dot gap.
public sealed class DmgUnit
{
    public List<DmgDigit> Images { get; set; } = new();
    public List<DmgDigit> CriImages { get; set; } = new();
    public int DotSpace { get; set; } // gap after the decimal point
    public int CriDotSpace { get; set; } // the same for a critical number

    // 1234567890 -> "1.2B": K/M/B, one decimal only when it is not zero.
    public static string Format(long damage)
    {
        if (damage < 1000) return damage.ToString();
        long scale = 1000;
        int unit = 0;
        while (unit < 2 && damage >= scale * 1000)
        {
            scale *= 1000;
            unit++;
        }
        long whole = damage / scale;
        long tenth = damage / (scale / 10) % 10;
        char suffix = unit == 0 ? 'K' : unit == 1 ? 'M' : 'B';
        return tenth == 0 ? $"{whole}{suffix}" : $"{whole}.{tenth}{suffix}";
    }
}

// Animated char-select overlay: assets/ui/{stem}.json (ghost, portal,
// motes). One frame per numbered WZ child; alpha runs A0->A1 over Delay.
// The anchor is the slot feet plus Off (portal/motes carry WZ offsets,
// the ghost has none and anchors straight on the feet).
public sealed class UiFramesData
{
    public int OffX { get; set; }
    public int OffY { get; set; }
    public List<UiFrame> Frames { get; set; } = new();
}

public sealed class UiFrame
{
    public string Image { get; set; } = "";
    public int Ox { get; set; } // origin: anchor minus this draws the frame
    public int Oy { get; set; }
    public int Delay { get; set; } // frame time in ms
    public int A0 { get; set; } // start alpha (missing in WZ means 255)
    public int A1 { get; set; } // end alpha (missing means hold A0)
}

// Loading-screen backgrounds: assets/ui/loadbg/sets.json. One set per WorldSelect subfolder (a different official world
// each). Frames are the exported full-screen pngs of that set. The client shows frame 0 as a still and loads just the set
// it picks.
public sealed class LoadingSetsData
{
    public int FrameMs { get; set; } = 100; // no runtime reader (the background is a still): kept because the exported sets.json has it
    public List<LoadingSetData> Sets { get; set; } = new();
}

public sealed class LoadingSetData
{
    public string Name { get; set; } = ""; // the WorldSelect subfolder name
    public List<string> Frames { get; set; } = new(); // ui/loadbg/<name>_<n>.png, in play order
}

// The numbers of one speech balloon style (assets/ui/balloon_{Style}.json,
// written by the exporter from UI/ChatBalloon.img/<Style>). The art is ten
// pictures named balloon_{Style}_{piece}.png.
public sealed class BalloonStyleData
{
    public int Style { get; set; }
    public int Border { get; set; } // the corner art: the border of the bubble
    public int ArrowX { get; set; } // the tail: draw it at (bubble middle + ArrowX, bubble bottom + ArrowY)
    public int ArrowY { get; set; }
    public int Color { get; set; } // the text color (ARGB)
}

// One quest balloon animation (assets/ui/npc_quest_<n>.json): one delay and
// one tail tip per frame. The WZ origin is the centre, not the tail.
public sealed class QuestMarkData
{
    public List<int> Delays { get; set; } = new();
    public List<int> TailX { get; set; } = new();
    public List<int> TailY { get; set; } = new();
}
// Exported name tag plate: assets/ui/tag/ring{node}.json + ring{node}_{w,c,e}.png.
// A 3-slice bar (UI NameTag.img node): origins anchor each canvas (draw pos =
// anchor minus origin), Clr tints the name. Slice png sizes come from the art.
public sealed class NameTagData
{
    public int Clr { get; set; }
    public int WOx { get; set; }
    public int WOy { get; set; }
    public int COx { get; set; }
    public int COy { get; set; }
    public int EOx { get; set; }
    public int EOy { get; set; }
}

// Exported class roster: assets/ui/jobs.json (Login.img/ClassSelect). One
// entry per class card in WZ order; the client pages the grid 14 at a time
// and shows the picked class's own art, name, mark, blurb, and stats.
public sealed class JobListData
{
    public List<JobData> Jobs { get; set; } = new();
}

// The hover text of the stat panel rows: assets/ui/stat_desc.json
// (UICharacterInfo.img/common/detailStat/Stat/<n>). Rows[i] belongs to the
// panel's row i (the order of HudStat.StatRows), so the client needs no table.
public sealed class StatDescData
{
    public List<StatDescRow> Rows { get; set; } = new();
}

public sealed class StatDescRow
{
    public string Title { get; set; } = ""; // the official row name
    public List<string> Lines { get; set; } = new(); // the official explanation, one entry per line
}

// The default passives of the skill window beginner page:
// assets/skill/passive/passives.json, one row per DefaultPassiveSkills entry
// (same order). The values of the texts are already put in at the highest level.
public sealed class DefaultPassiveSkillData
{
    public List<DefaultPassiveSkillRow> Rows { get; set; } = new();
}

public sealed class DefaultPassiveSkillRow
{
    public string Label { get; set; } = ""; // the source name of the stat hover
    public string Name { get; set; } = "";
    public string Icon { get; set; } = ""; // under assets/
    public int MaxLevel { get; set; }
    public List<string> Desc { get; set; } = new(); // what the skill is, one entry per line
    public List<string> Effect { get; set; } = new(); // what it gives, one entry per line
}

public sealed class JobData
{
    public int Id { get; set; } // job id (210 = Fire/Poison Mage)
    public string Art { get; set; } = ""; // big class illustration, 713x679 (13100) to 1443x992 (17500); Saitama 1434x1421 weighs most
    public int ArtX { get; set; } // art WZ origin: draw at (-ArtX, -ArtY)
    public int ArtY { get; set; }
    public string Card { get; set; } = ""; // 152x74 list card
    public string Name { get; set; } = ""; // big class name art
    public string Mark { get; set; } = ""; // branch mark art ("Warrior")
    public string Sub { get; set; } = ""; // WZ subName, e.g. "Pinnacle of Combat"
    public List<string> Lines { get; set; } = new(); // WZ desc, one line per entry
    public string Race { get; set; } = ""; // WZ race, e.g. "Explorer"
    public string Move { get; set; } = ""; // WZ move, e.g. "Jumping"
    public string Stat { get; set; } = ""; // WZ stat, e.g. "STR"
}

// Exported character action: assets/chara/body/{action}.json (plain body,
// only boxers) or assets/chara/gear/{imgId}/{action}.json (one gear's parts).
public sealed class CharaData
{
    public List<CharaFrame> Frames { get; set; } = new();
}

public sealed class CharaFrame
{
    public int Delay { get; set; }
    public List<CharaPart> Parts { get; set; } = new();
}

public sealed class CharaPart
{
    public string Image { get; set; } = "";

    // Source img id (00002000, 01050287, ...): the doll merge appends the
    // worn gear parts to the plain body parts.
    public string Img { get; set; } = "";

    // Image top-left corner in character space. Anchor (0,0) is between the feet.
    public int X { get; set; }
    public int Y { get; set; }

    // Draw order from zmap.img; smaller draws later (in front). List is sorted back-to-front.
    public int Z { get; set; }
}

// The map window data the exporter wrote: assets/ui/mapui.json.
public sealed class MapUiData
{
    public ChannelUiData Channel { get; set; } = new();
    public List<MapNameUi> Maps { get; set; } = new();
}

// The world name in the MENU window's channel pill (the String.wz folder).
public sealed class ChannelUiData
{
    public string World { get; set; } = "";
}

// First occurrence order is the order of the world map rows.
public sealed record MapLifeIndex(int[] NpcIds, int[] MobIds)
{
    // Read only the spawn lists from the final map, after skipped NPCs were removed.
    private sealed record Spawns(NpcSpawn[] Npcs, LifeItem[] Life);

    public static MapLifeIndex Read(string path)
    {
        using var file = File.OpenRead(path);
        var spawns = System.Text.Json.JsonSerializer.Deserialize<Spawns>(file)!;
        return new(spawns.Npcs.Select(n => n.NpcId).Distinct().ToArray(),
            spawns.Life.Select(l => l.MobId).Distinct().ToArray());
    }
}

// One map's official names (String.wz Map.img) and optional spawn index.
public sealed class MapNameUi
{
    public MapLifeIndex? Index { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Street { get; set; } = "";
}
