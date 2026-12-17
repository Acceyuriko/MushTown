using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// The skill effects: the cast effects, the landing specials, the effect layers of an actor, Flame Haze's bursts and Meteor Shower's meteors, and the draws of them.
public partial class MushTownGame
{
    // Plays the frames of one WZ art (hit, ball, special) with the origins and delays the WZ gives it.
    private static List<string> ArtFrames(WzSkillData wz, string art) =>
        art switch { "ball" => wz.BallFrames, "special" => wz.SpecialFrames, "pre" or "start" => wz.Art[art].Frames, _ => wz.HitFrames };

    private static void UseArt(SkillFx fx, WzSkillData wz, string art)
    {
        fx.Frames = ArtFrames(wz, art);
        fx.Origins = wz.Art[art].Origins;
        fx.Delays = wz.Art[art].Delays;
    }

    // The landing special of every ball that arrived this step: one explosion at the end point (also when
    // nothing was there). The damage numbers come from the judge in the same step or later, never before.
    // Only call this outside the tree step (it adds nodes).
    private void SpawnImpacts()
    {
        foreach (var b in _balls)
        {
            if (!b.Flight!.Arrived) continue;
            if (ClientSkills.Default.For(b.Skill).Landed(this, b.Flight.ToX, b.Flight.ToY)) continue; // the skill shows its own landing (Flame Haze's bursts)
            var spark = TakeFx();
            UseArt(spark, _wzSkills[b.Skill], "special");
            spark.X = b.Flight.ToX; spark.Y = b.Flight.ToY; spark.FacingRight = true;
        }
    }

    // Skill effects: WZ art uses its origin, bare frames stay centered, and both flip like avatars (raw art faces
    // left). Cast effects, hit sparks and landing specials sit where they spawned; a ball follows its projectile.
    private void DrawFx()
    {
        if (_shot.NoFx) return; // --nofx: the body alone
        DrawFxList(_balls); // the balls first: the explosion sparks cover them
        DrawFxList(_fx);
        DrawAuras();
        DrawRopes(); // the hook and chain hang in front of everything
    }

    // The aura of every toggle skill that is on (Inferno Aura, Mana Overload), on the character's feet: its start art plays once, then its repeat art loops; a toggle whose aura is a bare loop (Mana Overload, no start art) repeats from its first picture. A loop waits its WZ lead-in (LeadMs) at the start of every cycle first. The second layer plays with the first.
    // A layer with WZ z below 0 (Mana Overload's wings, z -2) is drawn behind the avatar (DrawAuraBehind); the rest here, in front. A dead character shows none.
    // Only his own screen has it: the others are not told that the toggle is on (the pulses reach them as casts).
    private void DrawAuras() => DrawAuraLayers(behind: false);

    // The aura layers with WZ z below 0 (behind the avatar): drawn by the avatar's own draw step, before its body.
    private void DrawAuraBehind() => DrawAuraLayers(behind: true);

    private void DrawAuraLayers(bool behind)
    {
        if (_shot.NoFx || _combat.Death.Dead) return;
        foreach (var (id, clock) in _combat.Fighter.Toggles)
        {
            var wz = _wzSkills[id];
            foreach (string layer in new[] { "", "0" })
            {
                if (!wz.Art.TryGetValue("repeat" + layer, out var loop)) continue; // a toggle with no aura (or no second layer)
                wz.Art.TryGetValue("start" + layer, out var start);
                var (art, frame) = AuraFrame(start, loop, clock.AgeMs);
                if (frame < 0) continue; // the loop's WZ lead-in: the start of the cycle draws nothing
                if ((art.Z < 0) != behind) continue; // WZ z: below 0 is behind the avatar (Mana Overload's wings)
                DrawFxFrame(art.Frames[frame], art.Origins[frame], _mover.X, _mover.Y, _mover.FacingRight);
            }
        }
    }

    // The art and frame an aura shows at its age: its start art once, then its repeat art looping; an aura with no start art (Mana Overload) repeats from its first picture.
    // A loop waits out its art's WZ lead-in first (WzArt.LeadMs, the blank frames before the first picture) every cycle, so the cycle is LeadMs + the sum of the frame
    // delays and its first LeadMs draws nothing (frame -1); Inferno Aura's lead is 0, so it is unchanged.
    internal static (WzArt Art, int Frame) AuraFrame(WzArt? start, WzArt loop, float ageMs)
    {
        float lead = loop.LeadMs;
        float loopMs = lead + loop.Delays.Sum();
        if (start == null)
        {
            float phase = ageMs % loopMs;
            return (loop, phase < lead ? -1 : FrameAt(loop, phase - lead));
        }
        if (ageMs < start.Delays.Sum()) return (start, FrameAt(start, ageMs));
        float p = (ageMs - start.Delays.Sum()) % loopMs;
        return (loop, p < lead ? -1 : FrameAt(loop, p - lead));
    }

    // A toggle skill's aura goes out (the key, or the MP ran out): its end art plays once on the character's feet, both layers.
    private void SpawnAuraEnd(WzSkillData wz)
    {
        if (!wz.Art.ContainsKey("end")) return; // a toggle with no aura (Mana Overload)
        foreach (string layer in new[] { "end", "end0" })
        {
            var art = wz.Art[layer];
            var fx = TakeFx();
            fx.Frames = art.Frames;
            fx.Origins = art.Origins;
            fx.Delays = art.Delays;
            fx.X = _mover.X; fx.Y = _mover.Y; fx.FacingRight = _mover.FacingRight;
        }
    }

    // The effect layers of one actor that sit behind its avatar (the same slot as the slow fall's bubble).
    private void DrawBehindFx(int actor)
    {
        if (_shot.NoFx) return;
        foreach (var f in _fx)
            if (f.Behind && f.WaitMs <= 0 && f.Actor == actor)
            {
                var (x, y) = FxAnchor(f);
                DrawFxFrame(f.Frames[f.Frame], f.Origins?[f.Frame], x, y, f.FacingRight);
            }
    }

    private void DrawFxList(List<SkillFx> list)
    {
        foreach (var f in list)
        {
            if (f.Behind || f.WaitMs > 0 || f.Flight is { Visible: false }) continue; // behind: drawn by its actor; not up yet; the body action has not reached its attack frame
            var (x, y) = FxAnchor(f);
            DrawFxFrame(f.Frames[f.Frame], f.Origins?[f.Frame], x, y, f.FacingRight);
        }
    }

    // Where an effect is drawn: a buff's cast layer follows its actor's feet every draw (the buff moves with the character); every other effect stays at the anchor it was spawned with.
    private (float X, float Y) FxAnchor(SkillFx f)
        => FxAnchorAt(f.Follow, f.Actor, f.X, f.Y, _mover.X, _mover.Y,
            id => _remotes.TryGetValue(id, out var peer) ? (peer.X, peer.Y) : null);

    // The anchor rule of FxAnchor, as a pure function: a follower takes its actor's feet (the local one, or that peer's position); a non-follower, or a follower whose actor has no position yet, stays at its spawn anchor.
    internal static (float X, float Y) FxAnchorAt(bool follow, int actor, float x, float y, float localX, float localY, Func<int, (float X, float Y)?> peerAt)
    {
        if (!follow) return (x, y);
        if (actor == SkillFx.LocalActor) return (localX, localY);
        return peerAt(actor) ?? (x, y);
    }

    // One frame of an effect: its WZ origin on the anchor (x, y in the world), or centered when it has none. alpha fades a burst out.
    private void DrawFxFrame(string frame, int[]? origin, float x, float y, bool facingRight, float alpha = 1f)
    {
        var tex = _textures[frame];
        var ox = origin == null ? tex.Width / 2f : origin[0];
        if (facingRight) ox = tex.Width - ox;
        var o = new Vector2(ox, origin == null ? tex.Height / 2f : origin[1]);
        _spriteBatch.Draw(tex, new Vector2(x - _camera.X, y - _camera.Y), null, Color.White * alpha,
            0f, o, 1f, facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // Flame Haze's fire bursts: each burst plays its group's frames by their WZ delays, then holds its last frame while fading. Drawn with the balls and
    // effects, over the mobs it falls on.
    private void DrawHaze()
    {
        if (_shot.NoFx) return; // --nofx: the body alone (the stunned mob is visible under the fire)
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
                DrawFxFrame(art.Frames[frame], art.Origins[frame], b.X, b.Y, false, alpha);
            }
    }

    // The frame of an art at a time (its own delays), clamped to the last frame.
    private static int FrameAt(WzArt art, float ms)
    {
        float t = ms;
        for (int i = 0; i < art.Frames.Count; i++)
        {
            if (t < art.Delays[i]) return i;
            t -= art.Delays[i];
        }
        return art.Frames.Count - 1;
    }

    // The slow fall's bubble (WZ 2001012 specialAffected, three lists that play together, z -1): drawn behind the actor,
    // before its avatar, with the WZ origin on the feet. It loops while the actor floats.
    private void DrawFloatBubble(FloatBubble b, float feetX, float feetY, bool facingRight)
    {
        if (!b.Active) return;
        foreach (var art in FloatWz.FloatArt("specialAffected"))
        {
            int i = Idle.At(art.Delays, b.Ms);
            DrawFxFrame(art.Frames[i], art.Origins[i], feetX, feetY, facingRight);
        }
    }

    // The end of a slow fall (WZ 2001012 special, three lists that play together) where the actor is, once. It is drawn in
    // front of the avatar like every cast effect: in WZ every special frame has z 0 and the lists have no z of their own,
    // while specialAffected lists have z -1 (behind), which DrawFloatBubble follows. Only call this outside the tree step
    // (it adds nodes).
    private void SpawnFloatEnd(float x, float y, bool facingRight)
    {
        foreach (var art in FloatWz.FloatArt("special"))
        {
            var fx = TakeFx();
            fx.Frames = art.Frames;
            fx.Origins = art.Origins;
            fx.Delays = art.Delays;
            fx.X = x; fx.Y = y; fx.FacingRight = facingRight;
        }
    }

    // The end effects of this step: the character's float ended by the Jump key or the time limit (a landing is no end), and each
    // peer whose fly pose ended into a jump (the pose is all a peer sends: a landing shows as a stand, walk, prone or ladder).
    private void SpawnFloatEnds()
    {
        if (_bubble.TakeEnded() && _air.EndedBy != FloatEnd.Landed) SpawnFloatEnd(_mover.X, _mover.Y, _mover.FacingRight);
        foreach (var r in _remotes.Values)
            if (r.Bubble.TakeEnded() && r.Action == Net.ActJump) SpawnFloatEnd(r.X, r.Y, r.FacingRight);
    }

    private WzSkillData FloatWz => _wzSkills[WzSkillData.ManaWave].Children.Single(c => c.SkillId == WzSkillData.ManaWaveFloat); // the start check proves it is there

    // Our own cast or a peer's echo: a WZ effect anchors its WZ origin at the caster's feet. Casts without art skip silently.
    private void SpawnCastFx(int skill, float x, float y, bool facingRight, int actor = SkillFx.LocalActor)
    {
        var view = ClientSkills.Default.For(skill);
        if (!view.ShowsCastFx) return; // Teleport Mastery: always on, a trigger: no effect/effect0 (the local cast and a peer's echo both land here)
        EnsureSkillFramesLoaded(skill); // a skill the loader has not reached yet: bring its frames up now (a small first-cast hitch)
        if (skill == WzSkillData.ErdaFountain) return; // placing the fountain is a summon, not a cast: its effect frames are a spell burst that would flash over the caster's head (the summon's own summoned->stand art shows it)
        if (_wzSkills.TryGetValue(skill, out var shown) && shown.ShowsAtSummon) x = shown.SummonX(x, facingRight); // WZ showFromTheOrigin: the art comes up where the summon does, not at the caster's feet
        List<string> frames;
        int[][]? origins = null;
        int[]? delays = null;
        if (_wzSkills.TryGetValue(skill, out var wz))
        {
            frames = wz.CastFrames;
            if (wz.Art.TryGetValue("effect", out var art))
            {
                origins = art.Origins;
                delays = art.Delays;
            }
        }
        else return;
        if (frames.Count == 0) return;
        bool follow = wz!.Kind == WzSkillData.KindBuff; // a buff's cast layer moves with the caster; a damage skill's effect stays where it was cast
        var fx = TakeFx();
        fx.Frames = frames;
        fx.Origins = origins;
        fx.Delays = delays;
        fx.X = x; fx.Y = origins == null ? y - SkillFx.CastDy : y; fx.FacingRight = facingRight;
        fx.Actor = actor; fx.Follow = follow;
        view.AfterCastFx(this, wz!, x, y, facingRight); // after the cast effect: the shots pose that one (_fx[0]) (Meteor Shower's meteors)
        // A second cast layer that plays together with the first (Elemental Adaptation's effect0; WZ z -2): drawn behind the caster's avatar,
        // so the column wraps the character (the first layer is in front).
        if (wz != null && wz.Art.TryGetValue("effect1", out var front)) // a second layer in front (Poison Mist's effect1), plays together with the first
        {
            var top = TakeFx();
            top.Frames = front.Frames;
            top.Origins = front.Origins;
            top.Delays = front.Delays;
            top.X = x; top.Y = y; top.FacingRight = facingRight;
            top.Actor = actor; top.Follow = follow;
        }
        if (wz!.Art.TryGetValue("effect0", out var second))
        {
            var back = TakeFx();
            back.Frames = second.Frames;
            back.Origins = second.Origins;
            back.Delays = second.Delays;
            back.X = x; back.Y = y; back.FacingRight = facingRight;
            back.Behind = true; back.Actor = actor; back.Follow = follow;
        }
    }

    // One meteor of Meteor Shower's passive starts to fall on a mob: the fall the server picked (WZ hit/0..5, Art["drop<Variant>"]) plays on the mob's feet, the way the WZ origins say (the
    // pictures fall from the upper right; 未核实: WZ gives no facing for it, so it is not mirrored). The damage comes as a MobHit of the passive when it lands. Only call this outside the tree step.
    private void ApplyMeteorDrop(MeteorDropEvent e)
    {
        if (e.Map != _mapSession.Id) return; // another map's meteor: not shown here
        var art = _wzSkills[WzSkillData.MeteorPassive].Art[$"drop{e.Variant}"];
        var fx = TakeFx();
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = e.X; fx.Y = e.Y; fx.FacingRight = false;
    }

    // A status blocked by Elemental Adaptation: its block art (WZ special: the barrier flash, z 0) plays once on the caster, in front.
    private void SpawnBlockFx(WzSkillData wz, float x, float y, bool facingRight)
    {
        var art = wz.Art["block"];
        var fx = TakeFx();
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x; fx.Y = y; fx.FacingRight = facingRight;
    }
}
