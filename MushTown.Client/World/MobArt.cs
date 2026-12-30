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
    public float ToX; // the place the last Move told (X and Y are where it is drawn: MoveTo)
    public float ToY;
    private float _glideMs; // ms it still takes to get there
    public bool FacingRight; // AI poses face along (raw art faces left)
    public int StillMoves; // how many Moves in a row came with no change of place (GameMobs.ApplyMove)
    public bool Bound; // bound (Erda Nova's Bind): the action stays on hit1 frame 0 and does not advance (SetBound)
    public float BoundMs; // how long the bind has run: it frames the bind aura (the mob's own action is frozen)
    public long Hp;
    public long MaxHp;
    public float PowerLeftMs; // ms it still does more body damage (MobPowerEvent): the icon over it
    public int ChainLayers; // the layers of Poison Chain's poison on it (0: none): the mark over its head says x<layers> (ChainPoisonEvent)
    public float HitBlendMs; // remaining WZ HitBlendEffect time (ms)
    public float HitBlendElapsedMs; // time since the last hit flash started
    public float FadeAlpha = 1f; // spawn fade-in multiplier (1 = solid)
    public bool FadeIn; // while true, Update advances FadeAlpha to 1 over FadeInDurationMs
    public float FadeElapsedMs;
    public const float FadeInDurationMs = 1000f; // every mob's spawn fade (user decision 2026-12-21, T-20261221230603; the boss server waits the same 1 s)
    public bool HitBlendOn => HitBlendMs > 0f && Data.Spine?.HitBlend is { DelayMs: > 0 } hit
        && HitBlendElapsedMs % hit.DelayMs < hit.DelayMs / 2f;
    public string Action { get; private set; } = ""; // stand, move, hit1, die1 (Spine: the WZ action name)
    public List<MobFrame> Frames { get; private set; } = null!; // the normal path's frames of the current action
    public int Frame;
    public float Timer;
    internal BossSpineAnimator? Spine; // null for the normal frame path
    internal BossSpineRig? EffectRig; // one WZ spine_effect sub rig, null when not playing
    internal BossSpineAnimator? Effect;
    internal string? EffectName;
    // The spine_effect players that run side by side, each at its own place in the world (the statues of the Zakum explosion), and the places still free in it.
    internal readonly List<(BossSpineRig Rig, BossSpineAnimator Animator, float X, float Y)> Statues = new();
    internal readonly Queue<int> StatueSlots = new();
    public string SpinePage { get; private set; } = ""; // "" = main atlas page, otherwise a phaseAtlas key
    public float BodyWidth; // the idle frame's width (filled on the first draw), or the Spine rig's width
    public float HeightFallback; // setup-pose top over the feet, only when the exported Spine.Height is 0 (T-20261222101454)
    private HashSet<string>? _spineLogged;

    // The idle is stand whenever the mob has that action (a single stand picture
    // stands still), and move only when it has no stand at all.
    public string Idle => Data.Idle;
    public float BodyHeight => HeightFallback > 0 ? HeightFallback : Data.BodyHeight;

    // The box of the picture it shows now (MobBox; the server's MobPose keeps the same for the hits), whether its data has boxes at all, and whether the art is mirrored.
    // The dug down Zakum body has none: nothing picks it (the server's BossFight.BodyGone). Nor has a finished death, which shows no frame while it waits to be dropped.
    public bool HasBoxes => MobBox.HasBoxes(Data, Spine?.Data);
    public float[]? Box => Spine == null ? Frame < Frames.Count ? MobBox.Of(Frames[Frame]) : null : Action == "attack9" && Spine.Ended ? null : Spine.BoundingBox();
    public bool BoxMirrored => FacingRight && Data.Spine?.NoFlip != true;
    // The frame round that box, in map px (null: this frame or pose has none).
    public (float Left, float Top, float Right, float Bottom)? Bounds => Box is { } box ? MobBox.Bounds(box, X, Y, BoxMirrored) : null;
    // The box things aim at and burst on: this moment's, without one the last hit's (the hit that kills an arm comes before what it sets off, and die1 has no box); not under the feet
    // (MobBox.AboveFeet, as the server's Mob.AimBounds).
    public (float Left, float Top, float Right, float Bottom)? AimBounds => (Bounds ?? HitBounds) is { } b ? MobBox.AboveFeet(b, Y) : null;
    // Where things aim at it: the middle of that box (as the server's Mob.Aim does while there is one), never having one the middle of its body.
    public (float X, float Y) Aim => AimBounds is { } b ? ((b.Left + b.Right) / 2, (b.Top + b.Bottom) / 2) : (X, Y - BodyHeight / 2f);

    // The frame round the box the last hit met, from the feet, as the art faces left. The flinch, death or attack that follows a hit has another box or none.
    private (float Left, float Top, float Right, float Bottom)? _hitBox;

    // Keeps the box of this moment as the one the last hit met; without one now, the kept one stays.
    internal void KeepHitBox()
    {
        if (Box is { } box) _hitBox = MobBox.Bounds(box, 0, 0, false);
    }

    // The kept box where the mob stands now (null: no hit has met a box). A Spine mob's damage numbers and spark go by it.
    public (float Left, float Top, float Right, float Bottom)? HitBounds =>
        _hitBox is not { } b ? null : BoxMirrored ? (X - b.Right, Y + b.Top, X - b.Left, Y + b.Bottom) : (X + b.Left, Y + b.Top, X + b.Right, Y + b.Bottom);

    // Pink Bean statues share one origin but have separate boxes and local HP bars. Other non-Gage summons keep the feet anchor.
    public (float Left, float Top, float Right, float Bottom)? ScreenBox =>
        Spine != null || ((Data.Gage || PinkBeanData.StatueIds.Contains(Data.MobId)) && HasBoxes) ? Bounds ?? HitBounds : null;

    // The point over its head for the HP bar, the DoT icons and the marks: the top middle of that box, without one the top of its body over the feet.
    public (float X, float Y) Head => ScreenBox is { } b ? ((b.Left + b.Right) / 2, b.Top) : (X, Y - BodyHeight);

    // One action at a time: the tick and the draw read the same list.
    public void SetAction(string action)
    {
        if (Spine != null)
        {
            SetSpineAction(action);
            return;
        }
        Action = action;
        Frames = FramesOf(action);
        Frame = 0;
        Timer = 0;
    }

    internal void InitSpine(BossSpineAnimator animator)
    {
        Spine = animator;
        if (Data.Spine?.HitBlend is { MissingSlots.Count: > 0 } hit)
            Console.WriteLine($"mob {Mob}: HitBlendEffect missing slots [{string.Join(", ", hit.MissingSlots)}]");
        BodyWidth = Data.Spine!.Width;
        // Generic anchor fallback (T-20261222101454): a Spine mob whose exported
        // skeleton height is 0 (the seven Zakum arms) would pin its HP bar, marks
        // and damage numbers to its feet; the rig's setup-pose top stands in.
        // Inferred — see BossSpineRig.SetupTopY. A mob with a real exported height
        // (the body's 401) keeps it untouched.
        if (Data.Spine.Height <= 0) HeightFallback = BossSpineRig.SetupTopY(animator.Data);
        SetAction(Idle);
    }

    internal void SetSpinePage(string look)
    {
        if (Data.Spine == null || !Data.Spine.Looks.Contains(look))
            throw new InvalidDataException($"mob {Mob} has no Spine look '{look}'");
        SpinePage = look;
    }

    internal void SetSpineSlot(string slot, bool visible)
    {
        if (Spine == null) throw new InvalidDataException($"mob {Mob} is not a Spine mob");
        Spine.SetSlotVisible(slot, visible);
    }

    // Start the WZ HitBlendEffect. A hit restarts it; the rig draw calls the
    // white overlay. WZ gives only loopCount and delay: the first flash is
    // immediate, each loop lasts DelayMs, and the bright half is DelayMs / 2.
    // These timings are inferred, not documented by WZ.
    public void TriggerHitBlend()
    {
        var hit = Data.Spine?.HitBlend;
        HitBlendMs = hit == null ? 0f : Math.Max(0, hit.LoopCount * hit.DelayMs);
        HitBlendElapsedMs = 0f;
    }

    private void SetSpineAction(string action)
    {
        var map = Data.Spine!.Actions;
        if (!map.TryGetValue(action, out var animation))
        {
            if (action == "hit1")
            {
                LogMissingSpine(action, $"keeps {Action}");
                return;
            }
            if (action == "move")
            {
                LogMissingSpine(action, $"uses {Idle}");
                Action = "move"; // ApplyMove asks for move every tick: keep the name so the Idle does not restart
                Spine!.PlayAnimation(map[Idle], true);
                return;
            }
            LogMissingSpine(action, $"uses {Idle}");
            action = Idle;
            animation = map[Idle];
        }
        Action = action;
        Spine!.PlayAnimation(animation, action is "stand" or "move" or "holdStand");
    }

    private void LogMissingSpine(string action, string result)
    {
        _spineLogged ??= new HashSet<string>();
        if (_spineLogged.Add(action))
            Console.WriteLine($"spineboss mob {Mob}: no action '{action}', {result}");
    }

    // The requested action's frames. A flying mob has no move action: it moves in its
    // fly frames (the Pachu 8800116 idles on "stand"). Else the Spine path's fallback
    // (SetSpineAction): a mob without the action plays its idle instead of throwing —
    // a Move or a bind on such a mob must not crash the game (T-20261222100913, the
    // statue-wander crash). The idle itself resolves to an action the mob has
    // (stand/move/fly by Data.Idle, else its first action).
    private List<MobFrame> FramesOf(string action)
    {
        var frames = Data.Actions.FirstOrDefault(a => a.Name == action)?.Frames;
        if (frames != null) return frames;
        if (action == "move" && Data.Flies) return Data.Actions.First(a => a.Name == "fly").Frames;
        frames = Data.Actions.FirstOrDefault(a => a.Name == Idle)?.Frames;
        if (frames != null) return frames;
        return Data.Actions.FirstOrDefault()?.Frames
            ?? throw new InvalidDataException($"mob {Mob} has no actions at all");
    }

    // Bound: the mob freezes on the first frame of its hit action (the one picture these mobs have, 300 ms); free again: the idle.
    // A dead mob keeps its death: the game calls SetBound(false) before it plays die1 (GameMobs.ApplyHit).
    public void SetBound(bool bound)
    {
        if (Bound == bound) return;
        Bound = bound;
        BoundMs = 0;
        if (Owner.Dead || PapulatusData.IsAlarmPose(Mob, Action)) return;
        if (Spine != null) // freeze and resume the current animation
        {
            if (bound && Action is "skill1" or "skill3") // a bound arm gives up its slam or clap (user 2026-12-23): the warning and the hands go at once, the arm is back at its idle and freezes there
            {
                DropEffect();
                SetAction(Idle);
            }
            return;
        }
        SetAction(bound ? "hit1" : Idle);
    }

    // The spine_effect goes at once (a destroyed or bound arm: its slam's or clap's warning and hands vanish).
    public void DropEffect()
    {
        Statues.Clear();
        StatueSlots.Clear();
        Effect = null;
        EffectRig = null;
        EffectName = null;
    }

    // Goes to a Move's place at an even pace over ms: the host's server steps the mobs only 10 times a second, so a place taken at once would be a jump every
    // 100 ms. 0 = at once (the local world steps every frame).
    public void MoveTo(float x, float y, float ms)
    {
        (ToX, ToY, _glideMs) = (x, y, ms);
        if (ms <= 0) (X, Y) = (x, y);
    }

    // Every frame carries its own delay from the WZ (the exporter reads
    // Mob/<id>.img/<action>/<n>/delay). The last frame loops: a flinch goes back
    // to the idle, the idles start over. Only the death ends the life: Frame
    // lands on Frames.Count there, so a corpse must not be ticked or drawn
    // again — CollectDead drops it first. A long tick (a lag spike) walks
    // several frames, or the 50 ms frames would play too slow.
    public override void Update(float dt)
    {
        if (PowerLeftMs > 0f) PowerLeftMs -= dt * 1000f;
        if (_glideMs > 0f)
        {
            float share = Math.Min(1f, dt * 1000f / _glideMs);
            X += (ToX - X) * share;
            Y += (ToY - Y) * share;
            _glideMs -= dt * 1000f;
        }
        if (FadeIn)
        {
            FadeElapsedMs += dt * 1000f;
            FadeAlpha = Math.Min(1f, FadeElapsedMs / FadeInDurationMs);
            if (FadeAlpha >= 1f) FadeIn = false;
        }
        if (HitBlendMs > 0f)
        {
            HitBlendElapsedMs += dt * 1000f;
            HitBlendMs = Math.Max(0f, HitBlendMs - dt * 1000f);
        }
        foreach (var statue in Statues) statue.Animator.Update(dt);
        Statues.RemoveAll(s => s.Animator.Ended);
        if (Effect != null)
        {
            Effect.Update(dt);
            if (Effect.Ended)
            {
                Effect = null;
                EffectRig = null;
                EffectName = null;
            }
        }
        if (Bound)
        {
            BoundMs += dt * 1000f;
            if (!MobPose.RunsOnWhileBound(Action) && !PapulatusData.IsAlarmPose(Mob, Action)) return; // the bound mob stays on hit1 frame 0; only its aura loops on
        }
        if (Spine != null)
        {
            Spine.Update(dt);
            if (!Spine.Ended) return;
            if (Action is "die1" or "dieF") { Owner.Dead = true; return; }
            // The Zakum body has jumped up, or dug down (T-20261222220533): the animation ends with nothing to see, and it stays so until it is told to land or come out.
            // A Zakum arm that has reached out stays there until it is told to hold or to come back (T-20261222220539).
            if (MobPose.StaysAtEnd(Spine.AnimationName)) return;
            if (Action != Idle) SetAction(Idle);
            return;
        }
        Timer += dt * 1000f;
        while (Timer >= Frames[Frame].Delay)
        {
            Timer -= Frames[Frame].Delay;
            if (++Frame < Frames.Count) continue;
            if (Action is "die1" or "dieF") { Owner.Dead = true; return; }
            if (PapulatusData.IsAlarmCast(Mob, Action))
            {
                Frame = PapulatusData.AlarmRepeatFrame; // the server ends the cast with skill4/6
                continue;
            }
            // Von Bon floating shield (skillAfter1) / 5s dizzy (skillFail, WZ repeatFrameTime=5000)
            // and Vellum deep breath beam (attack10, WZ repeatFrameTime=4210) loop until server switches back.
            if (!LoopsAction(Mob, Action) && (Action is "hit1" or "transform" or "regen" or "wakeup" || Action.StartsWith("attack", StringComparison.Ordinal) || Action.StartsWith("skill", StringComparison.Ordinal))) { Action = Idle; Frames = FramesOf(Idle); } // a flinch, transform, regen, wakeup, or one-shot attack returns to idle
            Frame = 0;
        }
    }

    internal static bool LoopsAction(int mob, string action) =>
        (mob == CraData.VonBonBossMob && action is "skillAfter1" or "skillFail")
        || (mob == CraData.VellumBossMob && action == "attack10");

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

    // One mob leaves without dying (T-20261222110325: Zakum stage 3 clears its arms, a regen
    // takes its petrified mob away, the body's death clears the statues): the same single-mob
    // removal as CollectDead, right now and with no death anim. A uid the view never saw is a
    // no-op, and only the mob entry goes — a drop sharing the uid is a different counter's business.
    public static void RemoveView(Dictionary<int, MobArt> mobs, GameObject world, Dictionary<int, int> marks, Dictionary<int, List<int>> dots, int uid)
    {
        if (!mobs.TryGetValue(uid, out var m)) return;
        world.RemoveChild(m.Owner);
        mobs.Remove(uid);
        marks.Remove(uid);
        dots.Remove(uid);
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

// A picture that plays once at a place in the world, then goes: what one mob action shows on the ground (AreaWarningEvent, T-20261222220533), and the
// Zakum explosion's hit on the character. Its frames play each for its own delay.
public sealed class AreaWarningArt : Component
{
    public List<MobFrame> Frames = null!;
    public float X;
    public float Y;
    public Func<(float X, float Y)>? Follow; // a picture that goes with something (the explosion's hit on a character): its place, asked at every draw; X and Y are not used then
    public (float X, float Y) Place => Follow?.Invoke() ?? (X, Y);
    public int Frame;
    public float Timer; // ms into the current frame
    public int Uid; // the mob whose attack put it on the ground (0: not one)
    public bool ClearsOnBind; // a bind of that mob takes it away
    public string? Notice; // the words the attack shows with it
    public bool FadesOut; // every frame goes from solid to nothing over its delay (WZ a0 255, a1 0: a summon's hit)
    public bool FadesLast; // only the last frame does (the Boogie's power-up)
    public bool FacingRight; // mirrored horizontally around X when true (Gollux hand effects)
    public float WaitMs; // optional WZ effectAfter delay before frame 0 shows
    public float RotateFromDeg; // type-7 attack effect (T-20261230002333): the frame's origin turns from this angle ...
    public float RotateToDeg; // ... to this one, over the whole play (0 + 0: no turn)

    // The turn at this moment: the angle at the elapsed time of the play, 0 outside a type-7 attack.
    public float AngleDeg()
    {
        if (RotateFromDeg == 0f && RotateToDeg == 0f) return 0f;
        float total = 0f, before = 0f;
        for (int i = 0; i < Frames.Count; i++)
        {
            total += Frames[i].Delay;
            if (i < Frame) before += Frames[i].Delay;
        }
        float t = total <= 0f ? 0f : Math.Clamp((before + Timer) / total, 0f, 1f);
        return RotateFromDeg + (RotateToDeg - RotateFromDeg) * t;
    }

    // The origin a frame is drawn around: its WZ origin, mirrored around the picture when the picture faces right (MonoGame's flip
    // turns the texture only, not the anchor). The type-7 turn uses it so the frame turns around its WZ origin on both sides.
    public (float X, float Y) DrawOrigin(MobFrame frame, int width) =>
        (FacingRight ? width - frame.OriginX : frame.OriginX, frame.OriginY);

    public override void Update(float dt)
    {
        if (WaitMs > 0f)
        {
            WaitMs -= dt * 1000f;
            if (WaitMs > 0f) return;
            Timer = -WaitMs;
            WaitMs = 0f;
        }
        else
        {
            Timer += dt * 1000f;
        }
        while (Timer >= Frames[Frame].Delay)
        {
            Timer -= Frames[Frame].Delay;
            if (Frame == Frames.Count - 1) { Owner.Dead = true; return; }
            Frame++;
        }
    }
}

// The local Eye shadow (T-20261221230603): the offering the altar judge ate
// still lies on the ground 1 s, fading out, before the body fades in (the ask:
// the drop itself fades, not vanishes at once). Local only: in no drop dict,
// nobody can pick it up, and a refused ordinary drop replaces it.
public sealed class SacrificeShadow : Component
{
    public const float FadeMs = 1000f; // the offering's ground fade (user decision 2026-12-21)
    public int ItemId;
    public float X;
    public float Y;
    public float ElapsedMs;
    public float Alpha => Math.Max(0f, 1f - ElapsedMs / FadeMs);

    public override void Update(float dt)
    {
        ElapsedMs += dt * 1000f;
        if (ElapsedMs >= FadeMs) Owner.Dead = true;
    }
}

// One Eye of Fire on its way down (T-20261222100913): a deliberate bag drop that looks
// like an altar sacrifice first plays the normal drop throw (the Falling pop from the
// feet to the ground below, FallMs like every drop); only on landing does the altar
// flow start — the judge eats it and the shadow fades, or it lands as an ordinary drop.
// Local only: in no drop dict, nobody can pick it up during the flight.
public sealed class EyeThrow : Component
{
    public string Tab = "";
    public int ItemId;
    public int Count;
    public float FromX, FromY; // the feet it popped from
    public float X, Y; // where it lands (the ground below the feet, clamped to the VR)
    public float ElapsedMs;
    public bool Landed => ElapsedMs >= DropArt.FallMs;

    public override void Update(float dt) => ElapsedMs += dt * 1000f;
}
