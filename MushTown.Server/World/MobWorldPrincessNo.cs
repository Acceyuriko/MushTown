using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Server;

// Princess No (9450022, 500B HP) server lifecycle, PatternSystem 8000/00 patterns 000..003 (PNO-2),
// and Eight Trigrams state machine + hold-to-dispel (PNO-3).
public sealed partial class MobWorld
{
    private readonly Dictionary<int, PrincessNoFight> _pnoFights = new();
    private PrincessNoData.PatternTable? _pnoPatternTable;
    private PrincessNoData.TrigramTable? _pnoTrigramTable;

    public PrincessNoFight? PrincessNoFightOf(int map) => _pnoFights.GetValueOrDefault(RoomKey(map));

    public bool IsPrincessNoBossAlive => _pnoBossUid != 0 && LiveByUid(_pnoBossUid) != null;

    private PrincessNoData.PatternTable LoadPrincessNoPatterns()
    {
        if (_pnoPatternTable != null) return _pnoPatternTable;
        string path = Path.Combine(_assetsDir, "pno", "patterns.json");
        var table = JsonSerializer.Deserialize<PrincessNoData.PatternTable>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"failed to deserialize {path}");
        if (table.Patterns.Count < 4)
            throw new InvalidDataException($"{path}: expected at least patterns 000..003");
        return _pnoPatternTable = table;
    }

    private PrincessNoData.TrigramTable LoadPrincessNoTrigrams()
    {
        if (_pnoTrigramTable != null) return _pnoTrigramTable;
        string path = Path.Combine(_assetsDir, "pno", "trigrams.json");
        var table = JsonSerializer.Deserialize<PrincessNoData.TrigramTable>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"failed to deserialize {path}");
        if (table.Trigrams.Count != 5)
            throw new InvalidDataException($"{path}: expected 5 trigrams");
        return _pnoTrigramTable = table;
    }

    private void StartPrincessNoFight(int map)
    {
        if (_pnoBossUid != 0 && LiveByUid(_pnoBossUid) != null) return;
        var fight = new PrincessNoFight(map, LoadPrincessNoPatterns(), LoadPrincessNoTrigrams());
        _pnoFights[map] = fight;
        var st = _assets.Mob(PrincessNoData.BossMob);
        var m = Plant(_uids.NextMob(), PrincessNoData.BossMob, map, PrincessNoData.BossStartX, PrincessNoData.BossGroundY, st);
        m.MaxHp = PrincessNoData.BossMaxHp;
        m.Hp = PrincessNoData.BossMaxHp;
        m.Rooted = true;
        m.Harmless = true; // scripted attacks/patterns handled by TickPrincessNo
        m.FacingRight = false;
        _pnoBossUid = m.Uid;
        fight.BossUid = m.Uid;
        AddMob(m);
        FightSpawn(m, facingRight: false, firstAction: "stand");
        Events.Raise(new BossStateEvent(map, PrincessNoData.BossMob, 1));
        Events.Raise(fight.ToTrigramEvent());
    }

    private void EndPrincessNoFight(PrincessNoFight f, bool failed)
    {
        ClearPrincessNoHazards(f);
        f.PendingAttacks.Clear();
        f.HoldingPlayers.Clear();
        f.ClearHold();
        Array.Clear(f.TrigramStates);
        Array.Clear(f.TrigramTimersMs);
        ClearHazards(f.Map);
        foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map == PrincessNoData.WaitingMap).ToList())
            _drops.Remove(drop);
        var boss = LiveByUid(f.BossUid);
        if (boss != null)
        {
            boss.Invincible = false;
            RemoveFightMob(boss);
        }
        if (failed) f.Fail();
        else f.Clear();
        _pnoFights.Remove(f.Map);
        _pnoBossUid = 0;
        Events.Raise(new PnoTrigramEvent(f.Map, 0, -1, -1, 0, f.Trigrams.KeyDownHoldTimeMs, -1));
        Events.Raise(new BossStateEvent(f.Map, 0, 0));
        Events.Raise(new BossStateEvent(PrincessNoData.WaitingMap, 0, 0));
    }

    private void ClearPrincessNoHazards(PrincessNoFight f)
    {
        foreach (int uid in f.ActiveHazardUids.ToList())
            Events.Raise(new HazardClearEvent(uid, f.Map));
        f.ActiveHazardUids.Clear();
    }

    private void RaisePrincessNoRoomState(int battleMap, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(battleMap);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == PrincessNoData.WaitingMap))
            Events.Raise(state with { Map = PrincessNoData.WaitingMap });
    }

    public void SetPnoHold(int map, int playerId, bool holding)
    {
        if (!_pnoFights.TryGetValue(RoomKey(map), out var f)) return;
        if (holding)
        {
            if (Players.IsDead(playerId)) return;
            f.HoldingPlayers.Add(playerId);
        }
        else
        {
            f.HoldingPlayers.Remove(playerId);
            if (f.HolderPlayerId == playerId)
            {
                f.ClearHold();
                Events.Raise(f.ToTrigramEvent());
            }
        }
    }

    public bool ForceTrigramStateForTest(int map, int index, byte state)
    {
        if (!_pnoFights.TryGetValue(RoomKey(map), out var f) || index is < 0 or >= 5) return false;
        f.TrigramStates[index] = state;
        f.TrigramTimersMs[index] = state == PrincessNoData.TrigramStopable
            ? f.Trigrams.KeyDownAbleTimeMs
            : state == PrincessNoData.TrigramActive ? f.Trigrams.ActiveTimeMs : 0;
        if (state != PrincessNoData.TrigramStopable && f.HoldTrigramIndex == index)
            f.ClearHold();
        Events.Raise(f.ToTrigramEvent(state == PrincessNoData.TrigramStopable ? (sbyte)0 : state == PrincessNoData.TrigramActive ? (sbyte)1 : (sbyte)-1));
        return true;
    }

    private void TickPrincessNo(PrincessNoFight f, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves)
    {
        if (f.Cleared || f.Failed) return;
        if (RequireBossReady && (!_rooms.TryGetValue(f.Map, out var room) || !room.Started)) return;
        var boss = LiveByUid(f.BossUid);
        if (boss == null || boss.Hp <= 0) return;

        var living = players.Where(p => p.map == f.Map && !Players.IsDead(p.id)).ToList();

        // Eight Trigrams continue ticking & remain dispellable even while Princess No is bound.
        TickPrincessNoTrigrams(f, ms, living);

        // Bind completely freezes Princess No AI scheduling, telegraphs, and pending attack resolution.
        if (boss.Statuses.Has(MobStatusKind.Bind)) return;

        // Advance cooldowns.
        if (f.GlobalCdMs > 0) f.GlobalCdMs = Math.Max(0, f.GlobalCdMs - ms);
        if (f.ActionBusyMs > 0) f.ActionBusyMs = Math.Max(0, f.ActionBusyMs - ms);
        foreach (string code in f.PatternCds.Keys.ToList())
            if (f.PatternCds[code] > 0)
                f.PatternCds[code] = Math.Max(0, f.PatternCds[code] - ms);

        // Advance pending attacks (copy list so detonation can enqueue the next purple circle).
        for (int i = f.PendingAttacks.Count - 1; i >= 0; i--)
        {
            var p = f.PendingAttacks[i];
            p.DelayMs -= ms;
            if (p.DelayMs > 0) continue;
            f.PendingAttacks.RemoveAt(i);
            ResolvePrincessNoPending(f, boss, p, living, moves);
        }

        if (f.GlobalCdMs > 0 || f.ActionBusyMs > 0 || living.Count == 0) return;

        // Pick an eligible pattern from 000..003 (004 Sakura Shower belongs to PNO-4).
        var candidates = new List<PrincessNoData.PatternDef>();
        foreach (string code in new[] { "000", "001", "002", "003" })
        {
            if (f.PatternCds.GetValueOrDefault(code, 0) > 0) continue;
            var def = f.Table.Find(code);
            if (def == null) continue;
            if (def.NeedTargetInAttackRange)
            {
                bool inLeft = living.Any(p => PrincessNoFight.OverlapsPlayer(PrincessNoFight.PatternBox(def, boss.X, boss.Y, false), p.x, p.y, Players.IsProne(p.id)));
                bool inRight = living.Any(p => PrincessNoFight.OverlapsPlayer(PrincessNoFight.PatternBox(def, boss.X, boss.Y, true), p.x, p.y, Players.IsProne(p.id)));
                if (!inLeft && !inRight) continue;
            }
            candidates.Add(def);
        }
        if (candidates.Count == 0) return;

        var chosen = candidates[f.Rng.Next(candidates.Count)];
        StartPrincessNoPattern(f, boss, chosen, living);
    }

    private void TickPrincessNoTrigrams(PrincessNoFight f, int ms, List<(int id, int map, float x, float y)> living)
    {
        bool dirty = false;
        sbyte notice = -1;

        // 1. Periodic activation: every 40s pick one Inactive trigram randomly -> Stopable (12s window).
        f.TrigramActivateCdMs -= ms;
        if (f.TrigramActivateCdMs <= 0)
        {
            f.TrigramActivateCdMs = f.Trigrams.ActivateIntervalMs;
            var inactive = new List<int>();
            for (int i = 0; i < 5; i++)
                if (f.TrigramStates[i] == PrincessNoData.TrigramInactive) inactive.Add(i);
            if (inactive.Count > 0)
            {
                int pick = inactive[f.Rng.Next(inactive.Count)];
                f.TrigramStates[pick] = PrincessNoData.TrigramStopable;
                f.TrigramTimersMs[pick] = f.Trigrams.KeyDownAbleTimeMs;
                dirty = true;
                notice = 0;
            }
        }

        // 2. Per-trigram timers: Stopable (12s) -> Active (120s) -> Inactive.
        for (int i = 0; i < 5; i++)
        {
            byte st = f.TrigramStates[i];
            if (st == PrincessNoData.TrigramInactive) continue;
            f.TrigramTimersMs[i] -= ms;
            if (f.TrigramTimersMs[i] > 0) continue;

            if (st == PrincessNoData.TrigramStopable)
            {
                f.TrigramStates[i] = PrincessNoData.TrigramActive;
                f.TrigramTimersMs[i] = f.Trigrams.ActiveTimeMs;
                if (f.HoldTrigramIndex == i) f.ClearHold();
                dirty = true;
                notice = 1;
            }
            else if (st == PrincessNoData.TrigramActive)
            {
                f.TrigramStates[i] = PrincessNoData.TrigramInactive;
                f.TrigramTimersMs[i] = 0;
                dirty = true;
            }
        }

        // 3. Hold-to-dispel progress (3s continuous hold inside LT..RB of a Stopable trigram).
        bool holderValid = false;
        if (f.HolderPlayerId >= 0 && f.HoldTrigramIndex is >= 0 and < 5
            && f.TrigramStates[f.HoldTrigramIndex] == PrincessNoData.TrigramStopable
            && f.HoldingPlayers.Contains(f.HolderPlayerId))
        {
            var def = f.Trigrams.Trigrams[f.HoldTrigramIndex];
            var hp = living.FirstOrDefault(p => p.id == f.HolderPlayerId);
            if (hp.map == f.Map && def.ContainsPlayer(hp.x, hp.y))
                holderValid = true;
        }
        if (!holderValid && f.HolderPlayerId >= 0)
        {
            f.ClearHold();
            dirty = true;
        }
        if (f.HolderPlayerId < 0 && f.HoldingPlayers.Count > 0)
        {
            foreach (var pl in living)
            {
                if (!f.HoldingPlayers.Contains(pl.id)) continue;
                int hit = -1;
                for (int i = 0; i < 5; i++)
                    if (f.TrigramStates[i] == PrincessNoData.TrigramStopable && f.Trigrams.Trigrams[i].ContainsPlayer(pl.x, pl.y))
                    { hit = i; break; }
                if (hit >= 0)
                {
                    f.HolderPlayerId = pl.id;
                    f.HoldTrigramIndex = hit;
                    f.HoldMs = 0;
                    dirty = true;
                    break;
                }
            }
        }
        if (f.HolderPlayerId >= 0 && f.HoldTrigramIndex is >= 0 and < 5)
        {
            f.HoldMs += ms;
            dirty = true;
            if (f.HoldMs >= f.Trigrams.KeyDownHoldTimeMs)
            {
                f.TrigramStates[f.HoldTrigramIndex] = PrincessNoData.TrigramInactive;
                f.TrigramTimersMs[f.HoldTrigramIndex] = 0;
                f.ClearHold();
                notice = 3;
            }
        }

        if (dirty) Events.Raise(f.ToTrigramEvent(notice));
    }

    public bool StartPrincessNoPatternForTest(int map, string code, float? targetX = null)
    {
        if (!_pnoFights.TryGetValue(map, out var f)) return false;
        var boss = LiveByUid(f.BossUid);
        var def = f.Table.Find(code);
        if (boss == null || def == null || boss.Statuses.Has(MobStatusKind.Bind)) return false;
        var living = targetX.HasValue
            ? new List<(int id, int map, float x, float y)> { (1, map, targetX.Value, PrincessNoData.BossGroundY) }
            : _tickPlayers.Where(p => p.map == map && !Players.IsDead(p.id)).ToList();
        StartPrincessNoPattern(f, boss, def, living);
        return true;
    }

    private void StartPrincessNoPattern(
        PrincessNoFight f, Mob boss, PrincessNoData.PatternDef def,
        List<(int id, int map, float x, float y)> living)
    {
        var target = living.Count > 0 ? living[f.Rng.Next(living.Count)] : (id: 0, map: f.Map, x: boss.X - 100f, y: boss.Y);
        boss.FacingRight = target.x > boss.X;
        sbyte facing = (sbyte)(boss.FacingRight ? 1 : -1);
        f.PatternCds[def.Code] = def.CooltimeMs;
        f.GlobalCdMs = f.Table.GlobalCooltimeMs;

        switch (def.Code)
        {
            case "000": // Flamethrower: skill1, 10% x6 every X=250ms starting at AttackDelay=1400ms
                Events.Raise(new MobActionEvent(boss.Uid, def.Actions[0], facing));
                f.ActionBusyMs = def.Y > 0 ? def.Y : 2800;
                int fInterval = def.X > 0 ? def.X : 250;
                for (int k = 0; k < PrincessNoData.FlamethrowerHits; k++)
                {
                    f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                    {
                        Kind = PrincessNoFight.PendingKind.FlamethrowerTick,
                        PatternCode = "000",
                        DelayMs = def.AttackDelayMs + k * fInterval,
                        DamagePct = def.FixDamR,
                        OriginX = boss.X,
                        OriginY = boss.Y,
                        FacingRight = boss.FacingRight,
                    });
                }
                break;

            case "001": // Water Strike: skill2, 20% x3 every X=400ms starting at AttackDelay=1400ms
                Events.Raise(new MobActionEvent(boss.Uid, def.Actions[0], facing));
                f.ActionBusyMs = def.Y > 0 ? def.Y : 2600;
                int wInterval = def.X > 0 ? def.X : 400;
                for (int k = 0; k < PrincessNoData.WaterStrikeHits; k++)
                {
                    f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                    {
                        Kind = PrincessNoFight.PendingKind.WaterStrikeTick,
                        PatternCode = "001",
                        DelayMs = def.AttackDelayMs + k * wInterval,
                        DamagePct = def.FixDamR,
                        OriginX = boss.X,
                        OriginY = boss.Y,
                        FacingRight = boss.FacingRight,
                    });
                }
                break;

            case "002": // Purple Explosions: skill3, Y=3 sequential warning circles (X=1500ms interval), 40% each
                Events.Raise(new MobActionEvent(boss.Uid, def.Actions[0], facing));
                int count = def.Y > 0 ? def.Y : PrincessNoData.PurpleExplosionsCount;
                int warnMs = def.X > 0 ? def.X : 1500;
                f.ActionBusyMs = Math.Max(def.Z, warnMs);
                SpawnPurpleCircle(f, def, target.x, PrincessNoData.BossGroundY, warnMs, remainingAfter: count - 1);
                break;

            case "003": // Teleport Attack: skill4 -> (800ms) skillAfter4 at clamped target.x -> (+750ms) 100% low ground band
                Events.Raise(new MobActionEvent(boss.Uid, def.Actions[0], facing));
                int appearMs = def.SeSounds.FirstOrDefault(s => s.Name == "Attack1")?.DelayMs is > 0 and var d ? d : PrincessNoData.TeleportAppearMs;
                f.ActionBusyMs = appearMs + def.AttackDelayMs + 420;
                float destX = PrincessNoFight.ClampTeleportX(target.x);
                f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                {
                    Kind = PrincessNoFight.PendingKind.TeleportAppear,
                    PatternCode = "003",
                    DelayMs = appearMs,
                    DamagePct = def.FixDamR,
                    OriginX = destX,
                    OriginY = PrincessNoData.BossGroundY,
                    FacingRight = boss.FacingRight,
                });
                break;
        }
    }

    private void SpawnPurpleCircle(PrincessNoFight f, PrincessNoData.PatternDef def, float x, float y, int warnMs, int remainingAfter)
    {
        int warnUid = _nextHazardUid++;
        f.ActiveHazardUids.Add(warnUid);
        Events.Raise(new HazardSpawnEvent(warnUid, f.Map, Net.HazardGround, "pno/fx_002_pre", x, y, y, 0f, warnMs, def.FixDamR, -1, 0));
        f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
        {
            Kind = PrincessNoFight.PendingKind.PurpleDetonate,
            PatternCode = "002",
            DelayMs = warnMs,
            DamagePct = def.FixDamR,
            OriginX = x,
            OriginY = y,
            WarnHazardUid = warnUid,
            PurpleRemaining = remainingAfter,
        });
    }

    private void ResolvePrincessNoPending(
        PrincessNoFight f, Mob boss, PrincessNoFight.PendingAttack p,
        List<(int id, int map, float x, float y)> living, List<Move> moves)
    {
        var def = f.Table.Find(p.PatternCode);
        if (def == null) return;

        switch (p.Kind)
        {
            case PrincessNoFight.PendingKind.FlamethrowerTick:
            case PrincessNoFight.PendingKind.WaterStrikeTick:
                {
                    var box = PrincessNoFight.PatternBox(def, p.OriginX, p.OriginY, p.FacingRight);
                    string hitArt = p.PatternCode == "000" ? "pno/fx_000_hit" : "pno/fx_001_hit";
                    foreach (var pl in living)
                    {
                        if (!PrincessNoFight.OverlapsPlayer(box, pl.x, pl.y, Players.IsProne(pl.id))) continue;
                        if (Players.IsInvincible(pl.id)) continue;
                        Events.Raise(new FixedHurtEvent(f.Map, p.DamagePct, pl.id, ShakeForce: 120));
                        int hitUid = _nextHazardUid++;
                        Events.Raise(new HazardSpawnEvent(hitUid, f.Map, Net.HazardGround, hitArt, pl.x, pl.y, pl.y, 0f, 600, 0, -1, 0));
                    }
                    break;
                }

            case PrincessNoFight.PendingKind.PurpleDetonate:
                {
                    if (p.WarnHazardUid != 0 && f.ActiveHazardUids.Remove(p.WarnHazardUid))
                        Events.Raise(new HazardClearEvent(p.WarnHazardUid, f.Map));

                    int blastUid = _nextHazardUid++;
                    Events.Raise(new HazardSpawnEvent(blastUid, f.Map, Net.HazardGround, "pno/fx_002_attack", p.OriginX, p.OriginY, p.OriginY, 0f, 660, 0, -1, 0));
                    var box = PrincessNoFight.PatternBox(def, p.OriginX, p.OriginY, false);
                    foreach (var pl in living)
                    {
                        if (!PrincessNoFight.OverlapsPlayer(box, pl.x, pl.y, Players.IsProne(pl.id))) continue;
                        if (Players.IsInvincible(pl.id)) continue;
                        Events.Raise(new FixedHurtEvent(f.Map, p.DamagePct, pl.id, ShakeForce: 180));
                        int hitUid = _nextHazardUid++;
                        Events.Raise(new HazardSpawnEvent(hitUid, f.Map, Net.HazardGround, "pno/fx_002_hit", pl.x, pl.y, pl.y, 0f, 600, 0, -1, 0));
                    }
                    if (p.PurpleRemaining > 0 && living.Count > 0)
                    {
                        var nextTarget = living[f.Rng.Next(living.Count)];
                        int warnMs = def.X > 0 ? def.X : 1500;
                        SpawnPurpleCircle(f, def, nextTarget.x, PrincessNoData.BossGroundY, warnMs, p.PurpleRemaining - 1);
                    }
                    break;
                }

            case PrincessNoFight.PendingKind.TeleportAppear:
                {
                    float destX = PrincessNoFight.ClampTeleportX(p.OriginX);
                    boss.X = destX;
                    boss.Y = PrincessNoData.BossGroundY;
                    moves.Add(new Move(boss.Uid, f.Map, boss.X, boss.Y, boss.FacingRight));
                    string afterAction = def.Actions.Count > 1 ? def.Actions[1] : "skillAfter4";
                    Events.Raise(new MobActionEvent(boss.Uid, afterAction, (sbyte)(boss.FacingRight ? 1 : -1)));
                    f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                    {
                        Kind = PrincessNoFight.PendingKind.TeleportHit,
                        PatternCode = "003",
                        DelayMs = def.AttackDelayMs,
                        DamagePct = def.FixDamR,
                        OriginX = destX,
                        OriginY = PrincessNoData.BossGroundY,
                        FacingRight = boss.FacingRight,
                    });
                    break;
                }

            case PrincessNoFight.PendingKind.TeleportHit:
                {
                    var box = PrincessNoFight.PatternBox(def, p.OriginX, p.OriginY, p.FacingRight);
                    foreach (var pl in living)
                    {
                        if (!PrincessNoFight.OverlapsPlayer(box, pl.x, pl.y, Players.IsProne(pl.id))) continue;
                        if (Players.IsInvincible(pl.id)) continue;
                        Events.Raise(new FixedHurtEvent(f.Map, p.DamagePct, pl.id, ShakeForce: 260));
                        int hitUid = _nextHazardUid++;
                        Events.Raise(new HazardSpawnEvent(hitUid, f.Map, Net.HazardGround, "pno/fx_003_hit", pl.x, pl.y, pl.y, 0f, 300, 0, -1, 0));
                    }
                    break;
                }
        }
    }
}
