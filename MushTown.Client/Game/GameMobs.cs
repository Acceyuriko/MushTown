using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// One idle animation: the picture keys in the order they play, how long each
// stays on screen, and the origin each one is anchored by.
internal sealed record IdleArt(
    IReadOnlyList<string> Images, IReadOnlyList<int> Delays, IReadOnlyList<Origin> Origins);

// Mobs: art loading, spawn/hit/move application, local world lifecycle.
public partial class MushTownGame
{
    private const int BarWidth = 40; // mob HP bar width, px
    private readonly Dictionary<int, IdleArt> _npcIdle = new(); // the idle of an NPC, built once
    private readonly Dictionary<int, IdleArt> _mobIdle = new(); // the idle of a monster, built once
    private readonly Dictionary<string, BossSpineRig> _mobSpines = new(StringComparer.Ordinal); // current map's Boss rigs
    private int _bossStageMob; // the mob id of the last BossStateEvent on this map view
    private int _bossStacks;   // Gollux Veilstone center-reach stacks (0..5)
    private int _bossPhaseLeftMs; // Gollux P3 90s jewel timer remaining ms (0 = no fight told)
    private byte _bossFlags; // Gollux FlagReflect | FlagHardSkin
    private float _golluxBombLeftMs; // Gollux P2 171/7 reverse bomb visual countdown on local player
    private int _bossStage; // its stage (1/2/3; 0 = no fight)
    private (int LeftMs, int Deaths)? _bossRoomNumbers; // the room's numbers of that event, for the two boxes (null = none told: not a boss battle map)

    // The Zakum group (T-20261221213322): the Chaos Zakum body, its arms and the small mobs it summons, drawn in a fixed order
    // — a plain Boss-flagged mob stays in the crowd by feet height.
    // Within that bucket (ZakumFrontRank, GameRender) the arms draw before the body (T-20261222174839):
    // the arm roots hide behind the body, fade-in frames included. The summoned mobs draw in front of the body (T-20261223230346).
    internal const int ZakumBodyMob = 8800102;
    private const int ZakumFirstSummon = 8800111; // 8800111..8800116
    internal static bool ZakumFrontLayer(int mobId) => mobId is >= ZakumBodyMob and <= 8800116;
    internal static int ZakumFrontRank(int mobId) => mobId >= ZakumFirstSummon ? 2 : mobId == ZakumBodyMob ? 1 : 0;

    // Batch clear (a map switch): the Owner leaves the tree with the dict
    // entry. A single death goes through MobArt.CollectDead instead.
    private void ClearMobs()
    {
        foreach (var m in _mobs.Values) _world.RemoveChild(m.Owner);
        _mobs.Clear();
        foreach (var a in _areaWarnings) _world.RemoveChild(a.Owner);
        _areaWarnings.Clear();
        _markStacks.Clear();
        _mobDots.Clear();
        _drainLayers = 0;
        _bossStageMob = 0;
        _bossStage = 0;
        _bossStacks = 0;
        _bossPhaseLeftMs = 0;
        _bossFlags = 0;
        _golluxBombLeftMs = 0f;
        _bossRoomNumbers = null;
        _deathsAtDeath = int.MaxValue; // the next room told is another one (the link dropped while he lay dead): its count brings the popup up
        _bossBarLogMob = 0;
        ClearBossSpineRigs();
    }

    private void DrawMobPicture(MobArt m)
    {
        int feetX = (int)Math.Floor(m.X);
        if (m.Spine != null)
        {
            int screenX = feetX - _camera.X, screenY = (int)Math.Floor(m.Y) - _camera.Y;
            var flips = MobFlips(m);
            _spriteBatch.End();
            _mobSpines[m.Data.Spine!.Rig].Draw(GraphicsDevice, m.Spine, m.SpinePage, screenX, screenY,
                flips.Main,
                m.Data.Spine.HitBlend, m.HitBlendOn ? m.HitBlendMs : 0f, m.FadeAlpha);
            _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        }
        else
        {
            var frame = m.Frames[m.Frame];
            var tex = _textures[frame.Image];
            InitBodyWidth(m);
            // The WZ origin is the anchor; a flipped draw mirrors it around the feet,
            // so the left edge comes from the shared flip math (same as NpcFrame).
            int x = BindBox(m, feetX, frame, tex.Width).Left;
            int y = (int)Math.Floor(m.Y) - frame.OriginY;
            DrawTexture(frame.Image, x, y, m.FacingRight, tint: new Color(1, 1, 1, m.FadeAlpha)); // raw art faces left; the AI faces along
        }
    }

    // Single shared cache for assets/effect/<key>.json sheets (raw UiFramesData + MobFrame view),
    // preventing duplicate reads/memory across boss status, hazards, and combat effects (e.g. gollux_reflect).
    private readonly Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)> _effectSheetCache = new();

    private (UiFramesData Raw, List<MobFrame> Frames) LoadEffectSheet(string key)
    {
        if (_effectSheetCache.TryGetValue(key, out var entry)) return entry;
        if (key.StartsWith("mobball/", StringComparison.Ordinal))
        {
            // "mobball/<mobId>/attack<N>": one normal ground mob's WZ ball frames (T-20261230002332).
            var parts = key.Split('/');
            if (parts.Length != 3 || !int.TryParse(parts[1], out int mobId))
                throw new ArgumentException($"invalid mob ball key: '{key}'", nameof(key));
            var ball = LoadMob(mobId).AttackBalls?.FirstOrDefault(b => b.Name == parts[2])
                ?? throw new InvalidDataException($"mob {mobId} has no AttackBalls {parts[2]}");
            foreach (var f in ball.Frames)
                if (f.Image != "") LoadTexture(f.Image);
            var ballRaw = new UiFramesData
            {
                Frames = ball.Frames.Select(f => new UiFrame { Image = f.Image, Ox = f.OriginX, Oy = f.OriginY, Delay = f.Delay }).ToList(),
            };
            return _effectSheetCache[key] = (ballRaw, ball.Frames);
        }
        if (key == PrincessNoData.GoldfishBallArt)
        {
            var ball = LoadMob(PrincessNoData.GoldfishMob).AttackBalls?.FirstOrDefault()
                ?? throw new InvalidDataException($"mob {PrincessNoData.GoldfishMob} missing AttackBalls");
            foreach (var f in ball.Frames)
                if (f.Image != "") LoadTexture(f.Image);
            var ballRaw = new UiFramesData
            {
                Frames = ball.Frames.Select(f => new UiFrame { Image = f.Image, Ox = f.OriginX, Oy = f.OriginY, Delay = f.Delay }).ToList(),
            };
            return _effectSheetCache[key] = (ballRaw, ball.Frames);
        }
        if (key.Contains("..") || Path.IsPathRooted(key))
            throw new ArgumentException($"invalid effect sheet key: '{key}'", nameof(key));
        var raw = LoadJson<UiFramesData>(key.Contains('/')
            ? Path.Combine(_assetsDir, $"{key}.json")
            : Path.Combine(_assetsDir, "effect", $"{key}.json"));
        foreach (var f in raw.Frames)
            if (f.Image != "") LoadTexture(f.Image);
        var frames = raw.Frames
            .Select(f => new MobFrame { Image = f.Image, Delay = f.Delay, OriginX = f.Ox, OriginY = f.Oy })
            .ToList();
        return _effectSheetCache[key] = (raw, frames);
    }

    private List<MobFrame> EffectFrames(string name) => LoadEffectSheet(name).Frames;

    // What the Punco and the Cuzco draw around themselves while they attack (T-20261222220539; WZ attack1/info/effect, as long as the action), around their
    // feet and mirrored like the mob. The Opachu has none.
    private void DrawMinionAttack(MobArt m)
    {
        if (m.Mob is not (8800113 or 8800114) || m.Action != "attack1") return;
        int age = (int)(m.Frames.Take(m.Frame).Sum(f => f.Delay) + m.Timer);
        foreach (var frame in EffectFrames($"minionattack{m.Mob}"))
        {
            if ((age -= frame.Delay) >= 0) continue;
            int width = _textures[frame.Image].Width;
            int x = (int)Math.Floor(m.X) - (m.FacingRight ? width - frame.OriginX : frame.OriginX);
            DrawTexture(frame.Image, x, (int)Math.Floor(m.Y) - frame.OriginY, m.FacingRight);
            return;
        }
    }

    // A summon's attack hit a character standing at feet(): its picture (WZ attack1/info/hit) there, fading out (the Pachu's has no WZ a0/a1: it stays solid).
    private AreaWarningArt ShowMinionHit(int mob, Func<(float X, float Y)> feet) =>
        PlayPicture(new AreaWarningArt { Frames = EffectFrames($"minionhit{mob}"), Follow = feet, FadesOut = mob != 8800116 });

    private AreaWarningArt PlayPicture(AreaWarningArt art)
    {
        var o = new GameObject();
        o.Add(art);
        _areaWarnings.Add(art);
        _world.AddChild(o);
        return art;
    }

    // A mob does more body damage for a while (MobPowerEvent, MobSkill 110): the icon over its head for that time, and on the one that cast it the effect round its
    // body (both anchors are inferred from WZ pos 2 and 3). A mob of another map is not here.
    private void ApplyMobPower(MobPowerEvent e)
    {
        if (!_mobs.TryGetValue(e.Uid, out var m)) return;
        m.PowerLeftMs = e.Ms;
        if (e.Cast) PlayPicture(new AreaWarningArt { Frames = EffectFrames("powerup"), Follow = () => (m.X, m.Y - m.BodyHeight / 2), FadesLast = true });
    }

    private void DrawMobPower(MobArt m)
    {
        if (m.PowerLeftMs <= 0 || m.Hp <= 0) return;
        var icon = EffectFrames("powerupicon")[0];
        var (x, y) = m.Head;
        DrawTexture(icon.Image, (int)Math.Floor(x) - icon.OriginX, (int)Math.Floor(y) - icon.OriginY, false);
    }

    private void DrawMobOverlay(int uid, MobArt m)
    {
        var frame = m.Spine != null ? null : m.Frames[m.Frame];
        var (bindLeft, bindWidth, bindBottom) = BindBox(m, (int)Math.Floor(m.X), frame, frame == null ? 0 : _textures[frame.Image].Width);
        var (headX, headY) = m.Head; // an arm's is over its box, far from its feet
        DrawBindAura(uid, m, bindLeft, bindWidth, bindBottom); // the bind marker under it
        int iconsH = DrawDotIcons(uid, m); // the poison icons of the skills on it, a row over the head
        DrawMark(uid, m, iconsH); // my own Empirical Knowledge stacks above that row
        DrawChainMark(m, iconsH); // Poison Chain's layers, in the same place (the video shows no other mark with it)
        if (m.Hp >= m.MaxHp || m.Hp <= 0 || m.Data.Gage) return; // fresh and dying mobs hide their bar; a Gage boss wears the top MobGage bar instead
        int px = (int)Math.Floor(headX) - BarWidth / 2 - _camera.X;
        int py = (int)Math.Floor(headY) - 8 - _camera.Y;
        _spriteBatch.Draw(_pixel, new Rectangle(px, py, BarWidth, 5), Color.Black);
        _spriteBatch.Draw(_pixel, new Rectangle(px + 1, py + 1, Math.Max(1, (int)((BarWidth - 2) * (float)m.Hp / m.MaxHp)), 3), new Color(80, 220, 80));
    }

    // The playing spine_effect sub rig of a mob, at the mob's own origin, and its statues, each at its own place (the lower ones over the higher).
    private void DrawSpineEffect(MobArt m)
    {
        if (m.Effect == null && m.Statues.Count == 0) return;
        _spriteBatch.End(); // rigs draw by themselves
        void Draw(BossSpineRig rig, BossSpineAnimator animator, float x, float y) =>
            rig.Draw(GraphicsDevice, animator, "", (int)Math.Floor(x) - _camera.X, (int)Math.Floor(y) - _camera.Y, MobFlips(m).Effect, alpha: m.FadeAlpha);
        if (m.Effect != null) Draw(m.EffectRig!, m.Effect, m.X, m.Y);
        foreach (var statue in m.Statues.OrderBy(s => s.Y)) Draw(statue.Rig, statue.Animator, statue.X, statue.Y);
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
    }

    // The main rig decides the flip; the effect rig uses the same result and
    // does not read its own NoFlip.
    internal static (bool Main, bool Effect) MobFlips(MobArt m)
    {
        bool flip = BossSpineRig.ShouldFlip(m.FacingRight, m.Data.Spine!.NoFlip);
        return (flip, flip);
    }

    // Where the feet of a character held by this Zakum arm are: his middle (32 px up) in the middle of the closed hand's picture (Hand_hold_02, the same on all six grab
    // arms), which sits at 28,-12 from the Hand bone. No WZ number says where he is carried, so it is read off the rig [inferred].
    private static (float X, float Y) HeldFeet(MobArt arm)
    {
        var hand = arm.Spine!.Bone("Hand");
        float x = 28 * hand.M00 - 12 * hand.M01 + hand.X, y = 28 * hand.M10 - 12 * hand.M11 + hand.Y;
        return (BossSpineRig.VertexX(x, (int)Math.Floor(arm.X), MobFlips(arm).Main), arm.Y - y + 32);
    }

    // Where the bind ring goes. A normal mob: across its current frame (a bound mob sits on hit1 frame 0), at its feet. A Spine mob: the rig width round the middle of its box, at the
    // box's bottom but not under the feet (MobArt.ScreenBox and AimBounds; all Zakum arms share their feet point).
    internal static (int Left, int Width, int Bottom) BindBox(MobArt m, int feetX, MobFrame? frame, int textureWidth)
    {
        var box = m.ScreenBox;
        int bottom = (int)Math.Floor(box == null ? m.Y : m.AimBounds!.Value.Bottom);
        if (frame != null)
        {
            int x = m.FacingRight
                ? SceneMath.FlipDrawX(feetX, -frame.OriginX, textureWidth)
                : feetX - frame.OriginX;
            return (x, textureWidth, bottom);
        }
        float middle = box is { } b ? (b.Left + b.Right) / 2 : m.X;
        return ((int)Math.Floor(middle - m.BodyWidth / 2f), (int)m.BodyWidth, bottom);
    }

    // The Empirical Knowledge stacks the local player has on this mob: the local world reads its own status list (the single
    // player is attacker 0); net play reads the marks the server sent to this client only.
    private int LocalMarkStacks(int uid) => _mapSession.Local != null
        ? _mapSession.Local.MarkStacks(uid, 0)
        : _markStacks.TryGetValue(uid, out var s) ? s : 0;

    // The skills whose DoT is on this mob: the local world reads its own status list; net play reads what the server told (everyone's DoTs, not only mine).
    private IReadOnlyList<int> LocalDotSkills(int uid) => _mapSession.Local != null
        ? _mapSession.Local.DotSkills(uid)
        : _mobDots.TryGetValue(uid, out var s) ? s : Array.Empty<int>();

    // Whether a skill binds its targets (SkillTraits.Bind: Erda Nova): the server sends its status as a MobDotEvent like a DoT.
    private bool IsBindSkill(int skill) => _wzSkills.TryGetValue(skill, out var wz) && wz.Traits.HasFlag(SkillTraits.Bind);

    // The mob is bound while a bind skill's status is on it: the pose locks to hit1 frame 0 and the mob art plays at its feet.
    // A bind also takes the ground pictures the mob's coming attacks put there (WZ clearAreaWarningOnBind: the Zakum body's box and rocks).
    private void SyncBound(int uid, MobArt m, IReadOnlyList<int> skills)
    {
        m.SetBound(skills.Any(IsBindSkill));
        if (m.Bound) RemoveAreaWarnings(a => a.Uid == uid && a.ClearsOnBind);
    }

    // A skill's own head icon: the loop of its WZ mob node (each skill reads its own; null when it has none, like Poison Breath), built once.
    private IdleArt? DotArt(int skill)
    {
        if (_dotArt.TryGetValue(skill, out var cached)) return cached;
        IdleArt? built = null;
        if (_wzSkills.TryGetValue(skill, out var wz) && wz.Art.TryGetValue("mob", out var art) && art.Frames.Count > 0)
            built = new IdleArt(art.Frames, art.Delays, art.Origins.Select(o => new Origin(o[0], o[1])).ToList());
        return _dotArt[skill] = built;
    }

    // The bind marker: the skill's WZ mob art loops at the bound mob's feet. It is a blue ground ring with rising light,
    // not a picture over the head (WZ pos 1), so the anchor is the mob's feet point and the ring is centred on it.
    // The hit1 frame's origin sits at one side of the body (the flinch art is wider), so centre the ring on the body's
    // drawn box instead of the origin, or the ring would sit beside the body.
    private void DrawBindAura(int uid, MobArt m, int bodyLeft, int bodyWidth, int bodyBottom)
    {
        if (!m.Bound || m.Hp <= 0) return; // only a live bound mob
        foreach (int skill in LocalDotSkills(uid))
        {
            if (!IsBindSkill(skill) || DotArt(skill) is not { } art) continue;
            int frame = Idle.At(art.Delays, m.BoundMs);
            var org = art.Origins[frame];
            int ringW = _textures[art.Images[frame]].Width;
            int rx = bodyLeft + (bodyWidth - ringW) / 2;
            DrawTexture(art.Images[frame], rx, bodyBottom - org.Y, false);
            return;
        }
    }

    // The poison icons over a mob's head, side by side and centred on it, each anchored by its own origin (the middle of the bottom edge) just over the head top.
    // A slot is as wide as the first picture of its loop. Returns the height of the row (the tallest first picture), 0 when there is none: the stack mark goes above the row.
    // A bind skill is not drawn here: its art is the ground ring of DrawBindAura.
    private int DrawDotIcons(int uid, MobArt m)
    {
        if (m.Hp <= 0) return 0; // a dead mob shows no icon
        var skills = LocalDotSkills(uid);
        int total = 0, rowH = 0;
        foreach (int skill in skills)
        {
            if (IsBindSkill(skill) || DotArt(skill) is not { } art) continue;
            var first = _textures[art.Images[0]];
            total += first.Width;
            rowH = Math.Max(rowH, first.Height);
        }
        if (total == 0) return 0;
        var (headX, headY) = m.Head;
        int left = (int)Math.Floor(headX) - total / 2, ay = (int)Math.Floor(headY) - 6;
        foreach (int skill in skills)
        {
            if (IsBindSkill(skill) || DotArt(skill) is not { } art) continue;
            int frame = Idle.At(art.Delays, (float)_timeMs);
            var org = art.Origins[frame];
            int slot = _textures[art.Images[0]].Width;
            DrawTexture(art.Images[frame], left + slot / 2 - org.X, ay - org.Y, false);
            left += slot;
        }
        return rowH;
    }

    // Elemental Drain layers around the player: the local world reads its own mobs (attacker 0 is the single player); net play
    // reads the count the server last sent. A shot stages a fixed count (--drain).
    private int CurrentDrainLayers()
    {
        if (_shot.Drain >= 0) return _shot.Drain;
        if (_mapSession.Local != null) return _mapSession.Local.DrainLayers(_mapSession.Id, _mover.X, _mover.Y, DrainMaxNow(), 0);
        return _drainLayers;
    }

    // Elemental Drain's numbers at max level for the character's job (0 when another job, or the skill table has no file), from the same passive numbers the Build carries.
    private int DrainPctNow() => CharaPassives().Get(ElementalDrain.Pct);
    private int DrainMaxNow() => CharaPassives().Get(ElementalDrain.Max);
    // Fervent Drain replaces Elemental Drain's per-layer percent once learned (see HitPipeline); 0 when not learned.
    private int FerventPctNow() => CharaPassives().Get(FerventDrain.Pct);
    // What one Elemental Drain layer is worth in the panel: Fervent Drain replaces it once learned, else Elemental Drain's own percent.
    private int DrainPerLayerNow() => FerventPctNow() > 0 ? FerventPctNow() : DrainPctNow();
    // The mob/0, mob/1, mob/2 loops (1/2/3 stacks), built once from the exported skill art.
    private void EnsureMarkArt()
    {
        if (_markArt != null) return;
        _markArt = new IdleArt?[3];
        if (!_wzSkills.TryGetValue(WzSkillData.EmpiricalKnowledge, out var wz)) return; // no export: no marks drawn
        for (int k = 0; k < 3; k++)
        {
            if (!wz.Art.TryGetValue($"mob{k}", out var art) || art.Frames.Count == 0) continue;
            foreach (string f in art.Frames) LoadTexture(f);
            _markArt[k] = new IdleArt(art.Frames, art.Delays, art.Origins.Select(o => new Origin(o[0], o[1])).ToList());
        }
    }

    // The stack mark over a mob's head: 1, 2 or 3 stacks play mob/0, mob/1, mob/2. Anchored by the art's origin at the head top, above the poison icon row (iconsH tall).
    private void DrawMark(int uid, MobArt m, int iconsH)
    {
        if (m.Hp <= 0) return; // a dead mob shows no mark
        int stacks = LocalMarkStacks(uid);
        if (stacks <= 0) return;
        EnsureMarkArt();
        var art = _markArt![Math.Min(stacks, 3) - 1];
        if (art == null) return;
        int frame = Idle.At(art.Delays, (float)_timeMs);
        var org = art.Origins[frame];
        var (headX, headY) = m.Head;
        int ax = (int)Math.Floor(headX), ay = (int)Math.Floor(headY) - 6 - iconsH;
        DrawTexture(art.Images[frame], ax - org.X, ay - org.Y, false);
    }

    // The mark of Poison Chain's poison over a mob's head: x1 to x5 here (WZ z, 5 layers; the art has x1 to x10), the loop of child 400021102 mob<layers - 1>, anchored by its origin at the head top above the poison icon row.
    private void DrawChainMark(MobArt m, int iconsH)
    {
        if (m.Hp <= 0 || m.ChainLayers <= 0) return; // a dead mob shows no mark
        if (_chainMarkArt == null)
        {
            var child = _wzSkills[WzSkillData.PoisonChain].Children.Single(k => k.SkillId == WzSkillData.PoisonChainMark);
            _chainMarkArt = Enumerable.Range(0, 10).Select(k => child.Art[$"mob{k}"]).Select(a => (IdleArt?)new IdleArt(a.Frames, a.Delays, a.Origins.Select(o => new Origin(o[0], o[1])).ToList())).ToArray();
        }
        var art = _chainMarkArt[Math.Min(m.ChainLayers, 10) - 1]!;
        int frame = Idle.At(art.Delays, (float)_timeMs);
        var org = art.Origins[frame];
        var (headX, headY) = m.Head;
        DrawTexture(art.Images[frame], (int)Math.Floor(headX) - org.X, (int)Math.Floor(headY) - 6 - iconsH - org.Y, false);
    }

    // One mob's art: json plus textures, loaded once.
    private MobData LoadMob(int mob)
    {
        if (!_mobData.TryGetValue(mob, out var data))
        {
            data = LoadJson<MobData>(Path.Combine(_assetsDir, "mob", $"{mob}.json"));
            if (data.Spine != null)
            {
                if (!data.Spine.Actions.ContainsKey(data.Spine.Idle))
                    throw new InvalidDataException($"mob {mob} has no {data.Spine.Idle} action");
                if (!data.Spine.Actions.ContainsKey("die1"))
                    throw new InvalidDataException($"mob {mob} has no die1 action");
            }
            else
            {
                if (!data.Actions.Any(a => a.Name == data.Idle))
                    throw new InvalidDataException($"mob {mob} has no {data.Idle} action");
                foreach (string need in new[] { "hit1", "die1" })
                    if (!data.Actions.Any(a => a.Name == need))
                        throw new InvalidDataException($"mob {mob} has no {need} action");
                foreach (var a in data.Actions)
                {
                    if (a.Frames.Count == 0)
                        throw new InvalidDataException($"mob {mob} {a.Name} has no frames");
                    if (a.Frames.Any(f => f.Delay <= 0))
                        throw new InvalidDataException($"mob {mob} {a.Name} has a bad delay");
                }
                foreach (var a in data.Actions)
                    foreach (var f in a.Frames)
                        LoadTexture(f.Image);
            }
            _mobData[mob] = data;
        }
        if (data.Spine != null)
            LoadBossSpineRig(mob, data.Spine);
        return data;
    }

    // The normal path's width is its idle picture; the Spine path gets the rig width in InitSpine.
    private void InitBodyWidth(MobArt m)
    {
        if (m.BodyWidth != 0) return;
        var idle = m.Data.Actions.First(a => a.Name == m.Idle).Frames[0];
        m.BodyWidth = _textures[idle.Image].Width;
    }

    // One rig per map: the pages are big, so leaving the map drops them. The
    // rig data and mob json stay; the next map loads them again from disk.
    private BossSpineRig LoadBossSpineRig(int mob, MobSpine spine, SpineRigData? preloaded = null)
    {
        var rig = LoadBossSpineRig(spine.Rig, $"mob {mob}", preloaded);
        foreach (var action in spine.Actions)
            if (!rig.Data.Animations.ContainsKey(action.Value))
                throw new InvalidDataException($"mob {mob}: action {action.Key} uses missing animation '{action.Value}'");
        foreach (string look in spine.Looks)
            if (!rig.HasLook(look))
                throw new InvalidDataException($"mob {mob}: spine rig has no look '{look}'");
        return rig;
    }

    private BossSpineRig LoadBossSpineRig(string rigPath, string label, SpineRigData? preloaded = null)
    {
        if (!_mobSpines.TryGetValue(rigPath, out var rig))
        {
            string path = Path.Combine(_assetsDir, rigPath);
            if (!File.Exists(path))
                throw new InvalidDataException($"{label}: spine rig '{rigPath}' is missing");
            rig = BossSpineRig.Load(GraphicsDevice, path, preloaded);
            AddUpperClapShake(rig.Data);
            _mobSpines[rigPath] = rig;
            _spineRigDiskLoads++;
        }
        return rig;
    }

    // Start one WZ spine_effect child on a mob. The WZ names the sub rig and
    // its animations; the caller picks the animation.
    internal bool PlaySpineEffect(int uid, string effectName, string? animation = null)
    {
        if (!_mobs.TryGetValue(uid, out var mob) || mob.Data.Spine == null) return false;
        var effect = mob.Data.Spine.Effects.FirstOrDefault(e => e.Name == effectName);
        if (effect == null) return false;
        string? anim = animation
            ?? (effect.Animations.Contains(effect.Name) ? effect.Name : effect.Animations.FirstOrDefault());
        if (anim == null || !effect.Animations.Contains(anim))
            throw new InvalidDataException($"mob {mob.Mob} effect '{effect.Name}' has no animation '{anim}'");
        var rig = LoadBossSpineRig(effect.Rig, $"mob {mob.Mob} effect '{effect.Name}'");
        if (!rig.Data.Animations.ContainsKey(anim))
            throw new InvalidDataException($"mob {mob.Mob} effect '{effect.Name}' rig has no animation '{anim}'");
        var animator = mob.Effect != null && mob.EffectName == effect.Name
            ? mob.Effect
            : EffectAnimator(mob, rig.Data);
        animator.PlayAnimation(anim, false);
        mob.EffectRig = rig;
        mob.Effect = animator;
        mob.EffectName = effect.Name;
        return true;
    }

    // The animator of a spine_effect sub rig. Its events shake like the main rig's (ShakeOnEvent).
    private BossSpineAnimator EffectAnimator(MobArt mob, SpineRigData rig)
    {
        var animator = new BossSpineAnimator(rig);
        animator.EventFired += fire => ShakeOnEvent(mob, fire);
        return animator;
    }

    // A "shake" event of a mob's rig shakes the screen: any move whose art has one does, in the main rig (the Zakum body's landing and dive) or in a sub rig (the arms'
    // slam and clap). A bound mob's blow does not land, so it does not shake; the Zakum body's dive goes on while it is bound, and so does its shake.
    private void ShakeOnEvent(MobArt mob, SpineRigEventFire fire)
    {
        if (fire.Name == "shake" && (!mob.Bound || mob.Action is "attack9" or "skillAfter7")) _shake.Trigger();
    }

    // The WZ art of the upper row's clap has no "shake" event though it claps like the other two rows', which have one at 2.1 s: it gets theirs, so all three rows shake (T-20261223111659, the official video).
    private static void AddUpperClapShake(SpineRigData rig)
    {
        if (!rig.Animations.TryGetValue("04_Arm_Attack02[Clap]_01", out var clap)) return;
        int shake = rig.Events.FindIndex(e => e.Name == "shake");
        if (clap.Events!.Any(f => f.Event == shake)) return; // the data is shared with an earlier load of the rig
        clap.Events!.Add(new SpineRigEventFrame { T = 2.1f, Event = shake });
    }

    // Where the 11 statues of one Zakum explosion rise: x from the body, and how far over the body's ground a risen statue's centre is. The WZ has no places
    // (unverified: measured on the video, .dsh/research/zakum-explosion-visual-20261223.md). Each explosion deals them out anew.
    private static readonly (int X, int Up)[] StatuePlaces =
    [
        (-380, 420), (-380, 210), (-380, 30), (-130, 420), (-130, 30), (5, 200), (140, 420), (140, 30), (390, 420), (390, 210), (390, 30),
    ];
    private const int StatueStrayX = 30, StatueStrayY = 45; // how far off its place one stands (unverified, from the video)

    // One statue of the explosion (the body's bust_1..4 event): its own player, at a free place. The four kinds are 100, 75, 60 and 40 % of
    // one size, and a kind's rig stands its statue's centre 30 px times that under its origin.
    private void AddStatue(MobArt mob, MobSpineEffectTrigger trigger)
    {
        if (mob.StatueSlots.Count == 0)
        {
            foreach (int place in Enumerable.Range(0, StatuePlaces.Length).OrderBy(_ => _rng.Next())) mob.StatueSlots.Enqueue(place);
            PlaySfx("zakum_explosion"); // once an explosion, with its first statue
        }
        var (x, up) = StatuePlaces[mob.StatueSlots.Dequeue()];
        int originUp = trigger.Animation switch { "bust_1" => 30, "bust_2" => 22, "bust_3" => 18, _ => 12 };
        var effect = mob.Data.Spine!.Effects.First(e => e.Name == trigger.Effect);
        var rig = LoadBossSpineRig(effect.Rig, $"mob {mob.Mob} effect '{effect.Name}'");
        var animator = EffectAnimator(mob, rig.Data);
        animator.PlayAnimation(trigger.Animation, false);
        mob.Statues.Add((rig, animator, mob.X + x + _rng.Next(-StatueStrayX, StatueStrayX + 1),
            mob.Y - up - originUp + _rng.Next(-StatueStrayY, StatueStrayY + 1)));
    }

    // The exporter's triggers (MobSpineEffectTrigger): by the event's name, and by the frame's string where the trigger names one. A repeated event restarts
    // the effect, but each bust_N of the Zakum explosion adds a statue.
    private void SpineEventFired(int uid, string name, string? text)
    {
        if (!_mobs.TryGetValue(uid, out var mob) || mob.Data.Spine == null) return;
        foreach (var trigger in mob.Data.Spine.EffectTriggers)
            if (trigger.Event == name && (trigger.EventString.Length == 0 || trigger.EventString == text))
            {
                if (name.StartsWith("bust_", StringComparison.Ordinal)) AddStatue(mob, trigger);
                else PlaySpineEffect(uid, trigger.Effect, trigger.Animation);
            }
    }

    private void ClearBossSpineRigs()
    {
        if (_mobSpines.Count == 0) return;
        int rigs = _mobSpines.Count;
        int pages = _mobSpines.Values.Sum(r => r.PageCount);
        long bytes = _mobSpines.Values.Sum(r => r.PageBytes);
        foreach (var rig in _mobSpines.Values) rig.Dispose();
        _mobSpines.Clear();
        Console.WriteLine($"spineboss release: {rigs} rigs, {pages} pages, {bytes / 1048576.0:F1} MB");
    }

    // The idle of one NPC or monster: the picture keys in the order they play,
    // how long each stays, and the origin each is anchored by. The left column
    // of the world map and the NPC list of the minimap play the same one.
    internal IdleArt LifeIdle(int kind, int id)
    {
        if (kind == 1)
        {
            if (_mobIdle.TryGetValue(id, out var mob)) return mob;
            var data = LoadMob(id);
            if (data.Spine != null)
                throw new InvalidDataException($"mob {id} is a Spine mob: no idle frames for the world map");
            var frames = data.Actions.First(a => a.Name == data.Idle).Frames;
            return _mobIdle[id] = new IdleArt(
                frames.Select(f => f.Image).ToList(),
                frames.Select(f => f.Delay).ToList(),
                frames.Select(f => new Origin(f.OriginX, f.OriginY)).ToList());
        }
        if (_npcIdle.TryGetValue(id, out var npc)) return npc;
        var npcData = _npcs[id];
        var delays = npcData.StandDelays; // LoadQuestData proved it has stand frames
        var images = delays.Select((_, i) => i == 0 ? $"npc/{id}.png" : $"npc/{id}_{i}.png").ToList();
        return _npcIdle[id] = new IdleArt(images, delays, npcData.StandOrigins);
    }

    // A spawn the server pushed (or the local world listed): the view starts
    // at the live HP, so late joiners see wounded mobs as wounded.
    // The plain spawn (the shot poses and the tests' reflection calls land here).
    private void ApplySpawn(int uid, int mob, float x, float y, long maxHp, long hp) =>
        ApplySpawnFull(uid, mob, x, y, maxHp, hp, facingRight: false, firstAction: "", regenElapsedMs: 0);

    // facingRight/firstAction ride the Spawn record (T-20261222101454): the view
    // starts facing along the mob's spawn facing, and a non-empty firstAction
    // replaces the idle opening (a regenerated arm opens with its regen shaping).
    // regenElapsedMs (T-20261222174839) is how far that opening already played
    // when an entry snapshot caught the mob: the view poses at that progress
    // and runs on from there, ending at the idle as usual.
    private void ApplySpawnFull(int uid, int mob, float x, float y, long maxHp, long hp, bool facingRight, string firstAction, int regenElapsedMs)
    {
        if (_mobs.Remove(uid, out var old)) _world.RemoveChild(old.Owner);
        var o = new GameObject();
        var art = o.Add(new MobArt { Mob = mob, Data = LoadMob(mob), X = x, Y = y, ToX = x, ToY = y, Hp = hp, MaxHp = maxHp, FacingRight = facingRight });
        if (art.Data.Spine != null)
        {
            var animator = new BossSpineAnimator(LoadBossSpineRig(mob, art.Data.Spine).Data);
            animator.EventFired += fire =>
            {
                ShakeOnEvent(art, fire);
                SpineEventFired(uid, fire.Name, fire.String);
            };
            art.InitSpine(animator);
        }
        else
        {
            art.SetAction(art.Idle);
            if (_textures.ContainsKey(art.Frames[0].Image)) art.BodyWidth = _textures[art.Frames[0].Image].Width;
        }
        if (firstAction.Length > 0) art.SetAction(firstAction); // the authored opening (regen shaping); it ends back at the idle (MobArt.Update)
        _mobs[uid] = art;
        _world.AddChild(o);
        if (firstAction.Length > 0) { art.FadeIn = false; art.FadeAlpha = 1f; } // the authored opening carries its own shaping; the generic fade would wash it out
        else { art.FadeIn = true; art.FadeAlpha = 0f; art.FadeElapsedMs = 0f; } // every other mob fades in 1 s at spawn (T-20261221230603)
        if (firstAction.Length > 0 && regenElapsedMs > 0) art.Update(regenElapsedMs / 1000f); // a snapshot caught the shaping mid-way: pose at its progress (the generic ending rule returns it to the idle when the shaping runs out)
        // Boss-bar locating (T-20261221213322): the spawn reached us, entered _mobs, and
        // the mob data as read — with FindBoss's own line this splits a stale export
        // (Gage missing) from a code miss. Only the Zakum body (and any Gage mob) logs.
        if (mob == 8800102 || art.Data.Gage)
            GameLog($"bossbar: spawn uid {uid} mob {mob} hp {hp}/{maxHp} gage {art.Data.Gage} color {art.Data.HpTagColor} bgcolor {art.Data.HpTagBgcolor} icon '{art.Data.GageIcon}'");
        // Live play has no load-on-read: a Gage mob's bar pieces load now, at its spawn
        // (T-20261221230603, the missing-bar fix) — exactly the paths Draw can ask for.
        if (art.Data.Gage)
            foreach (string path in BossBar.BossBarTextures(art.Data)) LoadTexture(path);
        foreach (var warning in art.Data.AreaWarnings ?? new()) // and its ground pictures, for the same reason (T-20261222220533)
            foreach (var frame in warning.Frames) LoadTexture(frame.Image);
        if (art.Mob == _bossStageMob) SyncBossLook(art); // a body that arrives after its stage was told (a late joiner, a local summon) wears the stage at once
    }

    // A boss battle map's state (BossStateEvent): the room's time left and my death count
    // for the two boxes, and the fight's stage: remember it and dress the
    // body view with it. The stage only changes the look: stage 1 is the main page,
    // stage 2 page "3", stage 3 page "4" with the body's own arms gone (the rig's
    // L_arm/L_arm_b/R_arm slots hidden — the same slots the shot's --bosshide hides).
    // Rig, skin and animation never change. The event can arrive before the spawn
    // (a local summon), so the stage is kept and ApplySpawn applies it on arrival.
    private void ApplyBossState(BossStateEvent e) => ApplyBossStateCore(e, trustEvent: false);

    private void ApplyBossStateCore(BossStateEvent e, bool trustEvent)
    {
        if (e.Map != _mapSession.Id) return;
        if (!trustEvent && _mapSession.Local is { } local) e = local.StateFor(e, 0); // a local world's events are not made for one player
        _bossRoomNumbers = (e.LeftMs, e.Deaths);
        _bossStacks = e.Stacks;
        _bossPhaseLeftMs = e.PhaseLeftMs;
        _bossFlags = e.BossFlags;
        if (e.Map != GolluxData.HeartMap)
        {
            _bossStageMob = e.MobId;
            _bossStage = e.Stage;
        }
        if (e.Map == GolluxData.HeadMap)
        {
            _mapSession.SetGolluxPhase(e.Stage);
            if (_mover.Ground != null && _mapSession.IsPlatformSegment(_mover.Ground))
                _mover.Ground = null;
        }
        if (e.Map == CraData.QueenMap && e.Stage == 0)
        {
            int state = CraData.QueenReactorStateOf(e.BossFlags);
            foreach (var r in _mapSession.Reactors)
                if (r.Reactor.Id == CraData.QueenReactor) r.SetState(state);
        }
        if (e.Map == CraData.VonBonMap)
        {
            foreach (var m in _mobs.Values)
            {
                if (m.Mob != CraData.VonBonBossMob) continue;
                if ((e.BossFlags & CraData.VonBonFlagVulnerable) != 0 && m.Action != "skillFail")
                    m.SetAction("skillFail");
                else if ((e.BossFlags & CraData.VonBonFlagCollapse) != 0 && m.Action != "skillAfter1")
                    m.SetAction("skillAfter1");
            }
        }
        foreach (var m in _mobs.Values)
            if (m.Mob == e.MobId) SyncBossLook(m);
    }

    // The side platforms stand or go with the fight's flame and its charges (BossPlatformsEvent,
    // T-20261220213448): the foothold segments and their objs leave/return in the
    // map's live lists (MapSession.SetPlatforms). Someone standing on a platform
    // when it goes falls (the mover finds no ground under his feet) — with one
    // catch: the mover's Ground still references the removed segment object, and
    // the ground-follow trusts Ground without re-reading the list, so he would
    // stand on air. Clear a platform Ground here; the fall and the landing on
    // the floor below are the mover's ordinary physics. (Peers need nothing:
    // their own clients clear their mover the same way and the fall arrives by
    // State.)
    private void ApplyBossPlatforms(BossPlatformsEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        SyncPlatforms(e.Shown);
    }

    private void SyncPlatforms(bool shown)
    {
        _mapSession.SetPlatforms(shown);
        if (shown) return;
        if (_mover.Ground != null && _mapSession.IsPlatformSegment(_mover.Ground))
            _mover.Ground = null;
        foreach (var d in _drops.Values) // the drops that lay on them fall too, by the judge's rule (MobWorld.DropsFall)
        {
            float y = SceneMath.LandY(_mapSession.Map.Footholds, d.X, d.Y);
            if (y == d.Y || d.State == DropState.Taken) continue;
            (d.FromX, d.FromY, d.Y) = (d.X, d.Y, y);
            d.State = DropState.Falling; // the same fall as a new drop
            d.SpawnMs = 0;
        }
    }

    private void SyncBossLook(MobArt m)
    {
        if (m.Data.Spine == null) return;
        m.SetSpinePage(_bossStage switch { 2 => "3", 3 => "4", _ => "" });
        if (_bossStage == 3)
            foreach (string slot in new[] { "L_arm", "L_arm_b", "R_arm" }) m.SetSpineSlot(slot, false);
    }

    // A hit the server judged (or the local world struck): flinch or die, plus
    // a number. A hit for a view we never saw is dropped: a kill in flight
    // across a remap, or a join racing a swing on another thread.
    // mine + dead means we landed the killing blow: claim the EXP.
    // A skill hit also plants the skill's spark on the mob's body (skills
    // without spark art skip it).
    // The hits of one cast must be taken in the same frame (they find each other by Age == 0 and the mob), or the stack
    // is wrong.
    // settle false: a later segment of a multi-segment cast, which only shows its number (the first segment already set
    // the mob's HP, its flinch or death, the sound and the EXP for the whole cast).
    // dot: a tick of a damage-over-time effect (MobWorld.DotTick): it sets HP and death and shows its number, but plays no flinch,
    // no sound and no spark (a kill still dies as usual).
    // mpGain: an MP Eater proc of this hit (the server rolled it and took that MP from the mob, see MobWorld.WzHits): our own
    // client adds that much MP (the MP stays inside our max).
    private void ApplyHit(int uid, long damage, long hpLeft, bool mine, long exp, int skill, bool crit, bool settle, int mpGain = 0, bool dot = false)
    {
        if (!_mobs.TryGetValue(uid, out var m)) return;
        if (damage < 0)
        {
            if (settle) m.Hp = hpLeft;
            var healBox = m.ScreenBox != null ? (m.HitBounds ?? m.Bounds) : null;
            float hx = healBox is { } hb ? (hb.Left + hb.Right) / 2 : m.X;
            float hy = healBox?.Top ?? m.Y - m.BodyHeight;
            int hLayer = FloatingNumber.Layer(_numbers, uid);
            var hNum = TakeNumber();
            hNum.Text = (-damage).ToString();
            hNum.Skin = FloatingNumber.HealSkin;
            hNum.MobUid = uid;
            hNum.Mine = mine;
            hNum.X = hx;
            hNum.Y = hy - hLayer * FloatingNumber.StackPx;
            hNum.DelayMs = hLayer * FloatingNumber.AppearStepMs;
            return;
        }
        if (damage <= 0 && dot)
        {
            if (m.Hp > 0) m.Hp = hpLeft; // silent boss HP sync (e.g. Gollux +10% inhale heal), live mobs only
            return;
        }
        if (mine && mpGain > 0 && _save?.Slots[_slot] is { } chara)
            chara.Mp = Math.Min(chara.Mp + mpGain, MaxMpNow());
        // The box the hit met, kept before the flinch or death changes the picture. Every number of the hit and the spark on a Spine mob go by it (an arm's is far from its feet);
        // a tick of a DoT while it has no box uses the one the last hit met. A normal mob's stand by its feet. What the hit sets off aims at it (MobArt.AimBounds).
        if (settle) m.KeepHitBox();
        var box = m.ScreenBox != null ? (m.HitBounds ?? m.Bounds) : null;
        if (settle)
        {
            m.Hp = hpLeft;
            if (hpLeft == 0 || !dot) // a DoT tick that does not kill makes no flinch and no sound
            {
                if (hpLeft == 0)
                {
                    m.SetBound(false); // a bind must not freeze the death animation
                    m.DropEffect(); // a destroyed arm's slam vanishes (user 2026-12-23); die1 may start its own
                    RemoveAreaWarnings(a => a.Uid == uid);
                }
                if (hpLeft == 0)
                    m.SetAction(m.Data.SpecialDieAction == 1 && m.Data.Actions.Any(a => a.Name == "dieF" && a.Frames.Count > 0) ? "dieF" : "die1");
                else if (m.Spine != null || (!m.Data.Boss && m.Action is not ("attack1" or "skill1"))) // non-Spine bosses flinch only on bind/death
                    m.SetAction("hit1");
                if (hpLeft == 0) PlaySfx(m.Mob == PrincessNoData.BossMob ? "pno_die" : PinkBeanData.DieSfxKey(m.Mob) ?? SoundKey.MobDie(m.Mob, m.Data.Boss)); // the mob's own cry, however it died
                else if (skill != 0) PlaySkillSfx("hit");
                else PlaySfx("hit");
            }
            if (!dot) m.TriggerHitBlend();
        }
        float bodyH = m.BodyHeight; // origin to feet: where the head is
        float hitX = box is { } across ? (across.Left + across.Right) / 2 : m.X;
        float headY = box?.Top ?? m.Y - bodyH;
        // The hits of one multi-hit cast land in the same frame: each number of this mob goes one step above the last
        // and appears after it (other mobs' numbers do not count: every mob has its own stack from its own head). The
        // rule does not look at the job or the skill: any hit stacks. Only the first of a mob plants the spark, counted
        // apart for my hits and the others': each side has its own opacity slider, so neither may take the other's spark.
        int layer = FloatingNumber.Layer(_numbers, uid);
        bool firstOfMob = !_numbers.Any(n => n.Age == 0 && n.MobUid == uid && n.Mine == mine);
        var num = TakeNumber();
        num.Text = damage.ToString(); num.X = hitX; num.MobUid = uid; num.Mine = mine;
        num.Y = headY - layer * FloatingNumber.StackPx; // where it stands
        num.DelayMs = layer * FloatingNumber.AppearStepMs; // when it appears (timing: FloatingNumber)
        num.Crit = crit;
        if (mine) num.Skin = Chara?.DamageSkin ?? 0;
        // A skill with a ball plays its special once at the landing (SpawnImpacts); each mob it hits gets its hit art.
        // Another WZ skill plants its hit art on each mob.
        _wzSkills.TryGetValue(skill, out var wz);
        var hitArt = skill == 0 || wz == null ? null : SkillEffects.ArtFrames(wz, "hit");
        if (hitArt is { Count: > 0 } && firstOfMob && (!dot || skill == WzSkillData.Ignite)) // a DoT tick plants no spark, but the fire wall's hit does (its WZ hit art)
        {
            var spark = _effects.TakeFx(mine ? SkillFx.LocalActor : SkillFx.OtherActor);
            if (wz != null) SkillEffects.UseArt(spark, wz, "hit");
            else spark.Frames = hitArt;
            spark.X = hitX; spark.Y = box is { } tall ? (tall.Top + MobBox.AboveFeet(tall, m.Y).Bottom) / 2 : m.Y - bodyH / 2; spark.FacingRight = true; // a dug down body's box is under the ground
        }
        // Arcane Aim (a Fire/Poison Mage passive): a hit rolls its chance to add a stack (at most y), which boosts the damage % for 5 s.
        // A DoT tick is not our hit (dot above), and the stacks are refreshed here at once; SyncArcaneBuild sends the new Build next frame.
        if (settle && mine && !dot && _save?.Slots[_slot] is { Job: StatTables.FirePoisonMage } && _wzSkills.ContainsKey(WzSkillData.ArcaneAim))
        {
            var aim = WzSkillStats.ArcaneAim(_wzSkills);
            if (_rng.NextDouble() * 100 < aim.prop) _combat.Fighter.AddArcaneStack(aim.maxStacks);
        }
        if (settle && hpLeft == 0 && mine)
        {
            GainExp(_mapSession.Local?.KillExp(exp, CurrentBuild()) ?? exp);
            if (!QuestServer()) BumpQuestKills(m.Mob); // net kills come back as QuestKill deltas
        }
    }

    private int _heldBy; // the Zakum arm that has me in its hand (its uid; 0 = none)

    private bool CannotAct => _combat.Fighter.Stunned || _combat.Fighter.Petrified || _combat.Fighter.Seduced || _combat.Fighter.Tornadoed || _heldBy != 0 || (_pullLeftMs > 0f && !_pullCounterable) || IsGrabbedByPapulatusCrane;

    private void ApplyGrab(GrabEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        _heldBy = e.ArmUid;
        if (_heldBy == 0) return;
        CancelRopeLift();
        _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0; // a dialogue already open closes (its Leave row would take him out)
    }

    // My feet stay in the hand that holds me (the others see it from my State, the arms cover me in the layer order). Let go, or the arm or I are gone: I fall from there.
    private void HoldInHand()
    {
        if (_heldBy == 0) return;
        if (_combat.Death.Dead || !_mobs.TryGetValue(_heldBy, out var arm) || arm.Hp <= 0)
        {
            _heldBy = 0;
            return;
        }
        _mover.Reset();
        _mover.Ground = null;
        (_mover.X, _mover.Y) = HeldFeet(arm);
        _mover.Action = "jump";
    }

    // A mob plays one of its actions once (MobActionEvent). A mob of another map is not here. A dead one keeps its death: over the net its action can be taken after
    // the hit that killed it (two queues), and would replace die1, so the view would never go.
    private void ApplyGolluxBomb(GolluxBombEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        _golluxBombLeftMs = Math.Max(0, e.LeftMs);
        if (_golluxBombLeftMs <= 0f)
            _combat.Fighter.SetStatus(PlayerStatus.Reverse, 0); // clearing bomb (out00/death/phase change) always clears Reverse
        else if (CygnusData.IsBattleOrBanishMap(e.Map) && !_combat.Death.Dead)
            _combat.Fighter.SetStatus(PlayerStatus.Reverse, e.LeftMs); // Cygnus 171/1 reverses movement during the 10s countdown
    }

    private void DrawGolluxBombIcon(int centerX, int feetY)
    {
        if (_golluxBombLeftMs <= 0f || _combat.Death.Dead) return;
        var frames = EffectFrames("gollux_bomb_icon");
        if (frames.Count == 0) return;
        int age = (int)(TimeMs % frames.Sum(f => f.Delay));
        var shown = frames.First(f => (age -= f.Delay) < 0);
        int drawX = centerX - _camera.X - shown.OriginX;
        int drawY = feetY - _camera.Y - 68 - shown.OriginY;
        _spriteBatch.Draw(_textures[shown.Image], new Vector2(drawX, drawY), Color.White);
    }

    private void DrawGolluxStatusIcons(int barRightX, int barCenterY)
    {
        if (_mapSession.Id != GolluxData.HeadMap || _bossFlags == 0) return;
        string? name = (_bossFlags & GolluxData.FlagReflect) != 0 ? "gollux_reflect"
            : (_bossFlags & GolluxData.FlagHardSkin) != 0 ? "gollux_hardskin"
            : null;
        if (name == null) return;
        var frames = EffectFrames(name);
        if (frames.Count == 0) return;
        var shown = frames[0];
        var tex = _textures[shown.Image];
        // Anchor directly to the right side of the centered Gollux HUD pill.
        int x = barRightX + 8;
        int y = barCenterY - tex.Height / 2;
        _spriteBatch.Draw(tex, new Vector2(x, y), Color.White);
    }

    private void ApplyMobAction(MobActionEvent e)
    {
        if (!_mobs.TryGetValue(e.Uid, out var m) || m.Hp <= 0) return;
        if (e.Facing != 0) m.FacingRight = e.Facing > 0;
        if (e.Action == "stand") m.DropEffect(); // sent when stage 3 cuts the Zakum body's charge off (the explosion's effect goes with it) and when a bind cancels its jump
        m.SetAction(e.Action);
        if (m.Mob == PrincessNoData.BossMob && PrincessNoData.ActionSfxKey(e.Action) is { Length: > 0 } pnoSfx)
            PlaySfx(pnoSfx);
        else if (PinkBeanData.ActionSfxKey(m.Mob, e.Action) is { Length: > 0 } cpbSfx)
            PlaySfx(cpbSfx);
        if (m.Data.AttackEffects?.FirstOrDefault(w => w.Name == e.Action) is { } eff && eff.Frames.Count > 0)
        {
            foreach (var f in eff.Frames) LoadTexture(f.Image);
            var atk = m.Data.Attacks?.FirstOrDefault(a => $"attack{a.Action}" == e.Action && (a.OneWay == 0 || a.OneWay > 0 == m.FacingRight))
                ?? m.Data.Attacks?.FirstOrDefault(a => $"attack{a.Action}" == e.Action);
            var o = new GameObject();
            // P2 Eyes (9390601) attack5..10 info/effect origins in WZ are shifted +408px relative to ground (head-middle anchor vs ground anchor).
            float effY = m.Mob == GolluxData.P2EyesMob && e.Action is "attack5" or "attack6" or "attack7" or "attack8" or "attack9" or "attack10"
                ? m.Y - 408f
                : m.Y;
            _areaWarnings.Add(o.Add(new AreaWarningArt
            {
                Frames = eff.Frames,
                X = m.X,
                Y = effY,
                Uid = e.Uid,
                FacingRight = m.FacingRight,
                WaitMs = atk?.EffectAfter ?? 0,
                RotateFromDeg = atk?.Type == 7 ? atk.RotateMinAngle : 0,
                RotateToDeg = atk?.Type == 7 ? atk.RotateMaxAngle : 0,
            }));
            _world.AddChild(o);
        }
    }

    private readonly List<AreaWarningArt> _areaWarnings = new(); // pictures that play once at a place: the Zakum body's box and rocks on the ground (T-20261222220533), the explosion's hit on each character it hit

    // The picture of a mob's action appears on the ground (AreaWarningEvent). A mob of another map is not here.
    private void ApplyAreaWarning(AreaWarningEvent e)
    {
        if (!_mobs.TryGetValue(e.Uid, out var m)) return;
        var o = new GameObject();
        var attack = m.Data.Attacks?.FirstOrDefault(a => $"attack{a.Action}" == e.Action);
        _areaWarnings.Add(o.Add(new AreaWarningArt
        {
            Frames = m.Data.AreaWarnings!.First(w => w.Name == e.Action).Frames,
            X = e.X,
            Y = e.Y,
            Uid = e.Uid,
            ClearsOnBind = attack?.ClearAreaWarningOnBind == true,
            Notice = attack?.Speak,
        }));
        _world.AddChild(o);
        if (attack?.Speak is { } speak) _chatWindow.AddSystem($"\"{speak}\""); // the chat line has quotes, the framed prompt none
    }

    // The words of the attack that is coming (WZ speak: the Zakum body's slam), shown in the prompt frame as long as its ground picture stays (unverified: no length found).
    private string? CurrentNotice() =>
        _pnoNoticeLeftMs > 0f && _pnoNotice != null
            ? _pnoNotice
            : _mapSession.Id == CraData.VellumMap && (_bossFlags & CraData.VellumFlagDeepBreathWarn) != 0
                ? CraData.VellumDeepBreathWarning
                : _areaWarnings.LastOrDefault(a => a.Notice != null)?.Notice;

    private void CollectDeadAreaWarnings() => RemoveAreaWarnings(a => a.Owner.Dead);

    private void RemoveAreaWarnings(Func<AreaWarningArt, bool> gone)
    {
        for (int i = _areaWarnings.Count - 1; i >= 0; i--)
            if (gone(_areaWarnings[i]))
            {
                _world.RemoveChild(_areaWarnings[i].Owner);
                _areaWarnings.RemoveAt(i);
            }
    }

    private void DrawAreaWarning(AreaWarningArt a)
    {
        if (a.WaitMs > 0f) return;
        var frame = a.Frames[a.Frame];
        var (x, y) = a.Place;
        var tint = a.FadesOut || a.FadesLast && a.Frame == a.Frames.Count - 1 ? Color.White * Math.Clamp(1f - a.Timer / frame.Delay, 0f, 1f) : Color.White;
        float deg = a.AngleDeg();
        if (deg != 0f)
        {
            // Type 7 (T-20261230002333): the frame turns around its WZ origin (mirrored for the right-facing picture) from RotateFromDeg
            // to RotateToDeg, downwards whatever the facing (a positive angle turns clockwise on screen; the mirrored right-facing
            // picture turns the other way).
            if (!_textures.TryGet(frame.Image, out var turned)) return;
            var (ox, oy) = a.DrawOrigin(frame, turned.Width);
            _spriteBatch.Draw(turned, new Vector2((int)Math.Floor(x) - _camera.X, (int)Math.Floor(y) - _camera.Y), null, tint,
                MathHelper.ToRadians(a.FacingRight ? deg : -deg), new Vector2(ox, oy), 1f,
                a.FacingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            return;
        }
        int drawX = a.FacingRight && _textures.TryGet(frame.Image, out var tex)
            ? SceneMath.FlipDrawX((int)Math.Floor(x), -frame.OriginX, tex.Width)
            : (int)Math.Floor(x) - frame.OriginX;
        DrawTexture(frame.Image, drawX, (int)Math.Floor(y) - frame.OriginY, a.FacingRight, tint: tint);
    }

    // One AI step: snap the pose, face along, go to its place (net: over one server tick, MobArt.MoveTo; the local world steps every frame). A Move only owns the walk poses:
    // every other action (a flinch, a death, a cast, the arms' regen) plays to
    // its end (a move never steals it or mirrors a corpse), but the feet still
    // follow.
    // A move for a view we never saw is dropped, like a hit. A changed
    // action restarts its frames (stand/move counts differ per mob).
    private void ApplyMove(int uid, float x, float y, bool facingRight)
    {
        if (!_mobs.TryGetValue(uid, out var m)) return;
        // A stunned mob stays where it is, so its Moves repeat one place: two of them in a row put it to its idle, and the next Move that goes somewhere puts it back to
        // move. One Move at the same place is not enough (a mob that turns at a wall stands still for one beat and must not flash its idle).
        m.StillMoves = x == m.ToX && y == m.ToY ? m.StillMoves + 1 : 0;
        SyncBound(uid, m, LocalDotSkills(uid)); // a bind (or its end) also shows on this Move: the local world has no events for it
        if (m.Bound || m.Action == "transform") return; // a bound or transforming boss must never slide (no moonwalk)
        if (m.Mob == PinkBeanData.BodyMob && m.Action != m.Idle && m.Action != "move" && m.Action is not ("skill6" or "skillAfter6")) return; // 8820212 must never drift while locked in an attack/skill pose
        m.MoveTo(x, y, _network.Client is { Connected: true } && m.Action is not ("attack9" or "skillAfter7" or "skill4" or "skillAfter4" or "skill6" or "skillAfter6") ? MobWorld.TickMs : 0); // Zakum dive, Princess No and Pink Bean teleport snap immediately instead of sliding
        if (m.Action != m.Idle && m.Action != "move") return; // a playing action owns the pose
        m.FacingRight = facingRight;
        string? pose = m.StillMoves >= 2 && !m.Data.Flies ? m.Idle : m.StillMoves == 0 ? "move" : null; // a flyer hangs in its flight frames: its short stops must not restart them
        if (pose != null && m.Action != pose) m.SetAction(pose);
    }

    // Respawn arrivals for this view (other maps' graves tick too, but their
    // spawns are not ours to show).
    private void ApplySpawns(IEnumerable<MobWorld.Spawn> spawns)
    {
        foreach (var s in spawns)
        {
            if (s.Map != _mapSession.Id) continue;
            ApplySpawnFull(s.Uid, s.Mob, s.X, s.Y, s.MaxHp, s.Hp, s.FacingRight, s.FirstAction, s.RegenElapsedMs);
        }
    }

    // A mob leaving without dying (T-20261222110325): its view goes at once — the same
    // removal a finished death does (MobArt.RemoveView), no death anim. The map check is
    // the caller's (the online pump filters by map; the local tick's lists are this map's).
    private void ApplyMobTake(int uid)
    {
        RemoveAreaWarnings(a => a.Uid == uid);
        MobArt.RemoveView(_mobs, _world, _markStacks, _mobDots, uid);
    }

    // Local mobs (shots and dropped links): a fresh world once per session,
    // then re-list the view (map switches re-list). A killed normal mob
    // re-plants after 2 s; a boss waits 5 min.
    private void StartLocalWorld()
    {
        _localCashDrops.Clear();
        _settings.Rates = GameSettings.Load(_settingsPath).Rates;
        _mapSession.StartLocal(_assetsDir, _settings.Rates, _finalRatio);
        RefreshLocalMobs();
    }

    private void RefreshLocalMobs()
    {
        ClearMobs();
        ClearDrops();
        DropNumbers();
        DropFx();
        _mapSession.EnterLocalMap();
        if (_mapSession.Id == GolluxData.HeadMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null
            && _mapSession.Local.GolluxOf(GolluxData.HeadMap) is { } gf)
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, gf.BossMobId, gf.Phase, Stacks: gf.Stacks, PhaseLeftMs: gf.P3LeftMs), 0));
        else if (_mapSession.Id == CraData.PierreMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null
            && _mapSession.Local.PierreFightOf(CraData.PierreMap) is { } pf)
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, pf.PrimaryMobId, pf.Phase), 0));
        else if (_mapSession.Id is CraData.VonBonMap or CraData.VonBonRealmMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            var vb = _mapSession.Local.VonBonFightOf(CraData.VonBonMap);
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, vb != null ? CraData.VonBonBossMob : 0, vb?.Phase ?? 0, BossFlags: vb?.BossFlags ?? 0), 0));
        }
        else if (_mapSession.Id == CraData.QueenMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            var qf = _mapSession.Local.QueenFightOf(CraData.QueenMap);
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, qf?.FaceMobId ?? 0, qf?.Phase ?? 0, BossFlags: qf != null ? CraData.QueenFlagReactorHidden : (byte)0), 0));
        }
        else if (_mapSession.Id == CraData.VellumMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            var vf = _mapSession.Local.VellumFightOf(CraData.VellumMap);
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, vf != null ? CraData.VellumBossMob : 0, vf?.Phase ?? 0, BossFlags: vf?.BossFlags ?? 0), 0));
        }
        else if (CygnusData.IsBattleOrBanishMap(_mapSession.Id) && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            int bossId = _mapSession.Local.IsCygnusBossAlive ? CygnusData.BossMob : 0;
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, bossId, bossId != 0 ? 1 : 0), 0));
        }
        else if (PrincessNoData.IsWaitingOrBattleMap(_mapSession.Id) && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            int bossId = _mapSession.Local.IsPrincessNoBossAlive ? PrincessNoData.BossMob : 0;
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, bossId, bossId != 0 ? 1 : 0), 0));
        }
        else if (PinkBeanData.IsBattleOrBanishMap(_mapSession.Id) && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            var cpb = _mapSession.Local.PinkBeanFightOf(_mapSession.Id);
            int bossId = cpb?.BossMobId ?? 0;
            int stage = cpb?.BossStage ?? 0;
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, bossId, stage), 0));
        }
        else if (_mapSession.Id == PapulatusData.BattleMap && _mapSession.Local!.JoinRoom(_mapSession.Id, 0) != null)
        {
            var cpap = _mapSession.Local.PapulatusFightOf(_mapSession.Id);
            int bossId = cpap?.BossMobId ?? 0;
            int stage = cpap?.BossStage ?? 0;
            ApplyBossState(_mapSession.Local.StateFor(new BossStateEvent(_mapSession.Id, bossId, stage, BossFlags: cpap?.BossFlags ?? 0), 0));
        }
        foreach (var s in _mapSession.Local!.MobsOn(_mapSession.Id))
            ApplySpawnFull(s.Uid, s.Mob, s.X, s.Y, s.MaxHp, s.Hp, s.FacingRight, s.FirstAction, s.RegenElapsedMs);
        foreach (var d in _mapSession.Local!.DropsOn(_mapSession.Id))
            ApplyDropSpawn(d.Uid, d.X, d.Y, d.FromX, d.FromY, d.Tab, d.Kind, d.Id, d.Count, d.Amount, false, d.State == null ? null : EquipEnhance.Decode(d.State), d.Owner); // a dropped piece keeps its enhancement across a map change
    }
}
