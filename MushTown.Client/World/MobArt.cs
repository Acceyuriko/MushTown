using MushTown.Shared;

namespace MushTown.Client;

// Mob and drop art state, one per live view (moved to tree children in
// S6). The mob plays its own anim on Update: a flinch returns to the
// idle, the death anim marks the Owner dead and the game collects it
// after the tree step. Drops also tick and draw by state, and both still
// draw through the y-sorted list (the tree never y-sorts; S8 verdict: the
// list stays).
public sealed class MobArt : Component
{
    public int Mob;
    public MobData Data = null!; // the exported file: frames and the idle name come from here
    public float X;
    public float Y;
    public bool FacingRight; // AI poses face along (raw art faces left)
    public int StillMoves; // how many Moves in a row came with no change of place (GameMobs.ApplyMove)
    public bool Bound; // bound (Erda Nova's Bind): the action stays on hit1 frame 0 and does not advance (SetBound)
    public float BoundMs; // how long the bind has run: it frames the bind aura (the mob's own action is frozen)
    public long Hp;
    public long MaxHp;
    public int ChainLayers; // the layers of Poison Chain's poison on it (0: none): the mark over its head says x<layers> (ChainPoisonEvent)
    public string Action { get; private set; } = ""; // stand, move, hit1, die1
    public List<MobFrame> Frames { get; private set; } = null!; // the frames of the current action: SetAction fills it
    public int Frame;
    public float Timer;

    // The idle is stand whenever the mob has that action (a single stand picture
    // stands still), and move only when it has no stand at all.
    public string Idle => Data.Idle;

    // One action at a time: the tick and the draw read the same list.
    public void SetAction(string action)
    {
        Action = action;
        Frames = FramesOf(action);
        Frame = 0;
        Timer = 0;
    }

    private List<MobFrame> FramesOf(string action) =>
        Data.Actions.FirstOrDefault(a => a.Name == action)?.Frames
            ?? throw new InvalidDataException($"mob {Mob} has no {action} action");

    // Bound: the mob freezes on the first frame of its hit action (the one picture these mobs have, 300 ms); free again: the idle.
    // A dead mob keeps its death: the game calls SetBound(false) before it plays die1 (GameMobs.ApplyHit).
    public void SetBound(bool bound)
    {
        if (Bound == bound) return;
        Bound = bound;
        BoundMs = 0;
        if (Owner.Dead) return;
        SetAction(bound ? "hit1" : Idle);
    }

    // Every frame carries its own delay from the WZ (the exporter reads
    // Mob/<id>.img/<action>/<n>/delay). The last frame loops: a flinch goes back
    // to the idle, the idles start over. Only the death ends the life: Frame
    // lands on Frames.Count there, so a corpse must not be ticked or drawn
    // again — CollectDead drops it first. A long tick (a lag spike) walks
    // several frames, or the 50 ms frames would play too slow.
    public override void Update(float dt)
    {
        if (Bound) { BoundMs += dt * 1000f; return; } // the bound mob stays on hit1 frame 0; only its aura loops on
        Timer += dt * 1000f;
        while (Timer >= Frames[Frame].Delay)
        {
            Timer -= Frames[Frame].Delay;
            if (++Frame < Frames.Count) continue;
            if (Action == "die1") { Owner.Dead = true; return; }
            if (Action == "hit1") { Action = Idle; Frames = FramesOf(Idle); }
            Frame = 0;
        }
    }

    // The mobs that finished their death anim: the tree skipped them
    // already, so this only drops the body, the dict entry, their mark stacks and their DoT icons.
    public static void CollectDead(Dictionary<int, MobArt> mobs, GameObject world, Dictionary<int, int> marks, Dictionary<int, List<int>> dots)
    {
        List<int>? gone = null;
        foreach (var (uid, m) in mobs)
            if (m.Owner.Dead) (gone ??= new()).Add(uid);
        if (gone == null) return;
        foreach (int uid in gone)
        {
            world.RemoveChild(mobs[uid].Owner);
            mobs.Remove(uid);
            marks.Remove(uid); // a dead mob takes my stacks with it
            dots.Remove(uid); // and its poison
        }
    }
}

// The frame an idle animation shows at a given time: the delays of the frames
// add up and the time runs through them again and again. A live mob plays its
// frames on Update; a world map tip plays an NPC or a monster with this.
// Only character dolls use Frame; NPCs and monsters stay on At.
public static class Idle
{
    public static int At(IReadOnlyList<int> delays, float timeMs)
    {
        int total = 0;
        foreach (int delay in delays) total += delay;
        int t = (int)(timeMs % total);
        for (int i = 0; i < delays.Count; i++)
        {
            t -= delays[i];
            if (t < 0) return i;
        }
        return delays.Count - 1;
    }

    // The standing doll walks 1-2-3-2-1, not 1-2-3-1: the return leg plays
    // the middle frames backwards. One and two frames have nothing to mirror.
    public static int PingPongAt(IReadOnlyList<int> delays, float timeMs)
    {
        int count = delays.Count;
        if (count <= 2) return At(delays, timeMs);
        int forward = 0;
        foreach (int delay in delays) forward += delay;
        int back = forward - delays[0] - delays[count - 1];
        int t = (int)(timeMs % (forward + back));
        if (t < forward) return At(delays, t);
        t -= forward;
        for (int i = count - 2; i >= 1; i--)
        {
            t -= delays[i];
            if (t < 0) return i;
        }
        return 1;
    }

    // A character doll's frame: stand1 uses PingPongAt, every other action At.
    public static int Frame(string action, IReadOnlyList<int> delays, float timeMs) =>
        action == "stand1" ? PingPongAt(delays, timeMs) : At(delays, timeMs);
}

// One ground drop: a meso pile (Amount) or a potion/equip (Id + Count). The
// icon pops from FromX/FromY, lands at X/Y, then bobs; a take flies it to the
// taker for 200ms. SpawnMs is the age of the current state in ms.
public enum DropState { Falling, Resting, Taken }

public sealed class DropArt : Component
{
    public const float FallMs = 400f;
    public const float TakeMs = 200f;

    public float FromX;
    public float FromY;
    public float X;
    public float Y;
    public float SpawnMs;
    public DropState State;
    public float Rotation;
    public float BobPhase;
    public int Taker; // the player the take flies to; 0 = expired
    internal PetView? PetPicker; // the first of our pets that asked for it: a take that is ours flies to that pet, not to the player (T-20261216115107)
    internal double PetAskMs; // the shared clock (_timeMs) when PetPicker asked: the mark holds for PetPickup.AskWindowMs (200 ms), not the 40 ms pickup interval (MushTownGame.PetAskLive)
    public int OwnerId = -1; // the killer whose pet may take it (0 = local play); -1 = a player's drop
    public string Tab = ""; // bag the item returns to
    public CashPiece? CashPiece; // the local player's own dropped CASH piece; network drops have no per-piece state
    public EquipPiece? Piece; // a piece dropped from this game's own bag (local play): the pick-up puts the same piece back, stars and all. Uid 0 = it came over the wire (the taker gives it a Uid). Null = a fresh one is made (monster drops, a piece that was never enhanced)
    public int Kind;
    public int Id;
    public int Count;
    public long Amount;

    public override void Update(float dt)
    {
        SpawnMs += dt * 1000f;
        if (State == DropState.Falling)
        {
            float t = Math.Min(1f, SpawnMs / FallMs);
            Rotation = t * MathF.PI * 4f; // two turns while it falls
            if (t >= 1f)
            {
                State = DropState.Resting;
                SpawnMs = 0;
                Rotation = 0;
            }
        }
        else if (State == DropState.Resting)
        {
            Rotation = 0;
        }
        else if (SpawnMs >= TakeMs)
        {
            Owner.Dead = true;
        }
    }

    // The drops that finished their take animation: the tree skipped them
    // already, so this only drops the view and the dict entry.
    public static void CollectDead(Dictionary<int, DropArt> drops, GameObject world)
    {
        List<int>? gone = null;
        foreach (var (uid, d) in drops)
            if (d.Owner.Dead) (gone ??= new()).Add(uid);
        if (gone == null) return;
        foreach (int uid in gone)
        {
            world.RemoveChild(drops[uid].Owner);
            drops.Remove(uid);
        }
    }
}
