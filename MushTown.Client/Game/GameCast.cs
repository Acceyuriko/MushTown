using MushTown.Shared;

namespace MushTown.Client;

// Casting: a key to a skill, the checks of one cast (level, MP, cooldown), each kind of cast with its pose, its lock and its message to the server.
public partial class MushTownGame
{
    // The time scale of a swing or cast, read from the panel's attack speed stage (so a buff or a potion that
    // changes the stage needs nothing more).
    private float AttackScale() => (float)StatTables.DelayScale(_stats.Value(StatKey.ATTACK_SPEED));

    // Swings and damaging casts need a judge: net play sends, the local
    // world strikes right here. The disconnect frame has neither yet.
    private bool HasJudge() => (_network.Client != null && _network.Client.Connected) || _localWorld != null;

    // One cast's client-side checks: learned, level, MP, cooldown. A skill stands at its max level when the character's job has it.
    // CLI sessions carry no character (no pools), so they cannot cast, like potions.
    private bool TryPayWzSkill(WzSkillData wz) => TryPayWzSkill(wz, WzLv(wz), wz.SkillId);

    // The same pay at a level and a cooldown id of their own: Erda Fountain is hidden (no job page), stands at the Erda Shower node level and
    // shares Erda Shower's cooldown.
    private bool TryPayWzSkill(WzSkillData wz, int level, int cooldownId)
    {
        return _skillCost.Pay(_save?.Slots[_slot], wz, level, _fighter.Cooldowns, (int)_stats.IntValue(StatKey.MP_COST_PCT), CharaPassives(), cooldownId, Skip()); // the passives carry the cooldown cut of the hyper passives
    }

    // The Inner Ability's Cooldown Skip chance of the character with the client's dice (a fixed seed in a --shot): every cast that starts a cooldown passes it on.
    private CooldownSkip Skip() => new((int)_stats.IntValue(StatKey.COOLDOWN_SKIP_PCT), _rng, CdrSeconds);

    // The Cooldown Reduction seconds of the panel: every cooldown a cast starts is cut by them (SkillCost.CutMs), and the countdown's whole time with it (HudSkill.TimerOf).
    private int CdrSeconds => (int)_stats.IntValue(StatKey.CDR_SECONDS);

    private long _skillNoticeAt; // when the last notice of a refused skill ("has no effect yet", "needs Ifrit") was shown

    // A notice of a skill that was refused, at most once a second (a held key and a macro both come here).
    private void SkillNotice(string text)
    {
        if (Environment.TickCount64 - _skillNoticeAt < 1000) return;
        _skillNoticeAt = Environment.TickCount64;
        LogEvent(text);
    }

    // One skill, whatever its shape: the binding table only says which skill
    // fired; the conditions stay here (the old per-key branches, id-keyed).
    private void CastSkill(int id)
    {
        if (_wzSkills.TryGetValue(id, out var blink) && blink.Traits.HasFlag(SkillTraits.Blink)) // no skill id in the branch: the trait says it
        {
            CastBlink(blink);
            return;
        }
        if (_wzSkills.TryGetValue(id, out var rope) && rope.Traits.HasFlag(SkillTraits.RopeLift)) // Rope Lift: the trait says it, no id in the branch
        {
            CastRopeLift(rope);
            return;
        }
        switch (id)
        {
            case WzSkillData.ErdaShower when _downNow: // the WZ text: the skill key with the down arrow summons the Erda Fountain
                CastFountain(_wzSkills[id], _wzSkills[WzSkillData.ErdaFountain]);
                return;
            case WzSkillData.Teleport:
                CastTeleport(_wzSkills[id]); // the only skill that may fire during a swing or a cast, and on a ladder or rope (the user's rule)
                return;
            default:
                if (_wzSkills.TryGetValue(id, out var wz))
                {
                    if (wz.Traits.HasFlag(SkillTraits.NoEffectYet)) // a registered skill whose effect is not made: say so, no MP, no cooldown
                    {
                        SkillNotice($"{wz.Name} has no effect yet.");
                        return;
                    }
                    if (wz.Traits.HasFlag(SkillTraits.NeedsIfrit) && !_summonFx.Any(s => s.Attacker == MyId && s.Skill == WzSkillData.Ifrit && !s.Owner.Dead)) // Elemental Fury: no Ifrit up, no cast, no MP, no cooldown
                    {
                        SkillNotice($"{wz.Name} can only be used when Ifrit is summoned.");
                        return;
                    }
                    if (_fighter.SwingDrops(wz)) return; // the user's rule: a swing drops every buff and toggle skill (cast, switch on, switch off); a macro waits for the swing instead (MacroRun.Step)
                    if (wz.Traits.HasFlag(SkillTraits.Toggle)) // a toggle skill (Mana Overload, Inferno Aura): the key turns it on or off, in any pose, on the ground, a rope or in the air
                    {
                        ToggleSkill(wz);
                        return;
                    }
                    // A damage skill casts, a buff casts its shield (Elemental Adaptation: the layers left, or the cooldown after them, keep a held key from recasting it) or its clock (Epic Adventure: its cooldown does);
                    // a passive (a bound Meditation of an old save too) and the move Mana Wave are ignored.
                    if (wz.Kind == WzSkillData.KindActive && wz.Common.ContainsKey("damage") && _mover.Climb == null
                        && _fighter.AttackLock <= 0 && HasJudge() && (!wz.Traits.HasFlag(SkillTraits.PoolTotem) || SceneMath.GroundBelow(_map.Footholds, (int)ToxinPoolLayout.TotemX(_mover.X, _mover.FacingRight), (int)_mover.Y) != null) && TryPayWzSkill(wz)) // a totem needs floor under it, in front of the caster (the server puts it there): no floor, no cast and no MP
                        CastWzActive(wz);
                    else if (wz.Kind == WzSkillData.KindBuff)
                        CastBuff(wz);
                    return;
                }
                return;
        }
    }

    // Teleport: the direction keys of this frame decide (_upNow/_downNow/_dirNow: a key pressed together with the
    // Teleport key in one frame counts; the macro cast reads the same fields). Up or Down is the vertical jump (the y
    // field, Up wins over Down, and over Left/Right), Left or Right the horizontal one (the x field). No direction key
    // held: nothing happens (no cast, no MP, no cooldown, no effect). The landing is TeleportRules' (wall first, then the
    // platform); a refused landing costs no MP. It works in the middle of a swing or another cast (the attack lock only
    // holds the pose) and on a ladder or rope: the landing is the same, and the feet leave the ladder (PlayerMover.Land).
    // The feet move at once and the pose stays as it was (WZ has no action node). The cooldown (teleportCooltime, 480 ms) is checked by TryPayWzSkill: while it runs nothing moves,
    // nothing is paid and no effect plays. The server learns the new place first, so the others see the effect where we land.
    // Teleport Mastery (a passive, always on) strikes at the landing: see CastTeleportMastery.
    private void CastTeleport(WzSkillData wz)
    {
        var (horizontal, vertical) = WzSkillStats.TeleportReach(_wzSkills); // Teleport's distances plus Teleport Boost's
        var land = TeleportRules.ForKeys(_map, _mover.X, _mover.Y, _upNow, _downNow, _dirNow, horizontal, vertical);
        if (land is not { } to || !TryPayWzSkill(wz)) return;
        if (_mover.Climb != null && !_upNow && !_downNow) _mover.FacingRight = _dirNow > 0; // the facing does not follow the keys on a ladder: turn to the cast
        _mover.Land(to.X, to.Y, to.Ground);
        RecoverPets(); // a Teleport leaves the pets behind: they are put beside him where he lands
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected)
        {
            _network.SendState(_mapId, _mover.X, _mover.Y, Net.ActionCode(_mover.Action), (byte)_frame, _mover.FacingRight, OwnFaded, _death.Dead);
            _network.SendSkillCast(wz.SkillId, 0);
        }
        if (WzLv(_wzSkills[WzSkillData.TeleportMastery]) > 0) CastTeleportMastery();
    }

    // Blink (WZ 400001007): the usual pay (hpCon 100 HP, cooldown 20 s) and then one of two moves. On the ground: a random spot on any floor
    // (BlinkRules.RandomLanding; no spot, no pay). In the air: no teleport; it hovers at once for the child's WZ time seconds
    // (AirMovement.Float hover: the height is held, the Left/Right drift moves it slowly, and letting a held direction key go ends it;
    // see Blink.cs). It works mid-swing and on a ladder like Teleport (the landing leaves the ladder). The cast effect is the child's frames,
    // saved as this skill's effect; the server learns the new place first (the others see the effect there).
    private void CastBlink(WzSkillData wz)
    {
        if (_mover.Ground == null && _mover.Climb == null)
        {
            if (!_air.CanFloat) return;
            var child = wz.Children.Single(c => c.SkillId == WzSkillData.BlinkFloat);
            if (!TryPayWzSkill(wz)) return;
            int lv = WzLv(wz);
            _air.Float(MushTown.Skills.Blink.FloatSeconds(child, lv), 0f, 0f, action: "jump", holdByJump: false, hover: true);
            SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
            if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, 0);
            return;
        }
        var land = BlinkRules.RandomLanding(_map, Random.Shared);
        if (land is not { } to || !TryPayWzSkill(wz)) return;
        _mover.Land(to.X, to.Y, to.Ground);
        RecoverPets(); // a Blink leaves the pets behind: they are put beside him where he lands
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected)
        {
            _network.SendState(_mapId, _mover.X, _mover.Y, Net.ActionCode(_mover.Action), (byte)_frame, _mover.FacingRight, OwnFaded, _death.Dead);
            _network.SendSkillCast(wz.SkillId, 0);
        }
    }

    // Teleport Mastery (WZ 2111007): at the landing, the mobs in its box take its damage, are stunned (WZ subProp, time) and get its DoT. It is a trigger of
    // Teleport: no key, no body pose, no MP of its own (the WZ text says "instead of consuming extra MP"; the extra y MP of its numbers line is not charged, 未核实), no cooldown.
    // The judge is the server (it learns the cast after the new State) or the local world, like every cast. It is always on, so it draws no cast effect (see SpawnCastFx).
    private void CastTeleportMastery()
    {
        var wz = _wzSkills[WzSkillData.TeleportMastery];
        int pct = (int)wz.Value("damage", wz.MaxLevel);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, pct);
        else if (_localWorld != null)
        {
            foreach (var h in _localWorld.SkillStrike(_mapId, _mover.X, _mover.Y, _mover.FacingRight, Random.Shared, CurrentBuild(), wz.SkillId, pct))
                ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
            DrainDrops(_localWorld);
        }
    }

    // Mana Wave (WZ 2001011) has no key of its own: Jump pressed with Up held boosts (mpCon MP), on the ground (instead of
    // the plain jump) or in the air; Jump pressed again in the air without Up slows the fall for as long as it is held, up
    // to time seconds (the child 2001012, mpCon MP, paid once when it starts). Each once per airtime (AirMovement). Like the
    // other skills (but Teleport) it does not fire during a swing or on a ladder.
    // The poses: the boost plays WZ manaWave (alert frame 2 for 30 ms, then the jump pose) and the slow fall WZ manaWaveFloat
    // (fly frame 0), see PoseFrame. The slow fall has no message of its own: its bubble (specialAffected) and its end
    // (special) are drawn by every client from the State messages, the bubble while the action is fly and the end when it
    // turns into a jump. The boost effect goes by SkillCast.
    // Unverified (the WZ gives no unit): y 1200 is taken as the take-off speed in px per second (a peak of y^2 / 2 / gravity
    // = 400 px, the plain jump is 75); the child's u 25 as how fast the fall speeds up (px per second squared) and v 95 as
    // the fastest fall (px per second); time 5 is seconds. w 180 is not used.
    private void UpdateManaWave(bool freshAlt, bool up)
    {
        if (!freshAlt || _mover.Climb != null || _fighter.AttackLock > 0 || !_wzSkills.TryGetValue(WzSkillData.ManaWave, out var wave)) return;
        if (up)
        {
            if (!_air.CanBoost || !TryPayWzSkill(wave)) return;
            _air.Boost((float)wave.Value("y", wave.MaxLevel));
            PlaySfx("jump");
            SpawnCastFx(wave.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
            if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wave.SkillId, 0);
            return;
        }
        var chara = _save?.Slots[_slot];
        if (!_air.CanFloat || chara == null || !JobSkills.Has(chara.Job, wave.SkillId)) return;
        EnsureSkillFramesLoaded(WzSkillData.ManaWave); // the slow fall's bubble and end live in the child: bring them up if the loader has not
        var hold = FloatWz;
        int lv = wave.MaxLevel; // the skill stands at its max level; the child has no level of its own to learn
        if (!_skillCost.Pay(chara, hold, lv, _fighter.Cooldowns, skip: Skip())) return;
        _air.Float((float)hold.Value("time", lv), (float)hold.Value("v", lv), (float)hold.Value("u", lv), bubble: true);
    }

    // A paid WZ damage cast: the pose is a weapon swing (a skill with Script plays its steps) and its lock is that
    // pose's time x the attack speed scale, like a basic swing. The cast-time pct is the skill's damage at its level. The judge is the
    // local world or the server (rectangle and segments, MobWorld.WzStrike). A skill with a ball judges when the
    // ball arrives: the local world hands the ball out here and the hits later through its tick; the server sends
    // the ball to everyone (Net.Ball) and the hits later as MobHit.
    private void CastWzActive(WzSkillData wz)
    {
        PayToggleCast(wz);
        string action = RollSwing();
        if (wz.Script.Count > 0) _script.Start(wz.Script);
        _fighter.StartAttack(wz.Script.Count > 0 ? wz.Script.Sum(s => s.DelayMs) : Delays(action, Chara?.Skin ?? 0).Sum(), AttackScale());
        PlaySfx(SwingKey());
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        SendWzCast(wz);
    }

    // Erda Fountain: the Erda Shower key with Down. It shares Erda Shower's level (the fountain has no node) and cooldown, pays WZ hpCon 100,
    // plays the same 5thErdaShower body action and sends the fountain's own id: the server puts the fixed summon in front of the caster.
    private void CastFountain(WzSkillData shower, WzSkillData fountain)
    {
        if (_mover.Climb != null || _fighter.AttackLock > 0 || !HasJudge()) return;
        int level = WzLv(shower);
        float x = fountain.SummonX(_mover.X, _mover.FacingRight);
        if (level <= 0 || SceneMath.GroundBelow(_map.Footholds, (int)x, (int)_mover.Y) == null) return;
        if (!TryPayWzSkill(fountain, level, shower.SkillId)) return;
        string action = RollSwing();
        var script = fountain.Script.Count > 0 ? fountain.Script : shower.Script;
        if (script.Count > 0) _script.Start(script);
        _fighter.StartAttack(script.Count > 0 ? script.Sum(s => s.DelayMs) : Delays(action, Chara?.Skin ?? 0).Sum(), AttackScale());
        PlaySfx(SwingKey());
        SpawnCastFx(fountain.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        int pct = (int)fountain.Value("damage", level);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(fountain.SkillId, pct);
        else if (_localWorld != null)
        {
            foreach (var h in _localWorld.SkillStrike(_mapId, _mover.X, _mover.Y, _mover.FacingRight, Random.Shared, CurrentBuild(), fountain.SkillId, pct))
                ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
            SpawnLaunches(_localWorld);
            ApplyWorldFx(_localWorld);
            DrainDrops(_localWorld);
        }
    }

    // The cast message of a WZ damage skill to the judge: the server (net play) or the local world (the cast, its balls and its hits).
    private void SendWzCast(WzSkillData wz)
    {
        int pct = (int)wz.Value("damage", CurrentBuild()); // the level of the caster's Build (a V skill: its node's level)
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, pct);
        else if (_localWorld != null)
        {
            foreach (var h in _localWorld.SkillStrike(_mapId, _mover.X, _mover.Y, _mover.FacingRight, Random.Shared, CurrentBuild(), wz.SkillId, pct))
                ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
            SpawnLaunches(_localWorld);
            ApplyWorldFx(_localWorld);
            DrainDrops(_localWorld);
        }
    }

    // A cast of a skill whose WZ skillList names a toggle skill that is on (Mana Overload) pays that toggle's extra MP: its percent of the max MP, rounded down (SkillDef.ListedCastMpPct), on top of the skill's own MP. Not enough MP
    // turns the toggle off and the cast goes without it (the Build is sent first, so the judge sees it off; the same as Inferno Aura at a payment it cannot make).
    private void PayToggleCast(WzSkillData wz)
    {
        foreach (int id in _fighter.PayListedCast(_save!.Slots[_slot]!, wz, _wzSkills, MaxMpNow(), WzLv))
            SkillNotice($"{_wzSkills[id].Name} turned off: not enough MP.");
        SyncArcaneBuild();
    }

    // A toggle skill's key (SkillTraits.Toggle: Inferno Aura): off turns on when the first second's MP is there (Fighter.Toggle pays it), on turns off. It needs a judge to turn on (a pulse is a cast).
    // Turning off plays the end art of the aura. The state is the player's own (Fighter.Toggles): a map change keeps it, entering the cash shop turns it off (EnterCashShop), and it holds still while the character is dead (UpdateWorld).
    private void ToggleSkill(WzSkillData wz)
    {
        bool wasOn = _fighter.Toggles.ContainsKey(wz.SkillId);
        if (_death.Dead || !wasOn && !HasJudge()) return;
        if (!_fighter.Toggle(_save?.Slots[_slot], wz, WzLv(wz), Skip()))
        {
            if (!wasOn && WzLv(wz) > 0 && _fighter.Cooldowns.GetValueOrDefault(wz.SkillId) > 0) SkillNotice($"{wz.Name} cannot be turned on while it is cooling down."); // the cooldown is the only reason a learned toggle is refused
            return;
        }
        PlaySfx("buff");
        StartCastPose(wz); // turning it on and turning it off both pose
        if (wasOn) SpawnAuraEnd(wz);
        if (!wz.Common.ContainsKey("subTime")) // a toggle with no pulse (Mana Overload) shows its cast effect when it is turned on and again when it is turned off (未核实: WZ does not say which art is for off; the same set plays, see ManaOverload.cs), and the others see it
        {
            SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
            if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, 0);
        }
        SyncArcaneBuild(); // the judge learns the switch: the Build carries it
    }

    // The toggles that are on, one step: the MP they pay, the pulses that came due and the ones the MP ran out for (their aura goes out).
    private void UpdateToggles(float dtMs)
    {
        _fighter.TickToggles(dtMs, _save?.Slots[_slot], _wzSkills);
        foreach (int id in _fighter.PulsesDue) PulseToggle(_wzSkills[id]);
        foreach (int id in _fighter.TogglesEnded) SpawnAuraEnd(_wzSkills[id]);
    }

    // One pulse of a toggle skill that is on: its burst plays here and on the others' screens (the cast message), and the server judges the box.
    private void PulseToggle(WzSkillData wz)
    {
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        SendWzCast(wz);
    }

    // A buff cast: a timed buff (SkillTraits.TimedBuff, Epic Adventure) starts its clock, any other buff is a shield (Elemental Adaptation).
    private void CastBuff(WzSkillData wz)
    {
        if (wz.Traits.HasFlag(SkillTraits.TimedBuff)) CastTimedBuff(wz);
        else CastShield(wz);
    }

    // Epic Adventure (the WZ party buff, a self buff here): a paid cast starts the cooldown and the clock (Fighter.TryCastTimedBuff); the damage % it gives is read from the clock by RefreshStats (SyncArcaneBuild sends the new Build
    // to the server when a clock starts or ends). WZ has no body action: Epic Adventure plays no pose and holds no lock (the other two buff skills, Mana Overload and Ethereal Form, do play their WZ action, without a lock: StartCastPose). The cast effects play and the others see them (SkillFx relay).
    private void CastTimedBuff(WzSkillData wz)
    {
        var chara = _save?.Slots[_slot];
        if (!_fighter.TryCastTimedBuff(_skillCost, chara, wz, WzLv(wz), CharaPassives(), (int)_stats.IntValue(StatKey.BUFF_DURATION_PCT), Skip()))
        {
            if (WzLv(wz) > 0 && chara != null && _fighter.Cooldowns.GetValueOrDefault(wz.SkillId) <= 0 && wz.Common.ContainsKey("hpCon") && chara.Hp <= wz.Value("hpCon", WzLv(wz))) SkillNotice($"{wz.Name} needs more than {wz.Value("hpCon", WzLv(wz))} HP."); // a timed buff that costs HP is refused with the HP not above its cost
            return;
        }
        PlaySfx("buff");
        StartCastPose(wz); // a cast and a return both pose
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, 0);
    }

    // The WZ body action of a buff that does not lock (WZ 5thOverloadMana, 5thEtherealForm: from the skill's Script): it plays once, on the plain time (no attack speed),
    // in the place of the stand only (standing on the ground with no Left/Right held): a direction key, a jump, a rope or ladder (still or climbing), prone and a swing cover it, and the feet are never held (no AttackLock). The State carries the action and the frame, so the others see it.
    private void StartCastPose(WzSkillData wz)
    {
        if (wz.Script.Count > 0) _castPose.Start(wz.Script);
    }

    // Before the mover steps: the pose runs on, and the mover is told the action to show in the place of the stand.
    private void StepCastPose(float dtMs)
    {
        if (_castPose.Active)
        {
            _castPose.Tick(dtMs);
            if (_castPose.Done) _castPose.Clear();
        }
        _mover.PoseAction = _castPose.Active ? _castPose.Current.Action : null;
    }

    // After the mover stepped: it showed something else than the pose (a step, a jump, a swing...): the pose is over for good, standing again does not bring it back.
    private void EndCastPoseIfCovered()
    {
        if (_castPose.Active && _mover.Action != _castPose.Current.Action) _castPose.Clear();
    }

    // Elemental Adaptation (the WZ buff): a paid cast gives the shield its layers (WZ y: how many statuses it blocks), refused while layers
    // remain. No timer, and the cast starts no cooldown: the last layer spent does (Fighter.TryBlockStatus). Its resistances are always on, so
    // there is no build to push. Both cast layers play and the others see them (SkillFx relay); the layers are only ours, like the buff bar.
    private void CastShield(WzSkillData wz)
    {
        var chara = _save?.Slots[_slot];
        if (!_fighter.TryCastShield(_skillCost, chara, wz, WzLv(wz))) return;
        _script.Start(wz.Script); // the cast poses WZ elementalAdaptingFP and locks the character for it, like a swing
        _fighter.StartAttack(wz.Script.Sum(s => s.DelayMs), AttackScale());
        PlaySfx("buff");
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, 0);
    }

    // A status was put on the character: the shield blocks it when it has a layer and the MP (no game caller yet: no status exists; the
    // shots and the tests call it). A block plays the block art here and on the other screens, pays 2% of the max MP and spends a layer.
    private bool BlockStatus()
    {
        var wz = _wzSkills[WzSkillData.ElementalAdaptation];
        if (_save?.Slots[_slot] is not { } chara || !_fighter.TryBlockStatus(chara, wz, WzLv(wz), (int)MaxMpNow(), Skip())) return false;
        SpawnBlockFx(wz, _mover.X, _mover.Y, _mover.FacingRight);
        if (_network.Client != null && _network.Client.Connected) _network.SendSkillCast(wz.SkillId, Net.BlockPct);
        return true;
    }

    // The level of a WZ skill the character stands at: 0 when the character's job does not have it; a V skill stands at the level of its V Matrix node (0: it cannot be cast, SkillCost.Pay), any other at its effective level (LevelAt: a combatOrders skill stands at 31 while Decent Combat Orders' node has a level, so its MP/cooldown read the same level the tooltip shows).
    private int WzLv(WzSkillData wz)
    {
        if (_save?.Slots[_slot] is not { } chara || !JobSkills.Has(chara.Job, wz.SkillId)) return 0;
        var (orders, passive) = LevelBonuses(chara);
        return wz.VSkill ? NodeLevelOf(wz) : wz.LevelAt(orders, passive);
    }

    // The level of the V Matrix node of a V skill or a boost skill (the character's save: the Build carries the same number to the server; a boost skill's node does not raise it, it gives its numbers: BoostSkill.Expand).
    private int NodeLevelOf(WzSkillData wz) => _save?.Slots[_slot] is { } chara ? wz.Boost ? VMatrix.BoostLevel(chara, wz.SkillId) : VMatrix.SkillLevel(chara, wz.SkillId) : 0;

    // Infinity's 5 s tick: restore WZ s percent of each pool (only a Fire/Poison Mage with the skill has it).
    private void PayoutInfinity()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null || chara.Job != StatTables.FirePoisonMage || !_wzSkills.ContainsKey(WzSkillData.Infinity)) return;
        Progression.RestorePercent(chara, MaxHpNow(), MaxMpNow(), WzSkillStats.Infinity(_wzSkills));
    }

    // The Familiar bonus tick (every job, no skill needed): FamiliarBonus.RegenPct of the own Max HP and Max MP, capped at the max. It adds to Infinity's recovery and to nothing else
    // (the game has no other recovery over time).
    private void PayoutFamiliar()
    {
        if (_save?.Slots[_slot] is { } chara) Progression.RestorePercent(chara, MaxHpNow(), MaxMpNow(), FamiliarBonus.RegenPct);
    }

    // The character's frame as the WZ poses of Mana Wave show it: the boost is alert frame 2 (in the air alert is only that pose) and the
    // slow fall is fly frame 0, held; Rope Lift's rise holds rope frame 0 (WZ DKropeConnect1). Every other pose keeps its own frame. Peers get this frame in the State message.
    private int PoseFrame(string action, int frame) =>
        action == "fly" || action == "rope" && _ropeLift ? 0 : action == "alert" && _mover.Ground == null ? 2 : frame;

    // Ctrl is a weapon swing: no weapon in hand means no swing at all.
    // The swing is rolled from the pool of the appearance: cash weapon first, then gear.
    private string RollSwing()
    {
        _script.Clear(); // a swing or a cast that plays a script starts it right after
        return _swing.Roll(Progression.SwingPool(Chara, _items));
    }
}
