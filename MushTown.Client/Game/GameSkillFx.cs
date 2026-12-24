using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// The skill effects of the game that mix in its state: the aura of a toggle and its draws, the slow fall's bubble and the ends of it, and the cast effects.
// The effect nodes and their draws are SkillEffects.
public partial class MushTownGame
{
    // The opacity of a skill effect by whose it is (the settings window's Effects page): mine (the local actor, or my own id as an event of the world names me), or another player's.
    private float FxOpacity(int actor) => (actor == SkillFx.LocalActor || actor == MyId ? _ownFxPct : _otherFxPct) / 100f;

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
                _effects.DrawFxFrame(_spriteBatch, _camera, art.Frames[frame], art.Origins[frame], _mover.X, _mover.Y, _mover.FacingRight, SkillFx.LocalActor);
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
            return (loop, phase < lead ? -1 : SkillEffects.FrameAt(loop, phase - lead));
        }
        if (ageMs < start.Delays.Sum()) return (start, SkillEffects.FrameAt(start, ageMs));
        float p = (ageMs - start.Delays.Sum()) % loopMs;
        return (loop, p < lead ? -1 : SkillEffects.FrameAt(loop, p - lead));
    }

    // A toggle skill's aura goes out (the key, or the MP ran out): its end art plays once on the character's feet, both layers.
    private void SpawnAuraEnd(WzSkillData wz)
    {
        if (!wz.Art.ContainsKey("end")) return; // a toggle with no aura (Mana Overload)
        foreach (string layer in new[] { "end", "end0" })
        {
            var art = wz.Art[layer];
            var fx = _effects.TakeFx();
            fx.Frames = art.Frames;
            fx.Origins = art.Origins;
            fx.Delays = art.Delays;
            fx.X = _mover.X; fx.Y = _mover.Y; fx.FacingRight = _mover.FacingRight;
        }
    }

    // The slow fall's bubble (WZ 2001012 specialAffected, three lists that play together, z -1): drawn behind the actor,
    // before its avatar, with the WZ origin on the feet. It loops while the actor floats.
    private void DrawFloatBubble(FloatBubble b, float feetX, float feetY, bool facingRight, int actor)
    {
        if (!b.Active) return;
        foreach (var art in FloatWz.FloatArt("specialAffected"))
        {
            int i = Idle.At(art.Delays, b.Ms);
            _effects.DrawFxFrame(_spriteBatch, _camera, art.Frames[i], art.Origins[i], feetX, feetY, facingRight, actor);
        }
    }

    // The end effects of this step: the character's float ended by the Jump key or the time limit (a landing is no end), and each
    // peer whose fly pose ended into a jump (the pose is all a peer sends: a landing shows as a stand, walk, prone or ladder).
    // Only call this outside the tree step (it adds nodes).
    private void SpawnFloatEnds()
    {
        // The end art is drawn in front of the avatar like every cast effect: in WZ every special frame has z 0 and the lists have no z of their own,
        // while specialAffected lists have z -1 (behind), which DrawFloatBubble follows.
        if (_bubble.TakeEnded() && _air.EndedBy != FloatEnd.Landed) _effects.PlantFloatEnd(_mover.X, _mover.Y, _mover.FacingRight);
        foreach (var r in _remotes.Values)
            if (r.Bubble.TakeEnded() && r.Action == Net.ActJump) _effects.PlantFloatEnd(r.X, r.Y, r.FacingRight, r.Id);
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
        var fx = _effects.TakeFx(actor);
        fx.Frames = frames;
        fx.Origins = origins;
        fx.Delays = delays;
        fx.X = x; fx.Y = origins == null ? y - SkillFx.CastDy : y; fx.FacingRight = facingRight;
        fx.Follow = follow;
        view.AfterCastFx(_effects, wz!, x, y, facingRight, actor); // after the cast effect: the shots pose that one (_effects.Fx[0]) (Meteor Shower's meteors)
        // A second cast layer that plays together with the first (Elemental Adaptation's effect0; WZ z -2): drawn behind the caster's avatar,
        // so the column wraps the character (the first layer is in front).
        if (wz != null && wz.Art.TryGetValue("effect1", out var front)) // a second layer in front (Poison Mist's effect1), plays together with the first
        {
            var top = _effects.TakeFx(actor);
            top.Frames = front.Frames;
            top.Origins = front.Origins;
            top.Delays = front.Delays;
            top.X = x; top.Y = y; top.FacingRight = facingRight;
            top.Follow = follow;
        }
        if (wz!.Art.TryGetValue("effect0", out var second))
        {
            var back = _effects.TakeFx(actor);
            back.Frames = second.Frames;
            back.Origins = second.Origins;
            back.Delays = second.Delays;
            back.X = x; back.Y = y; back.FacingRight = facingRight;
            back.Behind = true; back.Follow = follow;
        }
    }

    // One meteor of Meteor Shower's passive starts to fall on a mob: the fall the server picked (WZ hit/0..5, Art["drop<Variant>"]) plays on the point the server told (the bottom middle of the mob's hitbox, without one its feet), the way the WZ origins say (the
    // pictures fall from the upper right; 未核实: WZ gives no facing for it, so it is not mirrored). The damage comes as a MobHit of the passive when it lands. Only call this outside the tree step.
    private void ApplyMeteorDrop(MeteorDropEvent e)
    {
        if (e.Map != _mapSession.Id) return; // another map's meteor: not shown here
        var art = _wzSkills[WzSkillData.MeteorPassive].Art[$"drop{e.Variant}"];
        var fx = _effects.TakeFx(e.Attacker);
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = e.X; fx.Y = e.Y; fx.FacingRight = false;
    }

    // A status blocked by Elemental Adaptation: its block art (WZ special: the barrier flash, z 0) plays once on the caster, in front.
    private void SpawnBlockFx(WzSkillData wz, float x, float y, bool facingRight, int actor = SkillFx.LocalActor)
    {
        var art = wz.Art["block"];
        var fx = _effects.TakeFx(actor);
        fx.Frames = art.Frames;
        fx.Origins = art.Origins;
        fx.Delays = art.Delays;
        fx.X = x; fx.Y = y; fx.FacingRight = facingRight;
    }
}
