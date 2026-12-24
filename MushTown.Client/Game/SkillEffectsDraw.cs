using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The draws of the effect pools: every effect in flight (the balls first, their explosion covers them), Flame Haze's bursts, the mist of the ground zones,
// the summons, and Rope Lift's hook and chain over the other skill effects. The game calls them at the same points and in the same order as before. The aura of a
// toggle is not a pool (it is the Fighter's state): it stays in the game, between the effects and the ropes, and reads DrawFxFrame here for its layers.
internal sealed partial class SkillEffects
{
    // WZ art uses its origin, bare frames stay centered, and both flip like avatars (raw art faces left). Cast effects, hit sparks and landing specials sit
    // where they spawned; a ball follows its projectile. drawAuras runs between the effects and the ropes, where the auras always went.
    internal void DrawFx(SpriteBatch sb, CameraComp camera, bool noFx, Action drawAuras, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
    {
        if (noFx) return; // --nofx: the body alone
        DrawFxList(sb, camera, _balls, localX, localY, peerAt); // the balls first: the explosion sparks cover them
        DrawFxList(sb, camera, _fx, localX, localY, peerAt);
        drawAuras();
        DrawRopes(sb, camera); // the hook and chain hang over the other skill effects
    }

    private void DrawFxList(SpriteBatch sb, CameraComp camera, IReadOnlyList<SkillFx> list, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
    {
        foreach (var f in list)
        {
            if (f.Behind || f.WaitMs > 0 || f.Flight is { Visible: false }) continue; // behind: drawn by its actor; not up yet; the body action has not reached its attack frame
            var (x, y) = FxAnchor(f, localX, localY, peerAt);
            DrawFxFrame(sb, camera, f.Frames[f.Frame], f.Origins?[f.Frame], x, y, f.FacingRight, f.Actor);
        }
    }

    // The effect layers of one actor that sit behind its avatar (the same slot as the slow fall's bubble).
    internal void DrawBehindFx(int actor, SpriteBatch sb, CameraComp camera, bool noFx, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
    {
        if (noFx) return;
        foreach (var f in _fx)
            if (f.Behind && f.WaitMs <= 0 && f.Actor == actor)
            {
                var (x, y) = FxAnchor(f, localX, localY, peerAt);
                DrawFxFrame(sb, camera, f.Frames[f.Frame], f.Origins?[f.Frame], x, y, f.FacingRight, f.Actor);
            }
    }

    // Where an effect is drawn: a buff's cast layer follows its actor's feet every draw (the buff moves with the character); every other effect stays at the anchor it was spawned with.
    private static (float X, float Y) FxAnchor(SkillFx f, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
        => FxAnchorAt(f.Follow, f.Actor, f.X, f.Y, localX, localY, peerAt);

    // The anchor rule of FxAnchor, as a pure function: a follower takes its actor's feet (the local one, or that peer's position); a non-follower, or a follower whose actor has no position yet, stays at its spawn anchor.
    internal static (float X, float Y) FxAnchorAt(bool follow, int actor, float x, float y, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
    {
        if (!follow) return (x, y);
        if (actor == SkillFx.LocalActor) return (localX, localY);
        return peerAt(actor) ?? (x, y);
    }

    // Only the alpha takes the opacity the player set for the actor's effects: 100% draws as ever, 0% draws nothing. Every effect picture of a skill is tinted here.
    internal Color Tint(float alpha, int actor)
    {
        var tint = Color.White * alpha;
        tint.A = (byte)MathF.Round(tint.A * Opacity(actor));
        return tint;
    }

    // One frame of an effect of `actor`: its WZ origin on the anchor (x, y in the world), or centered when it has none. alpha fades a burst out.
    internal void DrawFxFrame(SpriteBatch sb, CameraComp camera, string frame, int[]? origin, float x, float y, bool facingRight, int actor, float alpha = 1f)
    {
        var tex = _textures[frame];
        var ox = origin == null ? tex.Width / 2f : origin[0];
        if (facingRight) ox = tex.Width - ox;
        var o = new Vector2(ox, origin == null ? tex.Height / 2f : origin[1]);
        sb.Draw(tex, new Vector2(x - camera.X, y - camera.Y), null, Tint(alpha, actor),
            0f, o, 1f, facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // Flame Haze's fire bursts: each burst plays its group's frames by their WZ delays, then holds its last frame while fading. Drawn with the balls and
    // effects, over the mobs it falls on.
    internal void DrawHaze(SpriteBatch sb, CameraComp camera, bool noFx)
    {
        if (noFx) return; // --nofx: the body alone (the stunned mob is visible under the fire)
        foreach (var h in _haze)
            foreach (var b in h.Bursts)
            {
                var art = h.GroupArt(b.Group);
                int playMs = 0;
                foreach (int d in art.Delays) playMs += d;
                int frame;
                float alpha;
                if (b.AgeMs < playMs) { frame = FrameAt(art, b.AgeMs); alpha = 1f; }
                else { frame = art.Frames.Count - 1; alpha = 1f - (b.AgeMs - playMs) / FlameHazeFx.FadeMs; }
                DrawFxFrame(sb, camera, art.Frames[frame], art.Origins[frame], b.X, b.Y, false, h.Actor, alpha);
            }
    }

    // The frame of an art at a time (its own delays), clamped to the last frame.
    internal static int FrameAt(WzArt art, float ms)
    {
        float t = ms;
        for (int i = 0; i < art.Frames.Count; i++)
        {
            if (t < art.Delays[i]) return i;
            t -= art.Delays[i];
        }
        return art.Frames.Count - 1;
    }

    // The tiles of every zone that has started: each element is a looping WZ frame on its WZ origin (see GroundZoneFx).
    internal void DrawZones(SpriteBatch sb, CameraComp camera, bool noFx)
    {
        if (noFx) return; // --nofx: the body alone (Flame Haze's mist zone is its skill effect too)
        foreach (var z in _zones)
        {
            if (!z.Started) continue;
            for (int i = 0; i < z.Count; i++)
            {
                if (!z.Shown[i]) continue;
                var o = z.Arts[i]!.Origins[z.Frame[i]];
                sb.Draw(_textures[z.Arts[i]!.Frames[z.Frame[i]]], new Vector2(MathF.Round(z.X[i] - camera.X), MathF.Round(z.Y[i] - camera.Y)), null, Tint(z.Opacity, z.Actor), 0, new Vector2(o[0], o[1]), 1, SpriteEffects.None, 0);
            }
        }
    }

    // One summon: the frame of its list that plays, on its WZ origin at the feet (mirrored when it faces right).
    internal void DrawSummon(SpriteBatch sb, CameraComp camera, SummonFx s)
    {
        if (!s.Started) return;
        DrawFxFrame(sb, camera, s.Now.Frames[s.Frame], s.Now.Origins[s.Frame], MathF.Round(s.X), MathF.Round(s.Y), s.FacingRight, s.Attacker);
    }

    // The hook and chain of every cast on this map, over the other skill effects (under the mobs' skill effects, the drops and the names): the hook (ball0, its WZ origin on the hook's place), the one-link pictures (ball1) from under
    // the hook's own chain down to the hand, and the three-link tail (ball2) at the hand. No flip and no turn (the art is not mirrored: it hangs straight).
    private void DrawRopes(SpriteBatch sb, CameraComp camera)
    {
        if (_ropes.Count == 0) return;
        var wz = _wzSkills[WzSkillData.RopeLift];
        var hook = wz.Art["ball0"];
        var link = wz.Art["ball1"];
        var tail = wz.Art["ball2"];
        foreach (var r in _ropes)
        {
            var at = RopeLiftRules.At(r.StartY, r.TargetY, r.AgeMs);
            int h = FrameAt(hook, r.AgeMs);
            DrawFxFrame(sb, camera, hook.Frames[h], hook.Origins[h], r.X, at.HookY, false, r.Actor);
            var (links, tailTop) = RopeLiftRules.Chain(at.HookY + RopeLiftRules.HookChain, at.FeetY - RopeLiftRules.HandDy);
            foreach (int top in links) DrawFxFrame(sb, camera, link.Frames[0], link.Origins[0], r.X, top + link.Origins[0][1], false, r.Actor);
            if (tailTop is { } t) DrawFxFrame(sb, camera, tail.Frames[0], tail.Origins[0], r.X, t + tail.Origins[0][1], false, r.Actor);
        }
    }
}
