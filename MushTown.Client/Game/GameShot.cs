using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Shot staging: frozen local worlds for --hit/--skill/--drop/--dmg/--hurt/--hurtblink/--hurtmiss/--hurtpre/--teleport/--aiticks.
public partial class MushTownGame
{
    // Shot mode: a frozen local world. --hit plants the player mid-swing next
    // to the first mob and lands one real strike (numbers and all); --skill
    // poses a skill at lv 1: a buff casts for real (loop + timer, no mobs
    // needed), a damage skill freezes mid-effect with judged hit sparks, a
    // utility (leap) only poses its effect and judges nothing.
    private void SetupShotMobs()
    {
        (_shakeOn, _ownFxPct, _otherFxPct) = (!_shot.NoShake, _shot.OwnFx, _shot.OtherFx); // a shot takes these from the command line, not from the saved settings
        // Direct --map shots skip EnterMap and read textures lazily, but still need frame metadata.
        BossPreloadCatalog.ForMap(_mapSession.Id)?.BattleImages?.Invoke(this);
        StartLocalWorld();
        if (_mapSession.Local!.JoinRoom(_mapSession.Id, 0) is { } room) // a boss battle map: its timer and death count boxes show (--aiticks runs the time down)
        {
            if (_shot.Deaths >= 0) room.Deaths[0] = _shot.Deaths;
            ApplyBossState(new BossStateEvent(_mapSession.Id, 0, 0));
        }
        PoseCraC4Shot();
        PoseCraC3Shot();
        PoseCraC5Shot();
        PoseCraC6Shot();
        PoseCygnusC2Shot();
        PosePrincessNoShot();
        PosePrincessNoP3Shot();
        PosePrincessNoP4Shot();
        PosePrincessNoP5Shot();
        PosePinkBeanP2Shot();
        PosePinkBeanP3Shot();
        PosePinkBeanP4Shot();
        PosePapulatusShot();
        PosePapulatusMarkShot();
        PoseMultiSlotShot();
        PoseCraR5Shot();
        PoseCraC7Shot();
        if (_screen == Screen.Game)
        {
            PoseMedalShot();
            PoseMedalUiShot();
            PoseChairBagShot();
            PoseChairSitShot();
        }
        PoseUserEffectShot();
        if (_shot.BossKill) ShotKillBoss();
        if (_shot.BossCharge >= 0) ShotBossCharge(_shot.BossCharge);
        if (_shot.BossBody is { } move) ShotBossBody(move.Move, move.Ms);
        foreach (var m in _mobs.Values)
            if (m.Spine == null) InitBodyWidth(m); // the shot poses skills before its first world draw
        if (_shot.EyeFade is { } eyePct && _mapSession.Reactors.Count > 0) // the staged eaten-Eye shadow (the live fade ticks in SacrificeShadow.Update)
        {
            var altar = _mapSession.Reactors[0].Reactor;
            var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, altar.X, altar.Y)
                ?? throw new InvalidDataException("--eyefade: no ground under the altar");
            SpawnSacrificeShadow(ItemData.EyeOfFire, altar.X, SceneMath.FootholdY(ground, altar.X));
            _sacrificeShadows[^1].ElapsedMs = SacrificeShadow.FadeMs * (100 - eyePct) / 100f;
        }
        if (_shot.EyeThrow && _mapSession.Reactors.Count > 0) // the staged Eye mid-throw (the live fade starts only when it lands)
        {
            var altar = _mapSession.Reactors[0].Reactor;
            var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, altar.X, altar.Y)
                ?? throw new InvalidDataException("--eyethrow: no ground under the altar");
            var o = new GameObject();
            float gy = SceneMath.FootholdY(ground, altar.X);
            _eyeThrows.Add(o.Add(new EyeThrow { Tab = "etc", ItemId = ItemData.EyeOfFire, Count = 1, FromX = altar.X, FromY = gy, X = altar.X, Y = gy, ElapsedMs = DropArt.FallMs / 2f }));
            _world.AddChild(o);
        }
        if (_shot.Screen == "settingsrates") _mapSession.Local!.Rates = WorldRates.Default;
        if (_shot.Job != 0) { _save ??= new SaveData(); (_save.Slots[_slot] ??= DemoChara()).Job = _shot.Job; } // --job on a stat shot: the demo plays that class
        if (_shot.CdSkip > 0) _save!.Slots[_slot]!.AbilityLines = new List<AbilityLine> { new() { Kind = AbilityKind.CooldownSkip, Value = _shot.CdSkip, Grade = PotentialGrade.Legendary } };
        if (_shot.Cdr > 0) // --cdr: a hat with a Cooldown -N sec line (the demo bag has no hat)
        {
            var chara = _save!.Slots[_slot]!;
            var hat = chara.NewPlainPiece(ItemData.StarterHat);
            hat.Enhance = new EquipEnhance { Grade = PotentialGrade.Legendary, Potential = new() { new(StatKey.CDR_SECONDS, StatValueType.FLAT, _shot.Cdr, 4) } };
            Inventory.AddPiece(chara, hat);
            Progression.WearPiece(chara, hat.Uid, _items);
        }
        PoseVLevel();
        if (_shot.Aim > 0) _combat.Fighter.ArcaneStacks = _shot.Aim; // the demo stack count shows in the buff bar (no hit needed)
        RefreshStats();
        if (_shot.Screen == "stat200" || (_shot.Screen == null && _shot.Job != 0)) ClampPoolsToMax(); // shots never update: the new character's first frame is done here
        if (_shot.BossMob != 0) { PoseBossMob(); return; } // a staged Spine mob in the map, with no world tick
        if (_shot.Timers >= 0) PoseTimers();
        if (_shot.Mark > 0) { PoseMarks(); return; } // --mark: pose the stacks over a mob, no cast
        if (_shot.Hit && _shot.DmgSkin is { } hitSkin) Chara!.DamageSkin = hitSkin; // --dmgskin: the --hit number reads the demo's own skin
        if (_shot.Dmg > 0)
        {
            var num = TakeNumber();
            num.Text = _shot.Dmg.ToString();
            num.Skin = _shot.DmgSkin ?? 0;
            num.Crit = _shot.Crit;
            num.X = _mover.X;
            num.Y = _mover.Y - 90;
        }
        if (_shot.Screen == "death")
        {
            _save ??= new SaveData();
            _save.Slots[_slot] ??= DemoChara();
            var dead = _save.Slots[_slot]!;
            if (!_shot.Peer) dead.Hp = 0;
            if (_shot.Wear) // the demo bag has no hat: --wear also puts the Pilgrim Hat on, to prove the head gear stays on the ghost
            {
                var hat = dead.NewPlainPiece(1000025);
                Inventory.AddPiece(dead, hat);
                Progression.WearPiece(dead, hat.Uid, _items);
            }
            int age = _shot.Flyms > 0 ? _shot.Flyms : 5000;
            if (_shot.Peer)
            {
                ShowCasterAsPeer();
                var peer = _remotes[2];
                ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, peer.X, peer.Y, peer.Action, peer.Frame, peer.FacingRight, Dead: true));
                for (int left = age; left > 0; left -= 16) peer.Update(Math.Min(16, left) / 1000f);
            }
            else
            {
                Die();
                ApplyWorldFx(_mapSession.Local!); // a boss room tells the count this death left: the popup goes by it
                if (_shot.Flyms == 0)
                    for (int i = 0; i < 5; i++) _combat.Death.Tick(1000f); // keep the original resting pose
                else
                    for (int left = age; left > 0; left -= 16) _combat.Death.Tick(Math.Min(16, left));
                if (_shot.Revive) Revive();
            }
            if (_shot.Flyms > 0) _timeMs = age;
            SnapCamera();
            return;
        }
        SetupShotQuests(); // quest/talk screens run the real accept/open path (other shots no-op)
        if (_shot.Wear) // --wear runs the real WearPiece path on the demo (plain shots grow one, like --skill buffs)
        {
            _save ??= new SaveData();
            var chara = _save.Slots[_slot] ??= DemoChara();
            // The demo bag holds one item per slot: the doll wears them all.
            var pieces = chara.GearBag!.Where(p => p != null).Select(p => p!);
            if (!string.IsNullOrEmpty(_shot.WearOnly))
            {
                var slots = _shot.WearOnly.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                pieces = pieces.Where(p => _items.TryGetValue(p.ItemId, out var data) && data.Slot != null && slots.Contains(data.Slot));
            }
            foreach (var piece in pieces.ToList())
                Progression.WearPiece(chara, piece.Uid, _items);
            RefreshStats();
            BuildStatScene(); // the Character Info portrait shows the worn items: bake them in
        }
        bool wzSkill = _wzSkills.ContainsKey(_shot.Skill); // a Fire/Poison skill: its own table
        if (_shot.Skill != 0 && !wzSkill)
            throw new InvalidDataException($"unknown skill: {_shot.Skill}");
        if (wzSkill && _wzSkills[_shot.Skill].Kind == WzSkillData.KindBuff && !_shot.Hurt) // --hurt with a buff: the hurt pose casts it first (below)
        {
            // A buff runs the real path (CastBuff): Epic Adventure starts its 60 s clock and shows on the buff bar. Elemental Adaptation: pay, cast (shield, both effect layers); --blocks <n> then blocks that many statuses through
            // BlockStatus (the block art, 2% of the max MP, a layer each, the cooldown after the last one) once the cast effects are over, and
            // --flyms <ms> ages the effects, so the cast or the block is shown mid-play. The demo must be a Fire/Poison character (--job 210).
            _save ??= new SaveData();
            _save.Slots[_slot] ??= DemoChara();
            var buff = _wzSkills[_shot.Skill];
            if (_shot.Hp > 0) _save.Slots[_slot]!.Hp = _shot.Hp; // --hp: the HP before the cast (a cast the HP cannot pay says so in the chat log)
            void PressKey() => CastSkill(buff.SkillId); // the real key path (CastSkill): its conditions too, a swing drops every buff, a rope drops none
            if (_shot.Move) // --move: walking right when the key is pressed (the mover steps with the key held, as the real frame does)
            {
                _mover.Input = new PlayerInput { Dir = 1, Walk = OwnWalk(), Jump = OwnJump() };
                for (int i = 0; i < 8; i++) _mover.Update(1f / 60);
            }
            if (_shot.Lock != null) // --lock: the key is pressed in the middle of a swing, or on the rope (the shot has no frames: the stage is set by hand)
            {
                if (_shot.Lock == "rope") _mover.X = _shot.At!.Value.X;
                StageLock(_shot.Lock);
                _combat.ShownAction = _mover.Action;
            }
            PressKey();
            if (_shot.PeerFx) ShowPeerCast(buff);
            bool refusalShot = _shot.Hp > 0 || _shot.Lock == "swing" || _shot.Steps.Any(s => s.Kind == ShotStepKind.Recast); // these shots show a refused press (the notice in the chat log): nothing may be running at the end
            if (!refusalShot && _combat.Fighter.StatusShield == 0 && _combat.Fighter.TimedBuffs.Count == 0 && _combat.Fighter.Toggles.Count == 0)
                throw new InvalidDataException($"--skill {_shot.Skill} cannot cast: the demo needs the job (--job 210), its MP or HP and a Matrix level (--vlevel)");
            if (_shot.Blocks > 0) RunShotFly(2500); // the cast effects end first: the block is seen alone
            for (int i = 0; i < _shot.Blocks; i++) BlockStatus();
            RunShotFly(_shot.Flyms);
            foreach (var step in _shot.Steps.Where(s => s.Kind == ShotStepKind.Recast)) // --step recast:<ms>: press the key again and run that long (Mana Overload: off, then on again at once: the cooldown refuses it)
            {
                PressKey();
                RunShotFly(step.Arg);
            }
            // A toggle skill that is still on (Mana Overload): its aura is as old as the whole run (a shot never ticks the toggle clock), so --flyms and the recast steps age the loop.
            int toggleMs = _shot.Flyms + _shot.Steps.Where(s => s.Kind == ShotStepKind.Recast).Sum(s => s.Arg);
            if (buff.Traits.HasFlag(SkillTraits.Toggle) && _combat.Fighter.Toggles.TryGetValue(buff.SkillId, out var toggle)) toggle.AgeMs = toggleMs;
            RefreshStats(); // the stat panel reads the one snapshot: the buff just cast must be in it (shots never run Update)
            ApplyShotBodyPose();
            if (_shot.Peer) ShowCasterAsPeer();
            SnapCamera();
            return;
        }
        if (wzSkill && (_wzSkills[_shot.Skill].Traits.HasFlag(SkillTraits.NoEffectYet) || (_wzSkills[_shot.Skill].Traits.HasFlag(SkillTraits.NeedsIfrit) && !_shot.Steps.Contains(new ShotStep(ShotStepKind.Cast, WzSkillData.Ifrit)))))
        {
            // A V skill with no effect yet (SkillTraits.NoEffectYet; none is now), or one that needs Ifrit when the shot has none (no --step cast:2121005): the real key path (CastSkill) says so in the chat log; the shot shows the notice.
            _save ??= new SaveData();
            _save.Slots[_slot] ??= DemoChara();
            CastSkill(_shot.Skill);
            SnapCamera();
            return;
        }
        if (_shot.Teleport != null)
        {
            PoseTeleport();
            return;
        }
        if (_shot.Blink != null)
        {
            PoseBlink();
            return;
        }
        if (_shot.Rope)
        {
            PoseRopeLift();
            return;
        }
        if (_shot.ManaWave != null)
        {
            PoseManaWave();
            return;
        }
        if (_shot.Hurt)
        {
            var world = _mapSession.Local!; // StartLocalWorld just built it
            var first = world.MobsOn(_mapSession.Id).FirstOrDefault();
            _save ??= new SaveData();
            _save.Slots[_slot] ??= DemoChara();
            RefreshStats();

            if (first == null) throw new InvalidDataException($"--hurt needs a mob, map {_mapSession.Id} has none");
            _mover.X = first.X - 180; // the mob stands to the right
            _mover.Ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)_mover.X, (int)first.Y)
                ?? throw new InvalidDataException($"--hurt found no ground at ({_mover.X},{first.Y})");
            _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
            ResetMotion();
            _mover.FacingRight = false; // faces away from the mob: the shove still goes away from it
            _mover.Action = "stand1";
            _combat.Frame = 0;
            SnapCamera(); // --hurtpre and --hurt share this camera; the arc must not move it
            if (_shot.HurtPre) return;
            var standGround = _mover.Ground;
            float standY = _mover.Y;
            if (wzSkill && _wzSkills[_shot.Skill].Kind == WzSkillData.KindBuff) // --skill 400021060 --hurt: Ethereal Form runs, the touch below does nothing
            {
                CastBuff(_wzSkills[_shot.Skill]);
                if (_shot.Flyms > 0) RunShotFly(_shot.Flyms); // --flyms: the touch comes this long after the cast (its effect is over, the 3 s are not)
            }
            ApplyHurt(_mobData[first.Mob].Touch, first.Uid, first.Mob, _shot.HurtMiss ? 0.0 : 1.0); // the real formula; the dodge roll is fixed so a shot never flips: 0 dodges, 1 never does
            if (_shot.Action != "stand1") // --action: the pose a moving or swinging player keeps while hurt, on the ground
            {
                _mover.Reset();
                _mover.Ground = standGround;
                _mover.Y = standY;
                for (int i = _shot.HurtBlink ? 5 : 11; i > 0; i--) _combat.Hurt.Tick(); // 5 frames = purple step, 11 frames = normal step
                _mover.Action = _shot.Action;
                _combat.ShownAction = _shot.Action;
                _combat.Frame = _shot.Frame;
                return;
            }
            // Real physics, 60 steps a second: 5 steps = 83ms (purple flash step),
            // 8 steps = 133ms (normal step, near the top of the arc).
            _mover.Input = new PlayerInput { Walk = OwnWalk(), Jump = OwnJump() };
            for (int i = _shot.HurtBlink ? 5 : 8; i > 0; i--)
            {
                _mover.Update(1f / 60);
                _combat.Hurt.Tick();
            }
            _combat.ShownAction = _mover.Action; // "jump": in the air the hurt state keeps the jump pose
            _combat.Frame = 0;
            return;
        }
        if (_shot.Hit || _shot.Skill != 0 || _shot.Drop)
        {
            var world = _mapSession.Local!; // StartLocalWorld just built it
            var first = world.MobsOn(_mapSession.Id).FirstOrDefault()
                ?? throw new InvalidDataException($"--hit/--skill/--drop needs mobs, map {_mapSession.Id} has none");
            bool right = !wzSkill || _shot.FacingRight; // the plain poses face right; a WZ skill follows --facing
            int standOff = wzSkill ? (_shot.Standoff > 0 ? _shot.Standoff : 250) : 50; // a ball needs room to fly: a WZ skill stands 250 px from the first mob
            _mover.X = first.X + (right ? -standOff : standOff);
            _mover.Ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)_mover.X, (int)first.Y)
                ?? throw new InvalidDataException($"--hit/--skill/--drop found no ground near mob {first.Mob}");
            _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
            ResetMotion();
            _mover.FacingRight = right;
            _mover.Action = RollSwing();
            _combat.Frame = 1;
            if (wzSkill)
            {
                if (_shot.Down) // the real Down + Erda Shower key path: CastFountain (not a direct server cast)
                {
                    _downNow = true;
                    CastSkill(_shot.Skill);
                    _downNow = false;
                    RunShotFly(_shot.Flyms);
                    ApplyShotBodyPose();
                    if (_shot.Peer) ShowCasterAsPeer();
                    SnapCamera();
                    return;
                }
                var script = _wzSkills[_shot.Skill].Script;
                if (script.Count > 0) // an action script is posed at the step --frame names (0-based; default the first)
                {
                    var step = script[Math.Min(_shot.Frame, script.Count - 1)];
                    _mover.Action = step.Action;
                    _combat.Frame = step.Frame;
                }
                PoseWzSkill(world, _wzSkills[_shot.Skill]);
                SnapCamera();
                return;
            }
            if (_shot.Drop)
            {
                // Fixed extra payouts so the shot proves several icons lay out
                // in one row; source data still comes from the exported defs.
                // Map 20000's table already pays the copper pile; the three extra
                // meso piles complete the four tiers in its evidence shot only.
                var bonus = new List<(int kind, int id, int count, long amount)>();
                if (_mapSession.Id == 20000)
                    bonus.AddRange(new[] { (DropKind.Mesos, 0, 0, 60L), (DropKind.Mesos, 0, 0, 500L), (DropKind.Mesos, 0, 0, 5000L) });
                bonus.Add((DropKind.Item, 2000002, 1, 0));
                bonus.Add((DropKind.Item, 2000006, 1, 0));
                bonus.Add((DropKind.Item, 1302007, 1, 0));
                world.BonusDrops = (_, _) => bonus;
                // swing until the first kill (one fixed seed: same corpse, same loot)
                var rng = new Random(0);
                bool killed = false;
                for (int i = 0; i < 20 && !killed; i++)
                    foreach (var h in world.Strike(_mapSession.Id, _mover.X, _mover.Y, true, rng, ShotBuild()))
                    {
                        ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
                        killed |= h.HpLeft == 0;
                    }
                if (!killed) throw new InvalidDataException($"--drop killed nothing in 20 swings, map {_mapSession.Id}");
                DrainDrops(world, animate: false);
                // the corpse would cover the row: this shot only proves the drops
                if (_mobs.Remove(first.Uid, out var corpse)) _world.RemoveChild(corpse.Owner);
                // stand clear of the row, so every payout stays visible
                _mover.X -= 200;
                _mover.Ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)_mover.X, (int)_mover.Y)
                    ?? throw new InvalidDataException($"--drop found no ground 200px left of mob {first.Mob}");
                _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
                ResetMotion();
                _mover.FacingRight = true;
                _mover.Action = "stand1";
                _combat.Frame = 0;
            }
            else
            {
                var hits = world.Strike(_mapSession.Id, _mover.X, _mover.Y, true, new Random(0), ShotBuild());
                foreach (var h in hits)
                    ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
                // A still shot never advances the 1 s spawn fade, so a struck mob
                // would stay invisible behind its number: stage it solid, like the
                // other staged poses above (PoseFightExtra, the boss arms).
                foreach (var h in hits)
                    if (_mobs.TryGetValue(h.Uid, out var struck)) { struck.FadeAlpha = 1; struck.FadeIn = false; }
                DrainDrops(world, animate: false);
            }
        }
        // pet-*: the demo wears three pets through the Pet page, so they stand beside him from the first frame; -walk, -turn and -rope
        // pose those three with the real code (-jump, -drop, -try and -back wear one pet and move his feet so that one crosses to him,
        // -teleport and -recall wear one pet and catch its teleport burst: GamePets.PosePetShot). A --screen shot keeps its own stage:
        // the pet page shots show no pet in the world (pet-pickup-empty is the empty page).
        string shotName = Path.GetFileNameWithoutExtension(_shot.Path) ?? "";
        if (_shot.Screen == null && shotName.StartsWith("pet-", StringComparison.Ordinal)) PosePetShot(shotName);
        if (_shot.Screen == null && shotName == "drop-z") PoseDropZ();
        if (_shot.Screen == null && shotName.StartsWith("zakum-drop-", StringComparison.Ordinal)) PoseZakumDrops(shotName);
        if (_shot.Status is { } status) PoseStatus(status);
        if (_shot.MinionHit != 0) PoseMinionHit(_shot.MinionHit);
        if (_shot.PotionCd > 0)
        {
            if (PotionCooldownMs == 0) throw new InvalidDataException($"--potioncd: map {_mapSession.Id} has no potion cooldown (--map 280030000)");
            _combat.Fighter.PotionLeftMs = _shot.PotionCd * 1000;
        }
        if (_shot.At is { } at && _shot.Aiticks > 0) // --at: the AI steps start from there (ground nearest below y, or the spawn y)
            StandAt(at.X, SceneMath.GroundBelow(_mapSession.Map.Footholds, at.X, at.Y ?? _mapSession.Map.Info.SpawnY)
                ?? throw new InvalidDataException($"--at found no ground at x {at.X}"));
        RunShotAi();
        SnapCamera();
    }

    // --status: the status goes on through ApplyPlayerStatus; --peer: another player 150 px to the left has the other one, from his State. --ms ages the Blind
    // picture (its cloth comes down).
    private void PoseStatus(PlayerStatus status)
    {
        _save ??= new SaveData();
        var chara = _save.Slots[_slot] ??= DemoChara();
        ApplyPlayerStatus(status);
        int ms = _shot.SpineMs ?? 0;
        if (status == PlayerStatus.Blind) _combat.Fighter.Tick(ms);
        if (!_shot.Peer) return;
        ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, _mover.X - 150, _mover.Y, Net.ActionCode("stand1"), 0, true,
            Stunned: status == PlayerStatus.Slow, Slowed: status == PlayerStatus.Stun, Reversed: status == PlayerStatus.Reverse,
            Poisoned: status == PlayerStatus.Poison, Blinded: status == PlayerStatus.Blind));
        if (status == PlayerStatus.Blind) _remotes[2].BlindSince -= ms;
        _remotes[2].SetAppearance(new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn?.ToArray() ?? [], chara.WornIds().ToArray()));
    }

    // --minionhit <8800113..8800116> (T-20261224201227): that summon's hit, --ms after it: through the real handler on our character (damage, its status, its
    // picture), or with --peer on another player 150 px to the left, from his State.
    private void PoseMinionHit(int mob)
    {
        _save ??= new SaveData();
        var chara = _save.Slots[_slot] ??= DemoChara();
        var status = mob switch { 8800113 => PlayerStatus.Poison, 8800114 => PlayerStatus.Slow, 8800115 => PlayerStatus.Reverse, _ => PlayerStatus.Blind };
        int ms = _shot.SpineMs ?? 0;
        if (_shot.Peer)
        {
            ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, _mover.X - 150, _mover.Y, Net.ActionCode("stand1"), 0, true,
                Slowed: status == PlayerStatus.Slow, Reversed: status == PlayerStatus.Reverse, Poisoned: status == PlayerStatus.Poison,
                Blinded: status == PlayerStatus.Blind, MinionHit: mob));
            if (status == PlayerStatus.Blind) _remotes[2].BlindSince -= ms;
            _remotes[2].SetAppearance(new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn?.ToArray() ?? [], chara.WornIds().ToArray()));
        }
        else
        {
            RefreshStats();
            chara.Hp = MaxHpNow();
            ApplyFixedHurt(new FixedHurtEvent(_mapSession.Id, 10, Status: status, NormalMob: mob));
            _combat.Fighter.Tick(ms);
            Console.WriteLine($"minionhit {mob}: hp {chara.Hp} of {MaxHpNow()}");
        }
        for (int left = ms; left > 0; left -= 16)
            foreach (var a in _areaWarnings) a.Update(Math.Min(16, left) / 1000f);
        CollectDeadAreaWarnings();
    }

    // --mobpower (with --bossstatues; T-20261224201227): the two Boogies' MobSkill 110 on the ten statues, --ms after it: its effect on the Boogies, the icon on all.
    private void PoseMobPower(int ms)
    {
        for (int i = 0; i < 10; i++) ApplyMobPower(new MobPowerEvent(900020 + i, 30000, i < 2));
        for (int left = ms; left > 0; left -= 16)
            foreach (var a in _areaWarnings) a.Update(Math.Min(16, left) / 1000f);
        CollectDeadAreaWarnings();
        Console.WriteLine($"mobpower at {ms} ms: {_areaWarnings.Count} effects");
    }

    // zakum-drop-up / zakum-drop-fall (with --map 280030000; T-20261222214403): two drops on side platforms and one on the
    // floor while the platforms stand; -fall then takes the platforms away through the real handler and lets the drops land.
    private void PoseZakumDrops(string shotName)
    {
        ApplyBossPlatforms(new BossPlatformsEvent(_mapSession.Id, true));
        var spots = new (int Uid, float X, float Y)[] { (9201, -400f, -19f), (9202, 400f, -113f), (9203, 150f, 86f) };
        foreach (var s in spots) ApplyDropSpawn(s.Uid, s.X, s.Y, s.X, s.Y, "use", DropKind.Item, 2000001, 1, 0, false, null, 0);
        if (shotName != "zakum-drop-fall") return;
        ApplyBossPlatforms(new BossPlatformsEvent(_mapSession.Id, false));
        foreach (var d in _drops.Values) d.Update(DropArt.FallMs / 1000f);
    }

    // The stage of a shot that casts in a lock: "rope" hangs on the rope or ladder at --at (its x, the --at height), "swing" has the swing on (the attack lock holds the pose).
    private void StageLock(string kind)
    {
        if (kind == "rope")
        {
            var rope = SceneMath.FindLadder(_mapSession.Map.Ladders, _mover.X, _shot.At!.Value.Y ?? _mapSession.Map.Info.SpawnY)
                ?? throw new InvalidDataException("--teleportfrom or --lock rope found no ladder or rope at --at");
            _mover.Climb = rope;
            _mover.Ground = null;
            _mover.X = rope.X;
            _mover.Y = _shot.At!.Value.Y ?? _mapSession.Map.Info.SpawnY;
            _mover.Action = rope.Ladder ? "ladder" : "rope";
        }
        else
        {
            string swing = RollSwing();
            _combat.Fighter.StartAttack(Delays(swing, Chara?.Skin ?? 0).Sum(), AttackScale());
            _mover.AttackAction = swing;
            _mover.Action = swing;
        }
    }

    // --teleport <dir> --at <x>[,<y>]: the character stands at feet x on the ground nearest below feet height y (default: the
    // map's spawn height), facing the way of a horizontal cast, the direction key held, and casts Teleport through
    // CastTeleport (the landing rules, the MP, the effect). --hold <ms> then steps the mover that long with the key held. The camera is fixed
    // before the cast and stays, so the pre and the post shot show the same scene. The effect is posed at its fourth frame (a thin one: the character stays visible).
    private void PoseTeleport()
    {
        _mover.X = _shot.At!.Value.X;
        _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, _shot.At.Value.Y ?? _mapSession.Map.Info.SpawnY)
            ?? throw new InvalidDataException($"--teleport found no ground at x {_mover.X}");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        ResetMotion();
        _mover.FacingRight = _shot.Teleport != "left";
        _mover.Action = "stand1";
        _combat.Frame = 0;
        if (_shot.TeleportFrom != null) StageLock(_shot.TeleportFrom);
        _combat.ShownAction = _mover.Action;
        SnapCamera();
        if (_shot.TeleportPre && _shot.HoldMs == 0) return;
        _upNow = _shot.Teleport == "up";
        _downNow = _shot.Teleport == "down";
        _dirNow = _shot.Teleport == "left" ? -1 : _shot.Teleport == "right" ? 1 : 0;
        if (!_shot.TeleportPre) // --teleportpre --hold only walks: no cast
        {
            CastTeleport(_wzSkills[WzSkillData.Teleport]);
            foreach (var f in _effects.Fx) f.Frame = 3;
            if (_shot.Flyms > 0) RunShotFly(_shot.Flyms); // the world runs on: Teleport Mastery's numbers and the stun icon age
        }
        if (_shot.TeleportFrom != null) // one step: the pose of the new place (a swing keeps its pose, a rope character stands now)
        {
            _mover.Input = new PlayerInput { Locked = _combat.Fighter.AttackLock > 0, Walk = OwnWalk(), Jump = OwnJump() };
            _mover.Update(1f / 60);
            _combat.ShownAction = _mover.Action;
            _combat.Frame = _combat.Fighter.AttackLock > 0 ? 1 : 0;
        }
        if (_shot.HoldMs == 0) return;
        _mover.Input = new PlayerInput { Dir = _dirNow, Walk = OwnWalk(), Jump = OwnJump() };
        for (int i = _shot.HoldMs * 60 / 1000; i > 0; i--) _mover.Update(1f / 60);
        _combat.ShownAction = _mover.Action;
    }

    // --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>]: the character stands as for --teleport and plays Mana Wave through the
    // Client's own check (UpdateManaWave: the MP, the effect) and the air state and mover steps at 60 a second (see Program.cs).
    private void PoseManaWave()
    {
        _mover.X = _shot.At!.Value.X;
        _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, _shot.At.Value.Y ?? _mapSession.Map.Info.SpawnY)
            ?? throw new InvalidDataException($"--manawave found no ground at x {_mover.X}");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        float standY = _mover.Y;
        ResetMotion();
        _mover.FacingRight = true;
        void Step(int frames, bool up, bool alt, bool fresh)
        {
            for (int i = 0; i < frames; i++)
            {
                UpdateManaWave(fresh && i == 0, up);
                _mover.Input = new PlayerInput { Up = up, JumpHeld = alt, JumpPressed = fresh && i == 0, Walk = OwnWalk(), Jump = OwnJump() };
                _air.Update(1f / 60);
                _mover.Update(1f / 60);
                _bubble.Active = _air.Floating && _air.ShowBubble; // what the tree step and the end of Update do in the game
                _bubble.Update(1f / 60);
                SpawnFloatEnds();
                foreach (var f in _effects.Fx) f.Update(1f / 60);
                _effects.CollectDead(); // a finished effect leaves, as in the game
                _combat.Frame = PoseFrame(_mover.Action, 0);
            }
        }
        int hold = _shot.HoldMs > 0 ? _shot.HoldMs : _shot.ManaWave == "float" ? 1000 : _shot.ManaWave is "release" or "timeout" ? 240 : 250;
        int frames = Math.Max(1, hold * 60 / 1000);
        switch (_shot.ManaWave)
        {
            case "boost":
                Step(frames, true, true, true);
                break;
            case "air":
                Step(6, false, true, true); // the plain jump (no Up: nothing to cast on the ground)
                Step(frames, true, true, true); // Up and Jump together in the air
                break;
            case "release":
                Step(40, true, true, true); // the boost, to its top
                Step(2, false, false, false);
                Step(36, false, true, true); // the slow fall for 600 ms
                Step(frames, false, false, false); // Jump let go: the fall is free again, the end effect plays
                break;
            case "timeout":
                Step(40, true, true, true); // the boost, to its top
                Step(2, false, false, false);
                Step(5 * 60 + 2, false, true, true); // Jump held through the 5 s limit
                Step(frames, false, true, false); // still held: the limit ended it, the end effect plays
                break;
            default:
                Step(40, true, true, true); // the boost, to its top (a plain jump is only 75 px: the slow fall needs height)
                Step(2, false, false, false); // the keys let go
                Step(frames, false, true, true); // pressed again and held: the slow fall
                break;
        }
        Console.WriteLine($"manawave {_shot.ManaWave}: {hold} ms in, feet height {_mover.Y:F1} (stand {standY:F0}, so {standY - _mover.Y:F1} px up), speed {_mover.Vy:F1}, MP {_save!.Slots[_slot]!.Mp}");
        _combat.ShownAction = _mover.Action;
        SnapCamera();
    }

    // --blink <ground|float> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>]: the character stands as for --teleport and casts Blink through
    // the real key path (CastBlink: the HP, the cooldown, the effect). ground shows the random landing (the console prints it); float jumps,
    // casts in the air and runs the hover --flyms ms (default 1000). --hold keeps a Right key that long: omitting --hold is the still hover,
    // a value under --flyms shows the moving hover then its release (the hover ends and the fall starts).
    private void PoseBlink()
    {
        _mover.X = _shot.At!.Value.X;
        _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, _shot.At.Value.Y ?? _mapSession.Map.Info.SpawnY)
            ?? throw new InvalidDataException($"--blink found no ground at x {_mover.X}");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        float standY = _mover.Y;
        float startX = _mover.X;
        ResetMotion();
        _mover.FacingRight = true;
        _mover.Action = "stand1";
        _combat.Frame = 0;
        var wz = _wzSkills[WzSkillData.Blink];
        long hpBefore = _save!.Slots[_slot]!.Hp;
        if (_shot.Blink == "float")
        {
            _mover.Ground = null; // in the air: the float branch of CastBlink
            _mover.Y = standY - 200f; // well above the floor, so the 1 s of the shot stays in the air (a real cast starts in a jump)
            CastBlink(wz);
            int ms = _shot.Flyms > 0 ? _shot.Flyms : 1000;
            int hold = Math.Min(_shot.HoldMs, ms);
            for (int i = 0; i < ms * 60 / 1000; i++)
            {
                int dir = i * 1000 / 60 < hold ? 1 : 0; // the held direction, then its release (which ends the hover)
                _mover.Input = new PlayerInput { Dir = dir, Walk = OwnWalk(), Jump = OwnJump() };
                _air.Update(1f / 60);
                _mover.Update(1f / 60);
                _bubble.Active = _air.Floating && _air.ShowBubble;
                _bubble.Update(1f / 60);
                foreach (var f in _effects.Fx) f.Update(1f / 60);
                _effects.CollectDead();
                _combat.Frame = PoseFrame(_mover.Action, 0);
            }
            Console.WriteLine($"blink float: {ms} ms in (hold {hold}), feet height {_mover.Y:F1} (stand {standY:F0}, so {standY - _mover.Y:F1} px up), X {_mover.X:F1} (start {startX:F1}), floating {_air.Floating}, HP {hpBefore}->{_save!.Slots[_slot]!.Hp}");
        }
        else
        {
            CastBlink(wz);
            if (_shot.Flyms > 0) RunShotFly(_shot.Flyms);
            Console.WriteLine($"blink ground: landed at {_mover.X:F0},{_mover.Y:F0} (stand {_shot.At.Value.X},{standY:F0}), HP {hpBefore}->{_save!.Slots[_slot]!.Hp}, cooldown {_combat.Fighter.Cooldowns.GetValueOrDefault(wz.SkillId):F0} ms");
        }
        _combat.ShownAction = _mover.Action;
        if (_shot.Peer) ShowCasterAsPeer(); // --blink float --peer
        SnapCamera();
    }

    // --rope --at <x>[,<y>] [--flyms <ms>]: the character stands at feet x on the ground nearest below y and casts Rope Lift through CastRopeLift
    // (the landing rules, the cooldown, the effect); the feet rise and the world runs --flyms ms (default 250). A stand with no platform above (or no
    // node level) only shows the notice in the chat. The camera is fixed before the cast; it prints the stand and the landing height.
    private void PoseRopeLift()
    {
        _mover.X = _shot.At!.Value.X;
        _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)_mover.X, _shot.At.Value.Y ?? _mapSession.Map.Info.SpawnY)
            ?? throw new InvalidDataException($"--rope found no ground at x {_mover.X}");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        float standY = _mover.Y;
        ResetMotion();
        _mover.FacingRight = true;
        _mover.Action = "stand1";
        _combat.Frame = 0;
        SnapCamera();
        if (_shot.Peer) { PoseRopeLiftAsPeer(standY); return; }
        CastRopeLift(_wzSkills[WzSkillData.RopeLift]);
        if (!_ropeLift) { Console.WriteLine($"rope lift: no rise at x {_shot.At.Value.X} (no platform above or no node level)"); return; } // the notice is in the chat
        int ms = _shot.Flyms > 0 ? _shot.Flyms : 250;
        for (int left = ms; left > 0; left -= 16)
        {
            int step = Math.Min(16, left);
            foreach (var r in _effects.Ropes) TreeUpdate.UpdateObject(r.Owner, step / 1000f); // the clock of the cast first, as the game does
            if (_ropeLift) UpdateRopeLift(step / 1000f);
            else
            {
                _mover.PoseAction = _combat.StepCastPose(step); // the landing pose
                _mover.Input = new PlayerInput { Walk = OwnWalk(), Jump = OwnJump() };
                _mover.Update(step / 1000f);
                _combat.EndCastPoseIfCovered(_mover.Action);
            }
            foreach (var f in _effects.Fx) TreeUpdate.UpdateObject(f.Owner, step / 1000f);
            foreach (var b in _effects.Balls) TreeUpdate.UpdateObject(b.Owner, step / 1000f);
            _effects.CollectDead();
        }
        _combat.ShownAction = _mover.Action;
        _combat.Frame = PoseFrame(_mover.Action, 0);
        SnapCamera();
        Console.WriteLine($"rope lift at x {_shot.At.Value.X}: y {standY:F0} -> {_mover.Y:F0}, hook and chain on show: {_effects.Ropes.Count}");
    }

    // --rope --peer: the caster is another player (id 2), the cast is the message the server relays (the place, the target height) through ApplyFx, and his feet are the States he would send
    // (the pose and the height of RopeLiftRules.At), through ApplyRemote. The shot is the screen of the character beside him, 150 px left. The target is the rules' own.
    private void PoseRopeLiftAsPeer(float standY)
    {
        float x = _mover.X;
        var land = RopeLiftRules.Target(_mapSession.Map, x, standY, 700);
        if (land is not { } to) { Console.WriteLine($"rope lift peer: no platform above x {x}"); return; }
        ShowCasterAsPeer();
        ApplyFx(new SkillFxEvent(2, WzSkillData.RopeLift, _mapSession.Id, x, standY, true, false, (int)to.Y));
        int ms = _shot.Flyms > 0 ? _shot.Flyms : 250;
        var landing = _wzSkills[WzSkillData.RopeLift].Script[2];
        for (int age = 0; age < ms; age += 16)
        {
            var at = RopeLiftRules.At(standY, to.Y, age);
            bool landed = age >= RopeLiftRules.TotalMs(standY, to.Y);
            bool posing = landed && age < RopeLiftRules.TotalMs(standY, to.Y) + landing.DelayMs;
            string action = posing ? landing.Action : landed ? "stand1" : at.Lifting ? "rope" : "alert";
            int frame = posing ? landing.Frame : action == "alert" ? 2 : 0;
            ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, x, landed ? to.Y : at.FeetY, Net.ActionCode(action), (byte)frame, true, false));
            foreach (var r in _effects.Ropes) TreeUpdate.UpdateObject(r.Owner, 0.016f);
            foreach (var f in _effects.Fx) TreeUpdate.UpdateObject(f.Owner, 0.016f);
            _effects.CollectDead();
        }
        SnapCamera();
        Console.WriteLine($"rope lift peer at x {x}: y {standY:F0} -> {_remotes[2].Y:F0}, hook and chain on show: {_effects.Ropes.Count}");
    }

    // A WZ damage skill (Energy Bolt, Flame Orb): pay best-effort, let the mobs gather (--aiticks), then run the steps (ShotOptions.Steps; the
    // main cast comes first when the list has none): the main cast is with a fixed seed, so the numbers are the same every run. A skill with a ball judges when the ball arrives, and one with no ball but
    // a body action (Flame Orb) at the action's attack frame (300 ms), so --flyms <ms>
    // runs the world that long after the cast (16 ms steps): the cast effect starts at once, the ball appears at the
    // body action's attack frame (Energy Bolt: 390 ms), then it flies, explodes, and the numbers rise on arrival.
    // Without --flyms the shot is the cast the moment it is thrown, with the cast effect posed mid-play. The shown cast
    // does not roll the mark itself (chance 0), so the plain shot has no mark. --weak casts once before with a 100%
    // Elemental Weakness chance (another seed; the shot ticks the world until that cast's first strike lands, up to
    // 3 s, so its ball is unseen and its numbers are not shown): the shown cast then has the same rolls as the plain
    // shot, with the mark on the mobs (+20 damage %).
    private void PoseWzSkill(MobWorld world, WzSkillData wz)
    {
        if (wz.Kind != WzSkillData.KindActive || !wz.Common.ContainsKey("damage"))
            throw new InvalidDataException($"--skill {wz.SkillId} is not a WZ damage skill (no pose)");
        if (_shot.Mp > 0 && _save?.Slots[_slot] is { } chara) chara.Mp = _shot.Mp;
        TryPayWzSkill(wz); // best-effort, like the window shots: the demo has no one to fail
        if (_shot.Sturdy) // the mobs live through a long pose: the world and the views have the same new HP
        {
            world.MultiplyHp(1000);
            foreach (var s in world.MobsOn(_mapSession.Id)) (_mobs[s.Uid].Hp, _mobs[s.Uid].MaxHp) = (s.Hp, s.MaxHp);
        }
        RunShotAi();
        var main = new ShotStep(ShotStepKind.Cast, wz.SkillId);
        Build build = default; // the main cast sets it: the later steps cast with the same build
        foreach (var step in _shot.Steps.Contains(main) ? _shot.Steps : _shot.Steps.Prepend(main))
            switch (step.Kind)
            {
                case ShotStepKind.Cast when step == main:
                    build = ShotSkillBuild();
                    ShotMainCast(world, wz, build);
                    break;
                case ShotStepKind.Cast: // another skill first (Ifrit comes up with its own numbers, then the --skill cast follows)
                    var other = _wzSkills[step.Arg];
                    if (other.Kind == WzSkillData.KindBuff) // a buff (Epic Adventure) runs the real cast
                    {
                        CastBuff(other);
                        break;
                    }
                    world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, new Random(1), ShotBuild().WithPassive(ElementalWeakness.Prop, 0), other.SkillId, (int)other.Value("damage", other.MaxLevel));
                    ApplyWorldFx(world);
                    break;
                case ShotStepKind.Fly:
                    RunShotFly(step.Arg);
                    break;
                case ShotStepKind.Recast:
                    ShotRecast(world, wz, build, step.Arg);
                    break;
                case ShotStepKind.Hop: // the character changes map, Ifrit comes along (a fly step then runs on there)
                    TravelTo(step.Arg);
                    _loadBeat = 0; // shots skip Update: the black beat would never end
                    break;
                case ShotStepKind.Die: // the character dies where he stands (the tombstone has landed), the world runs on: Ifrit is hidden
                    Die();
                    for (int i = 0; i < 5; i++) _combat.Death.Tick(1000f);
                    RunShotFly(step.Arg);
                    break;
                case ShotStepKind.Lift: // the character jumps up and stays there (the shot has no gravity): Ifrit follows him in the fly step after
                    _mover.Y -= step.Arg;
                    break;
                case ShotStepKind.Land:
                    _mover.Y = SceneMath.FootholdY(_mover.Ground!, (int)_mover.X);
                    RunShotFly(step.Arg);
                    break;
                case ShotStepKind.Slay: // every mob dies where it stands (the poisoned ones leave their crystals)
                    foreach (var uid in world.Slay(_mapSession.Id))
                        if (_mobs.Remove(uid, out var corpse)) _world.RemoveChild(corpse.Owner); // the corpse would stand over the crystal
                    RunShotFly(step.Arg);
                    break;
                case ShotStepKind.Revive: // the revive button: the town of the map, Ifrit comes after him (the world runs on there)
                    Revive();
                    _loadBeat = 0;
                    RunShotFly(step.Arg);
                    break;
            }
    }

    // The build of the --skill cast: the posed build without Elemental Weakness, plus the chances --ignite and --meteor ask for.
    private Build ShotSkillBuild()
    {
        var build = ShotBuild().WithPassive(ElementalWeakness.Prop, 0);
        if (_shot.Ignite) build = build.WithPassive(Ignite.Prop, 100);
        if (_shot.Meteor) build = build.WithPassive(MeteorPassive.Prop, 100);
        if (_shot.Sturdy) build = build.WithPassive(Ignite.Prop, 0).WithPassive(MeteorPassive.Prop, 0);
        return build;
    }

    // The main cast of the --skill pose: the --weak cast before it, Mist Eruption's own mist, then the cast, its hits, and the --flyms run.
    private void ShotMainCast(MobWorld world, WzSkillData wz, Build build)
    {
        int pct = (int)wz.Value("damage", build); // the level of the posed build (a V skill: its node's level)
        if (_shot.Weak)
        {
            world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, new Random(1), build.WithPassive(ElementalWeakness.Prop, 100), wz.SkillId, pct);
            world.TakeLaunches(); // unseen: the ball is not drawn
            world.TakeOrbSpawns(); // and so are the orbs
            world.TakeOrbs();
            world.TakeZones(); // and so is the zone
            world.TakeSummons();
            world.TakeSummonActs();
            world.TakeZoneBlasts();
            for (int i = 0; i < 30; i++)
                if (ShotTick(100, showStrikes: false).Count > 0) break;
        }
        if (wz.SkillId == WzSkillData.MistEruption) // the shot needs the caster's own mist: plant one and let it start
        {
            var mist = _wzSkills[WzSkillData.PoisonMist];
            TryPayWzSkill(mist); // best-effort, like the shown cast
            TryPayWzSkill(_wzSkills[WzSkillData.FlameHaze]); // Flame Haze's cooldown starts: the blast that hits the mob in the mist resets it
            BindLive(Microsoft.Xna.Framework.Input.Keys.D, new BindTarget(BindKind.Skill, WzSkillData.FlameHaze));
            InstallPendingKeys(); // Flame Haze on a quick slot (key D), so its countdown shows
            // Plant it 400 px in front (把毒雾种在角色身前 400px), so the blast shows at the mist, away from the character.
            float mistX = _mover.X + (_mover.FacingRight ? 400 : -400);
            world.SkillStrike(_mapSession.Id, mistX, _mover.Y, _mover.FacingRight, new Random(1), build, mist.SkillId, (int)mist.Value("damage", mist.MaxLevel));
            ApplyWorldFx(world);
            RunShotFly(800, showStrikes: false); // the zone starts at 580 ms: 220 ms of life when the cast follows
        }
        if (wz.Traits.HasFlag(SkillTraits.Toggle) && _combat.Fighter.Toggle(_save?.Slots[_slot], wz, WzLv(wz), CharaPassives())) _combat.Fighter.Toggles[wz.SkillId].AgeMs = _shot.Flyms; // a toggle skill is on, its aura as old as the run
        SpawnCastFx(wz.SkillId, _mover.X, _mover.Y, _mover.FacingRight);
        if (_shot.PeerFx) ShowPeerCast(wz);
        if (_shot.Flyms == 0) _effects.Fx[0].Frame = 5; // mid-effect: the small first frames prove nothing
        foreach (var h in world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, new Random(0), build, wz.SkillId, pct))
            ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
        SpawnLaunches(world);
        ApplyWorldFx(world);
        DrainDrops(world, animate: false);
        if (_shot.ComeIn == 0)
        {
            RunShotFly(_shot.Flyms);
            return;
        }
        RunShotFly(_shot.ComeIn);
        float orbsX = _effects.Perched.Values.Average(p => p.Flight!.X); // every mob moves so that the first stands under the middle of the orbs that wait
        world.ShiftMobs(_mapSession.Id, orbsX - world.MobsOn(_mapSession.Id).First().X);
        RunShotFly(_shot.Flyms - _shot.ComeIn);
    }

    // A recast step, ms long. With a summon that pools (Creeping Toxin): an Explosion (a fire hit, without its cast art) at the same place, which blows up the pools its box touches (the chain and the growing back follow).
    // With Ifrit: the character steps 400 px forward and the world runs on, so Ifrit flies after it. Any other skill: the same cast again at the same mobs, never a crit, while the numbers of the first are still up.
    private void ShotRecast(MobWorld world, WzSkillData wz, Build build, int ms)
    {
        if (wz.Traits.HasFlag(SkillTraits.PoolTotem))
        {
            var orb = _wzSkills[WzSkillData.Explosion]; // its cast art is not drawn: it would cover the pools, and only its box matters here
            foreach (var h in world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, new Random(1), build with { CritPct = 0 }, orb.SkillId, (int)orb.Value("damage", orb.MaxLevel)))
                ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
            ApplyWorldFx(world);
        }
        else if (wz.Traits.HasFlag(SkillTraits.AttackSummon))
        {
            _mover.X += _mover.FacingRight ? 400 : -400;
            SnapCamera();
        }
        else
        {
            if (wz.Traits.HasFlag(SkillTraits.GroundZone)) { _mover.X += _mover.FacingRight ? 400 : -400; SnapCamera(); } // a zone rings its caster: step aside so the two clouds stand apart
            foreach (var h in world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, _mover.FacingRight, new Random(1), build with { CritPct = 0 }, wz.SkillId, (int)wz.Value("damage", build)))
                ApplyHit(h.Uid, h.Damage, h.HpLeft, true, h.Exp, h.Skill, h.Crit, h.Settle, h.MpGain);
            SpawnLaunches(world);
            ApplyWorldFx(world);
            DrainDrops(world, animate: false);
        }
        RunShotFly(ms);
    }

    // --timers: above 0 the shield is cast and spent for real (BlockStatus x10: the cooldown starts), the effects play out, and the cooldown is aged until
    // that many seconds of the 240 s are left.
    private void PoseTimers()
    {
        if (_shot.Timers > 0)
        {
            var wz = _wzSkills[WzSkillData.ElementalAdaptation];
            _save!.Slots[_slot]!.Mp = MaxMpNow(); // enough MP for the cast and ten blocks
            CastShield(wz);
            if (_combat.Fighter.StatusShield == 0)
                throw new InvalidDataException("--timers cannot cast the shield: the demo needs the job (--job 210)");
            for (int i = 0; i < 10; i++) BlockStatus();
            RunShotFly(2500);
            _combat.Fighter.Tick(Math.Max(0, _combat.Fighter.Cooldowns[wz.SkillId] - _shot.Timers * 1000f)); // a skipped cooldown is 0 already
        }
    }

    // The world runs ms after a cast, in 16 ms steps: the effects and the numbers age; the mobs and the character stay posed.
    // The body of a buff shot as one real frame would leave it: the cast pose (a buff that does not lock) stands in the place of the stand, and a walk (--move) covers it. A shot never runs Update.
    private void ApplyShotBodyPose()
    {
        _mover.PoseAction = _combat.StepCastPose(0);
        if (!_shot.Move) _mover.Input = new PlayerInput { Walk = OwnWalk(), Jump = OwnJump(), Locked = _combat.Fighter.AttackLock > 0 };
        _mover.Update(1f / 60);
        _combat.EndCastPoseIfCovered(_mover.Action);
        _combat.ShownAction = _mover.Action;
        _combat.Frame = _combat.CastPose.Active ? _combat.CastPose.Current.Frame : 0;
    }

    // --peer: the caster is another player (id 2). His State as the net would carry it (the action, the frame, the facing, the see-through flag) goes through ApplyRemote, the one place a peer's State lands, and his
    // look is ours. The character of the shot becomes the one beside him: plain, 150 px to the left, with no buff.
    private void ShowCasterAsPeer()
    {
        var chara = _save!.Slots[_slot]!;
        ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, _mover.X, _mover.Y, Net.ActionCode(_mover.Action), (byte)_combat.Frame, _mover.FacingRight, OwnFaded));
        _remotes[2].SetAppearance(new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn?.ToArray() ?? [], chara.WornIds().ToArray()));
        var plate = _remotes[2].Owner.Get<PlateArt>()!;
        (plate.HasName, plate.Name) = (true, "peer");
        _combat.Fighter.Reset();
        _combat.CastPose.Clear();
        _mover.PoseAction = null;
        _mover.X -= 150;
        _mover.Ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)_mover.X, (int)_mover.Y) ?? throw new InvalidDataException($"--peer found no ground at ({_mover.X},{_mover.Y})");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        ResetMotion();
        _mover.Action = "stand1";
        _combat.ShownAction = "stand1";
        _combat.Frame = 0;
        // A buff's cast layer follows its caster. Here the caster is peer 2 (still at the original feet), not the local observer we just moved 150 px left, so re-anchor those layers to him.
        foreach (var f in _effects.Fx)
            if (f.Follow && f.Actor == SkillFx.LocalActor) f.Actor = 2;
    }

    // --peerfx: a second player (id 2, plate "peer") stands 300 px behind the caster and casts the same skill at the same moment, through the message a peer's cast comes in (ApplyFx): those cast effects are another player's.
    private void ShowPeerCast(WzSkillData wz)
    {
        var chara = _save!.Slots[_slot]!;
        float x = _mover.X + (_mover.FacingRight ? -300 : 300);
        var ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)x, (int)_mover.Y) ?? throw new InvalidDataException($"--peerfx found no ground at ({x},{_mover.Y})");
        float y = SceneMath.FootholdY(ground, (int)x);
        ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, x, y, Net.ActionCode("stand1"), 0, _mover.FacingRight, false));
        _remotes[2].SetAppearance(new AppearanceEvent(2, chara.Skin, chara.Hair, chara.Face, chara.CashWorn?.ToArray() ?? [], chara.WornIds().ToArray()));
        var plate = _remotes[2].Owner.Get<PlateArt>()!;
        (plate.HasName, plate.Name) = (true, "peer");
        ApplyFx(new SkillFxEvent(2, wz.SkillId, _mapSession.Id, x, y, _mover.FacingRight, false, 0));
    }

    private void RunShotFly(int totalMs, bool showStrikes = true)
    {
        for (int left = totalMs; left > 0; left -= 16)
        {
            int ms = Math.Min(16, left);
            _mover.PoseAction = _combat.StepCastPose(ms); // the pose of a buff that does not lock runs with the world
            foreach (var f in _effects.Balls) TreeUpdate.UpdateObject(f.Owner, ms / 1000f);
            foreach (var f in _effects.Fx) TreeUpdate.UpdateObject(f.Owner, ms / 1000f);
            foreach (var n in _numbers) TreeUpdate.UpdateObject(n.Owner, ms / 1000f);
            foreach (var z in _effects.Zones) TreeUpdate.UpdateObject(z.Owner, ms / 1000f);
            foreach (var s in _effects.Summons) TreeUpdate.UpdateObject(s.Owner, ms / 1000f);
            foreach (var h in _effects.Haze) TreeUpdate.UpdateObject(h.Owner, ms / 1000f);
            foreach (var m in _mobs.Values) if (!m.Bound && (m.Action == "hit1" || m.Action is "die1" or "dieF") && !m.Owner.Dead) m.Update(ms / 1000f); // a flinch returns to idle and a death plays: nothing else in a shot advances the mob art (a bound mob's aura is advanced in ShotTick)
            _effects.SpawnImpacts(); // a ball that arrived explodes (before the sweep takes it away), as in the game
            MobArt.CollectDead(_mobs, _world, _markStacks, _mobDots); // a finished death drops the body, like the live tree does
            PoolSweep.CollectDead(_numbers, _world, _numberPool);
            _effects.CollectDead();
            ShotTick(ms, showStrikes);
        }
    }

    // --bosskill: the altar's body is planted, then dies.
    private void ShotKillBoss()
    {
        var world = _mapSession.Local!;
        PushBuild(); // the drop roll reads the job of the players in the room
        world.SummonBossBody(_mapSession.Id);
        world.Tick(1000, new() { (0, _mapSession.Id, _mover.X, _mover.Y) });
        world.SlayBossBody(_mapSession.Id);
        ApplyWorldFx(world);
        DrainDrops(world, animate: false); // the body's drops, already landed
    }

    // --bosscharge <ms>: stage 2 of the real fight. The body arrives, all eight arms are slain, the first charge starts on the next step, and the world, the mob art and
    // the damage numbers run ms from there. The player stands at full HP where the map puts him (--at: there, once the charge has started), so the explosion finds him.
    private void ShotBossCharge(int ms)
    {
        var world = _mapSession.Local!;
        world.SummonBossBody(_mapSession.Id);
        ShotTick(1000); // the body and its arms arrive
        foreach (var m in _mobs.Values) m.Update(1f); // and finish their 1 s fade-in
        foreach (int uid in world.ForceBossStage2(_mapSession.Id)) ApplyMobTake(uid);
        RefreshStats();
        Chara!.Hp = MaxHpNow();
        ShotTick(100); // stage 2: the first charge starts
        if (_shot.At is { } at)
        {
            _mapSession.SetPlatforms(true); // he may stand on a side platform
            _mover.X = at.X;
            _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, at.X, at.Y ?? _mapSession.Map.Info.SpawnY)
                ?? throw new InvalidDataException($"--bosscharge found no ground at x {at.X}");
            _mover.Y = SceneMath.FootholdY(_mover.Ground, at.X);
            ResetMotion();
        }
        for (int left = ms; left > 0; left -= 100)
        {
            int step = Math.Min(100, left);
            ShotTick(step);
            _combat.Fighter.Tick(step); // the explosion's stun wears off
            for (int art = step; art > 0; art -= 16) // in small steps: the body's events start the explosion's effects at their own times
                foreach (var m in _mobs.Values) m.Update(Math.Min(16, art) / 1000f);
            foreach (var a in _areaWarnings) a.Update(step / 1000f); // the explosion's hit on him
            CollectDeadAreaWarnings();
            foreach (var n in _numbers) TreeUpdate.UpdateObject(n.Owner, step / 1000f);
            PoolSweep.CollectDead(_numbers, _world, _numberPool);
        }
        var fight = world.FightOf(_mapSession.Id)!;
        var body = _mobs[fight.BodyUid];
        Console.WriteLine($"bosscharge {ms} ms: stage {fight.Stage}, platforms {(fight.PlatformsUp ? "up" : "down")}, arms {fight.ArmsAlive} " +
                          $"[{string.Join(", ", _mobs.Values.Where(m => m.Mob is >= 8800103 and <= 8800110).Select(m => $"{m.Mob} {m.Hp}/{m.MaxHp} {m.Action}"))}], " +
                          $"statues {fight.StatueUids.Count}, body {body.Action} {body.Spine!.Time * 1000:F0} ms, effect {body.EffectName ?? "none"}, rising statues {body.Statues.Count}, " +
                          $"player at {_mover.X:F0},{_mover.Y:F0} hp {Chara.Hp}/{MaxHpNow()}, stun {_combat.Fighter.StunLeftMs} ms");
        SnapCamera();
    }

    // --bossbody <slam|safe|rocks|dive>:<ms>: stage 3 of the real fight (the body at 20% HP, the arms let go), one of the body's moves. The world, the mob art, the
    // damage numbers and the tombstone run on; the shot is ms after the key moment:
    // slam: the first slam's box shows; the player steps just outside it.
    // safe: the same, but he steps into it.
    // rocks: the first rock shows; the player steps under it (full HP then).
    // dive: the first dive starts, with the player at --at (default x -400): the body comes out there. Until then he is kept alive (in each slam box, HP refilled).
    //       Once it is out he steps 250 px to its right and casts Flame Orb at it.
    private void ShotBossBody(string move, int ms)
    {
        var world = _mapSession.Local!;
        world.SummonBossBody(_mapSession.Id);
        ShotTick(1000); // the body and its arms arrive
        foreach (var m in _mobs.Values) m.Update(1f); // and finish their 1 s fade-in
        world.ForceBossStage3(_mapSession.Id);
        _mobs[world.FightOf(_mapSession.Id)!.BodyUid].Hp /= 5; // the view's HP with the world's (no hit told it)
        RefreshStats();
        Chara!.Hp = MaxHpNow();
        ShotTick(100);
        var fight = world.FightOf(_mapSession.Id)!;
        var body = _mobs[fight.BodyUid];

        void StandAt(float x)
        {
            _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)x, _mapSession.Map.Info.SpawnY)
                ?? throw new InvalidDataException($"--bossbody found no ground at x {x}");
            (_mover.X, _mover.Y) = (x, SceneMath.FootholdY(_mover.Ground, (int)x));
            ResetMotion();
        }
        AreaWarningArt? SlamBox() => _areaWarnings.FirstOrDefault(a => a.Notice != null);
        // The first rock with floor under it, clear of the body (the character is drawn behind it). Follow marks a hit's picture on a character.
        AreaWarningArt? Rock() => _areaWarnings.FirstOrDefault(a => a.Notice == null && a.Follow == null && Math.Abs(a.X - body.X) > 220 &&
            SceneMath.GroundBelow(_mapSession.Map.Footholds, (int)a.X, _mapSession.Map.Info.SpawnY) != null);

        int? at = null; // ms of the world at the key moment
        bool cast = false;
        for (int now = 0; at == null || now - at < ms; now += 16)
        {
            if (now > 60000) throw new InvalidDataException($"--bossbody {move}: the move never came");
            if (at == null && move is "slam" or "safe" && SlamBox() is { } box)
            {
                at = now;
                StandAt(move == "safe" ? box.X : box.X + (box.X > 0 ? -220 : 220));
            }
            if (at == null && move == "rocks" && Rock() is { } rock)
            {
                at = now;
                StandAt(rock.X);
                Chara.Hp = MaxHpNow();
            }
            if (move == "dive")
            {
                if (at == null)
                {
                    Chara.Hp = MaxHpNow();
                    if (SlamBox() is { } safe) StandAt(safe.X);
                    if (body.Action == "attack9")
                    {
                        at = now;
                        StandAt(_shot.At?.X ?? -400);
                    }
                }
                else if (!cast && body.Action == "skillAfter7" && body.Spine!.Time >= 1.3f) // out and whole again
                {
                    cast = true;
                    StandAt(body.X + 250);
                    _mover.FacingRight = false;
                    var orb = _wzSkills[WzSkillData.FlameOrb];
                    world.SkillStrike(_mapSession.Id, _mover.X, _mover.Y, false, new Random(1), ShotBuild(), orb.SkillId, (int)orb.Value("damage", orb.MaxLevel));
                }
            }
            ShotTick(16);
            _combat.Fighter.Tick(16);
            if (_combat.Death.Dead) _combat.Death.Tick(16f);
            _shake.Update(0.016f);
            foreach (var m in _mobs.Values) if (!m.Bound) m.Update(0.016f);
            foreach (var a in _areaWarnings) a.Update(0.016f);
            CollectDeadAreaWarnings();
            foreach (var n in _numbers) TreeUpdate.UpdateObject(n.Owner, 0.016f);
            PoolSweep.CollectDead(_numbers, _world, _numberPool);
        }
        Console.WriteLine($"bossbody {move} {ms} ms: stage {fight.Stage}, body at {body.X:F0} {body.Action} {body.Spine!.Time * 1000:F0} ms, hp {body.Hp}/{body.MaxHp}, " +
                          $"boxes and rocks [{string.Join(", ", _areaWarnings.Where(a => a.Follow == null).Select(a => $"{(a.Notice != null ? "box" : "rock")} {a.X:F0}"))}], " +
                          $"player at {_mover.X:F0},{_mover.Y:F0} hp {Chara.Hp}/{MaxHpNow()}, dead {_combat.Death.Dead}, slow {_combat.Fighter.SlowLeftMs} ms");
        SnapCamera();
    }

    // --aiticks <n>: n 100ms AI steps at the posed feet. Moves and respawns
    // show; touches don't (the demo must not die mid-pose) unless --worldhurts
    // asks for the world's Hurts to land (a ball hit shows its number and flash).
    // The client hazards step like a live frame first, so a normal mob's shot
    // (a HazardOrb) flies at its speed. Zero ticks skips.
    private void RunShotAi()
    {
        for (int i = 0; i < _shot.Aiticks; i++)
        {
            StepHazardsAndDebuffs(100f, allowInput: false);
            ShotTick(100);
            // A normal mob's attack effect (AttackEffects, e.g. the type-7 turn) waits its EffectAfter and plays its frames: nothing else in a shot steps it.
            foreach (var a in _areaWarnings) a.Update(0.1f);
            CollectDeadAreaWarnings();
        }
    }

    // --bossmob <id> --bossat <x,y>: stage one Spine mob before the player and pose its rig. --at places the
    // player's feet on the ground nearest below that height. --spinepage, --anim/--ms, --bosshide, --bossmark,
    // --bosshp and --bossdmg read the same MobArt state T46 will drive. The damage is one real ApplyHit (never
    // lethal here); a finished die1 is collected like any dead mob, so the shot named for the removal shows no mob.
    private void PoseBossMob()
    {
        const int uid = 900001;
        if (_shot.BossFlame) _mapSession.SetPlatforms(true); // before --at places the player: he may stand on a side platform
        if (_shot.At is { } at)
        {
            _mover.X = at.X;
            _mover.Ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, at.X, at.Y ?? _mapSession.Map.Info.SpawnY)
                ?? throw new InvalidDataException($"--bossmob found no ground at x {at.X}");
            _mover.Y = SceneMath.FootholdY(_mover.Ground, at.X);
            ResetMotion();
        }
        var data = LoadMob(_shot.BossMob);
        if (data.Spine == null) throw new InvalidDataException($"--bossmob {_shot.BossMob} is not a Spine mob");
        var atBoss = _shot.BossAt!.Value;
        long maxHp = data.MaxHp;
        long hp = Math.Max(1, (long)Math.Round(maxHp * ((_shot.BossHp ?? 100) / 100.0)));
        ApplySpawn(uid, _shot.BossMob, atBoss.X, atBoss.Y, maxHp, hp);
        var m = _mobs[uid];
        m.FadeAlpha = (_shot.BossFade ?? 100) / 100f; // a still shot stages the asked moment, not a live fade
        m.FadeIn = false;
        if (_shot.SpinePage != null) m.SetSpinePage(_shot.SpinePage);
        if (_shot.BossHide != null)
            foreach (string slot in _shot.BossHide.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                m.SetSpineSlot(slot, false);
        m.ChainLayers = _shot.BossMark;
        m.SetAction(_shot.SpineAnim ?? m.Idle);
        if (_shot.BossDmg > 0)
            ApplyHit(uid, _shot.BossDmg, Math.Max(1, m.Hp - _shot.BossDmg), true, 0, 0, _shot.Crit, true);
        if (_shot.BossFx != null)
        {
            int colon = _shot.BossFx.IndexOf(':');
            string name = colon < 0 ? _shot.BossFx : _shot.BossFx[..colon];
            string? anim = colon < 0 ? null : _shot.BossFx[(colon + 1)..];
            if (!PlaySpineEffect(uid, name, anim))
                throw new InvalidDataException($"--bossfx: mob {_shot.BossMob} has no spine_effect '{name}'");
        }
        if (_shot.BossCastFx is { } castFx)
        {
            SpawnCastFx(castFx, atBoss.X, atBoss.Y, true);
            if (_effects.Fx.Count > 0) _effects.Fx[0].Frame = 5; // mid-effect, like the skill pose's frozen frame
        }
        if (_shot.BossArms) PoseBossArms(atBoss);
        PoseBossArmActs();
        if (_shot.ArmGrab is var (grab, grabArm)) PoseArmGrab(grab, grabArm);
        if (_shot.BossStatues) PoseBossStatues(atBoss);
        if (_shot.BossPetrified) PoseBossPetrified(atBoss);
        if (_shot.BossFlame || _shot.BossFlame2) PoseBossFlame();
        if (_shot.BossWall) PoseBossWall(atBoss);
        if (_shot.Drop) PoseDropZ(); // the layer shot: a bag drop at the player's feet beside the boss pose
        if (_shot.BossWarn is { } warn)
            foreach (int x in warn.Xs) ApplyAreaWarning(new AreaWarningEvent(uid, warn.Action, x, atBoss.Y));
        int ms = _shot.SpineMs ?? 0;
        if (ms > 0) m.Update(ms / 1000f);
        if (_shot.MobPower) PoseMobPower(ms);
        if (_shot.BossWarn is { } shown)
        {
            foreach (var a in _areaWarnings) a.Update(ms / 1000f);
            CollectDeadAreaWarnings();
            Console.WriteLine($"bosswarn {shown.Action} at {ms} ms: {_areaWarnings.Count} shown{(_areaWarnings.Count > 0 ? $", frame {_areaWarnings[0].Frame}" : "")}");
        }
        bool removed = m.Owner.Dead;
        if (removed) MobArt.CollectDead(_mobs, _world, _markStacks, _mobDots);
        Console.WriteLine($"bossmob {_shot.BossMob}: at {atBoss.X},{atBoss.Y}, action {m.Action}, anim {m.Spine!.AnimationName} at {ms} ms, " +
                          $"page {(m.SpinePage.Length == 0 ? "main" : m.SpinePage)}, hp {m.Hp}/{m.MaxHp}, " +
                          $"height {m.BodyHeight:F0}, width {m.BodyWidth:F0}, chain {m.ChainLayers}, removed {removed}, " +
                          $"hitBlend {m.HitBlendMs:F0} ms, effect {(m.EffectName == null ? "none" : $"{m.EffectName} {m.Effect!.AnimationName} at {m.Effect.Time * 1000:F0} ms")}");
        SnapCamera();
    }

    // --bossarms (with --bossmob 8800102): the fight's eight arms at the staged
    // body's own origin (MobWorld.ArmPlaces, T-20261222174839 — keep in sync);
    // each arm's visible place comes from its rig. --bossregen stages them
    // mid-regeneration instead: the regen opening, advanced 0.3 s into its 2 s
    // shaping.
    private void PoseBossArms((int X, int Y) atBoss)
    {
        (int Dx, int Up, bool Facing)[] places =
        {
            (0, 0, false), (0, 0, false), (0, 0, false), (0, 0, false),
            (0, 0, true), (0, 0, true), (0, 0, true), (0, 0, true),
        };
        for (int i = 0; i < places.Length; i++)
        {
            int mobId = 8800103 + i;
            long maxHp = LoadMob(mobId).MaxHp;
            int ax = atBoss.X + places[i].Dx, ay = atBoss.Y - places[i].Up;
            Console.WriteLine($"bossarm {mobId}: at {ax},{ay} (body at {atBoss.X},{atBoss.Y})");
            ApplySpawnFull(900002 + i, mobId, ax, ay, maxHp, maxHp,
                places[i].Facing, _shot.BossRegen ? "regen" : "", 0);
            var m = _mobs[900002 + i];
            m.FadeAlpha = 1;
            m.FadeIn = false;
            if (_shot.BossRegen) m.Update(0.3f); // into the 2 s arm_create: slot alpha still ramping (the shaping), arms mid-sweep
            if (i == 0 && _shot.BossDmg > 0) // --bossdmg also lands one hit on the top-left arm: its bar and number anchor proof
            {
                ApplyHit(900002 + i, _shot.BossDmg, maxHp - _shot.BossDmg, true, 0, 0, false, true);
                // Age that arm's number 0.7 s: risen ~22 px and half-faded, so the
                // frozen shot shows the number having left the hand while the HP
                // bar it was covering stands revealed at the same anchor.
                foreach (var n in _numbers)
                    if (n.MobUid == 900002 + i) TreeUpdate.UpdateObject(n.Owner, 0.7f);
            }
        }
    }

    // --armslam / --armclap (T-20261222220524): the chosen staged arms play their slam (skill1) or their row's clap (skill3) and stand at --ms of it. Arm N is mob 8800102+N
    // (uid 900001+N); the clap rows upper / middle / lower are arms 5 / 6 / 7. Update(0) fires the action's start event (it starts the effect), the second Update runs both to the time.
    // From the slam's hit time on, a player in a slamming arm's circle is hit, and from the clap's laser on a player in a clapping arm's row (the fight's own boxes, T-20261222220526,
    // T-20261222220528). --manawave puts him up in the air first and --skill casts a buff first (Ethereal Form: nothing hits).
    private void PoseBossArmActs()
    {
        if (_shot.ManaWave != null) PoseManaWave();
        if (_shot.Skill != 0)
        {
            if (_shot.Hp > 0) Chara!.Hp = _shot.Hp; // --hp: the HP before the cast (Ethereal Form costs HP)
            CastBuff(_wzSkills[_shot.Skill]);
        }
        var acts = _shot.ArmSlam.Select(arm => (arm, action: "skill1")).ToList();
        acts.AddRange(_shot.ArmClap.Select(row => (arm: 4 + row, action: "skill3")));
        foreach (var (arm, action) in acts)
        {
            _mobs[900001 + arm].SetAction(action);
            _mobs[900001 + arm].Update(0);
        }
        for (int left = _shot.SpineMs ?? 0; left > 0; left -= 16) // in steps, so the screen shake the art triggers is as old at --ms as in the game
        {
            float dt = Math.Min(16, left) / 1000f;
            _shake.Update(dt);
            foreach (var (arm, _) in acts) _mobs[900001 + arm].Update(dt);
        }
        if (acts.Count > 0) Console.WriteLine($"shake: {ShakeY} px at {_shot.SpineMs ?? 0} ms");
        foreach (var (arm, action) in acts)
        {
            var m = _mobs[900001 + arm];
            Console.WriteLine($"armact {m.Mob}: {action} at {_shot.SpineMs ?? 0} ms, action {m.Action}, effect {(m.EffectName == null ? "none" : $"{m.EffectName} {m.Effect!.AnimationName} at {m.Effect.Time * 1000:F0} ms")}");
            bool slam = action == "skill1";
            if ((_shot.SpineMs ?? 0) < (slam ? BossFight.SlamHitMs : BossFight.ClapHitMs)) continue;
            var who = CharaBox.At(_mover.X, _mover.Y, _mover.Action == "prone");
            if (!(slam ? BossFight.InSlamBox(m.X + BossFight.SlamCircleX(arm - 1), m.Y, who) : BossFight.InClapBox(m.X, BossFight.ClapRowY(arm - 1), who))) continue;
            ApplyFixedHurt(new FixedHurtEvent(_mapSession.Id, slam ? BossFight.SlamDamagePct : BossFight.ClapDamagePct));
            Console.WriteLine($"{(slam ? "slam: in the circle" : "clap: in the row")} of {m.Mob} at {_mover.X:F0},{_mover.Y:F0}: hp {_save!.Slots[_slot]!.Hp}, dead {_combat.Death.Dead}");
        }
        if (acts.Count > 0 && _save?.Slots[_slot] is { } chara)
            Console.WriteLine($"armact: player at {_mover.X:F0},{_mover.Y:F0}, hp {chara.Hp}, dead {_combat.Death.Dead}");
    }

    // --armgrab <hold|hold_stand|hold_fail>:<arm> (T-20261224152013): a grab arm (Arm N = mob 8800102+N; 4 and 8 cannot grab) plays that part of the grab and stands
    // at --ms of it. In hold_stand, and in hold from the catch (BossFight.GrabCatchMs) on, the player is in its hand; hold_fail comes back empty. Picture only: the rules are BossFight.TickGrabs.
    private void PoseArmGrab(string grab, int arm)
    {
        var m = _mobs[900001 + arm];
        int ms = _shot.SpineMs ?? 0;
        m.SetAction(grab switch { "hold" => "attack1", "hold_stand" => "holdStand", _ => "holdFail" });
        m.Update(0); // the pose's start: the bones are placed even at --ms 0
        for (int left = ms; left > 0; left -= 16) m.Update(Math.Min(16, left) / 1000f);
        bool held = grab == "hold_stand" || grab == "hold" && ms >= BossFight.GrabCatchMs;
        if (held) (_mover.X, _mover.Y) = HeldFeet(m);
        Console.WriteLine($"armgrab {m.Mob}: {grab} at {ms} ms, action {m.Action}, anim {m.Spine!.AnimationName}, held {held}, player at {_mover.X:F0},{_mover.Y:F0}");
    }

    // --bossstatues: the body's MobSkill 201/172 ten (8800111..8800115 twice each) at
    // the fight's statue row.
    private void PoseBossStatues((int X, int Y) atBoss)
    {
        int[] ids = { 8800111, 8800111, 8800112, 8800112, 8800113, 8800113, 8800114, 8800114, 8800115, 8800115 };
        int[] offsets = { -530, -435, -340, -245, -150, 150, 245, 340, 435, 530 };
        for (int i = 0; i < ids.Length; i++)
            PoseFightExtra(900020 + i, ids[i], atBoss.X + offsets[i], atBoss.Y);
    }

    // --bosspetrified: one petrified regen mob (8800130) beside the staged body.
    private void PoseBossPetrified((int X, int Y) atBoss) => PoseFightExtra(900040, 8800130, atBoss.X - 200, atBoss.Y);

    // --bossflame/--bossflame2: the fight's Fury's Flame (or its remnant 8800120) on
    // its WZ fixedPos ground (-60, 70 absolute, MobWorld.FlameFixedX/Y — keep in
    // sync). The side platforms stand with --bossflame only (they follow 8800117).
    private void PoseBossFlame()
    {
        int mobId = _shot.BossFlame2 ? 8800120 : 8800117;
        PoseFightExtra(900060, mobId, -60, 70);
        _mapSession.SetPlatforms(!_shot.BossFlame2);
        var flame = _mobs[900060];
        Console.WriteLine($"bossflame {mobId}: at -60,{flame.Y:F0}, platforms {(_shot.BossFlame2 ? "hidden" : "shown")}");
        if (_shot.BossFlame && _shot.At != null && BossFight.InFlameBox(flame.X, flame.Y, CharaBox.At(_mover.X, _mover.Y, _mover.Action == "prone"))) // --at in the fire: from full HP, burnt once (T-20261222220528)
        {
            Chara!.Hp = MaxHpNow();
            ApplyHurt(flame.Data.Touch, 900060, mobId);
        }
        if (_shot.BossFlame && _save?.Slots[_slot] is { } chara)
            Console.WriteLine($"bossflame: player at {_mover.X:F0},{_mover.Y:F0}, hp {chara.Hp}, max {MaxHpNow()}");
    }

    // --bosswall: the Stone Wall (8800118) at the staged body's ground spot (where
    // 201/175's no-fixedPos summon plants it, MobWorld.SummonStoneWall).
    private void PoseBossWall((int X, int Y) atBoss)
    {
        PoseFightExtra(900070, 8800118, atBoss.X, atBoss.Y);
        Console.WriteLine($"bosswall 8800118: at {atBoss.X},{atBoss.Y}");
    }

    // One solid fight-extra mob on the ground below the given height (the shared
    // staging step of the three poses above; a still shot stages the solid moment).
    private void PoseFightExtra(int uid, int mobId, int x, int belowY)
    {
        var ground = SceneMath.GroundBelow(_mapSession.Map.Footholds, x, belowY)
            ?? throw new InvalidDataException($"the staged fight mob {mobId} found no ground at x {x}");
        float y = SceneMath.FootholdY(ground, x);
        long maxHp = LoadMob(mobId).MaxHp;
        ApplySpawn(uid, mobId, x, y, maxHp, maxHp);
        var m = _mobs[uid];
        m.FadeAlpha = 1;
        m.FadeIn = false;
    }

    // The posed build; --crit forces a 100% crit rate so the real chain shows the critical number.
    private Build ShotBuild() => _shot.Crit ? CurrentBuild() with { CritPct = 100 } : CurrentBuild();

    // One world step at the posed feet: the balls that arrived strike (shown unless asked not to), the mobs move.
    // --mark <1..3>: stand the character beside the first mob (facing it) and set that many Empirical Knowledge stacks on it. The mark
    // art then draws over its head (DrawMark), proving the 1/2/3 stack styles without a random proc.
    private void PoseMarks()
    {
        var world = _mapSession.Local!; // StartLocalWorld just built it
        var first = world.MobsOn(_mapSession.Id).FirstOrDefault()
            ?? throw new InvalidDataException($"--mark needs mobs, map {_mapSession.Id} has none");
        const int standOff = 140;
        _mover.X = first.X + standOff; // stand to the right of the first mob, facing it
        _mover.Ground = SceneMath.ArrivalGround(_mapSession.Map.Footholds, (int)_mover.X, (int)first.Y)
            ?? throw new InvalidDataException($"--mark found no ground near mob {first.Mob}");
        _mover.Y = SceneMath.FootholdY(_mover.Ground, (int)_mover.X);
        ResetMotion();
        _mover.FacingRight = false;
        _mover.Action = "stand1";
        _combat.Frame = 0;
        world.SetMarkStacks(first.Uid, 0, Math.Min(_shot.Mark, 3), 600000);
        SnapCamera();
    }

    private List<(MobWorld.Hit hit, int attacker)> ShotTick(int ms, bool showStrikes = true)
    {
        var world = _mapSession.Local!; // StartLocalWorld just built it
        var players = new List<(int id, int map, float x, float y)> { (0, _mapSession.Id, _mover.X, _mover.Y) };
        world.Players.SetProne(0, _mover.Action == "prone");
        var ev = world.Tick(ms, players);
        world.DiscardChangeQueues(); // a shot reads stacks and DoT icons from the world, so the queues are not sent anywhere
        if (showStrikes)
        {
            foreach (var s in ev.Strikes) ApplyHit(s.hit.Uid, s.hit.Damage, s.hit.HpLeft, true, s.hit.Exp, s.hit.Skill, s.hit.Crit, s.hit.Settle, s.hit.MpGain, s.hit.Dot);
            DrainDrops(world, animate: false);
        }
        ApplyWorldFx(world); // a hit that landed in this step may have started Ignite's wall or armed a blast
        foreach (var mv in ev.Moves) ApplyMove(mv.Uid, mv.X, mv.Y, mv.FacingRight);
        if (_shot.WorldHurts) // --worldhurts: the world's hurts land (the dodge roll is fixed at 1, like --hurt)
            foreach (var h in ev.Hurts)
                if (ApplyHurt(h.Damage, h.Uid, h.Mob, 1.0, h.Status, h.StatusMs))
                    break;
        // The shot runs the world: its poses advance too (a normal mob's attack1
        // and its effect frames show after --aiticks); a bound mob stays frozen.
        foreach (var m in _mobs.Values) m.Update(ms / 1000f);
        ApplySpawns(ev.Spawns);
        foreach (var t in ev.Takes)
        {
            _localCashDrops.Remove(t.uid);
            if (_drops.Remove(t.uid, out var gone)) _world.RemoveChild(gone.Owner);
        }
        foreach (var t in ev.MobTakes) ApplyMobTake(t.uid); // the shot mirror of the local tick (T-20261222110325)
        return ev.Strikes;
    }
}
