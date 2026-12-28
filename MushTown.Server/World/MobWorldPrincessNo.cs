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
        ClearPrincessNoSummons(f);
        ClearPrincessNoOrbs(f);
        f.PendingAttacks.Clear();
        f.HoldingPlayers.Clear();
        f.HpRatesTriggered.Clear();
        f.SakuraLeftMs = 0;
        f.SakuraScreenHazardUid = 0;
        Array.Clear(f.TrigramSummonCdMs);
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
            boss.FixedDamage = 0;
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

    private void ClearPrincessNoSummons(PrincessNoFight f, int? onlyTrigramIndex = null)
    {
        for (int i = f.Summons.Count - 1; i >= 0; i--)
        {
            var s = f.Summons[i];
            if (onlyTrigramIndex.HasValue && s.TrigramIndex != onlyTrigramIndex.Value) continue;
            if (LiveByUid(s.Uid) is { } mob) RemoveFightMob(mob);
            f.Summons.RemoveAt(i);
        }
    }

    private void ClearPrincessNoOrbs(PrincessNoFight f)
    {
        foreach (var orb in f.Orbs.ToList())
            Events.Raise(new HazardClearEvent(orb.HazardUid, f.Map));
        f.Orbs.Clear();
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
        if (state == PrincessNoData.TrigramActive)
            f.TrigramSummonCdMs[index] = 0;
        else
            ClearPrincessNoSummons(f, index);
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

        // Existing summons and goldfish projectiles tick before trigrams so newly spawned summons keep full LifeLeftMs.
        TickPrincessNoSummons(f, ms, living);
        TickPrincessNoOrbs(f, ms, living);
        TickPrincessNoTrigrams(f, ms, living);

        // Bind completely freezes Princess No AI scheduling, HP threshold activations, telegraphs, and pending attacks.
        // Binding during 004 Sakura Shower interrupts the cast and restores normal damage immediately.
        if (boss.Statuses.Has(MobStatusKind.Bind))
        {
            CancelPrincessNoSakura(f, boss);
            return;
        }

        // 70% / 50% / 30% HP forced non-black trigram activation (60s each, checked after Bind guard).
        TickPrincessNoHpThresholds(f, boss);

        // Advance cooldowns.
        if (f.GlobalCdMs > 0) f.GlobalCdMs = Math.Max(0, f.GlobalCdMs - ms);
        if (f.ActionBusyMs > 0) f.ActionBusyMs = Math.Max(0, f.ActionBusyMs - ms);
        if (f.SakuraLeftMs > 0)
        {
            f.SakuraLeftMs = Math.Max(0, f.SakuraLeftMs - ms);
            if (f.SakuraLeftMs == 0) boss.FixedDamage = 0;
        }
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

        // Black trigram 4 Active unlocks 004 Sakura Shower (priority 1, CD 60s).
        if (f.TrigramStates[4] == PrincessNoData.TrigramActive
            && f.PatternCds.GetValueOrDefault(PrincessNoData.SakuraPatternCode, 0) <= 0
            && f.Table.Find(PrincessNoData.SakuraPatternCode) is { } sakuraDef)
        {
            StartPrincessNoPattern(f, boss, sakuraDef, living);
            return;
        }

        // Otherwise pick an eligible pattern from 000..003.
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
                f.TrigramSummonCdMs[i] = 0; // spawn general immediately upon activation
                if (f.HoldTrigramIndex == i) f.ClearHold();
                SpawnPrincessNoEelPenalty(f, living);
                dirty = true;
                notice = 1;
            }
            else if (st == PrincessNoData.TrigramActive)
            {
                f.TrigramStates[i] = PrincessNoData.TrigramInactive;
                f.TrigramTimersMs[i] = 0;
                f.TrigramSummonCdMs[i] = 0;
                ClearPrincessNoSummons(f, i);
                if (i == 0) ClearPrincessNoOrbs(f);
                dirty = true;
            }
        }

        // 2b. Active non-black trigrams (0..3) summon their general every 12s.
        for (int i = 0; i < 4; i++)
        {
            if (f.TrigramStates[i] != PrincessNoData.TrigramActive) continue;
            f.TrigramSummonCdMs[i] -= ms;
            if (f.TrigramSummonCdMs[i] > 0) continue;
            var def = f.Trigrams.Trigrams[i];
            f.TrigramSummonCdMs[i] = def.SummonCooltimeMs > 0 ? def.SummonCooltimeMs : 12_000;
            SpawnPrincessNoGeneral(f, i, living);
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

    private void TickPrincessNoHpThresholds(PrincessNoFight f, Mob boss)
    {
        bool dirty = false;
        foreach (int rate in f.Trigrams.HpRates)
        {
            if (f.HpRatesTriggered.Contains(rate)) continue;
            if (boss.Hp * 100L > boss.MaxHp * rate) continue;
            f.HpRatesTriggered.Add(rate);
            var inactive = new List<int>();
            for (int i = 0; i < 4; i++) // non-black trigrams only (0..3)
                if (f.TrigramStates[i] == PrincessNoData.TrigramInactive) inactive.Add(i);
            if (inactive.Count == 0) continue;
            int pick = inactive[f.Rng.Next(inactive.Count)];
            f.TrigramStates[pick] = PrincessNoData.TrigramActive;
            f.TrigramTimersMs[pick] = f.Trigrams.ActiveTimeByHpMs > 0 ? f.Trigrams.ActiveTimeByHpMs : 60_000;
            f.TrigramSummonCdMs[pick] = 0;
            dirty = true;
        }
        if (dirty) Events.Raise(f.ToTrigramEvent(noticeIndex: 2));
    }

    private void SpawnPrincessNoEelPenalty(PrincessNoFight f, List<(int id, int map, float x, float y)> living)
    {
        int aliveEels = f.Summons.Count(s => s.MobId == PrincessNoData.EelMob && LiveByUid(s.Uid) != null);
        int want = Math.Min(f.Trigrams.PenaltyMobCount > 0 ? f.Trigrams.PenaltyMobCount : 3, PrincessNoData.EelMaxAlive - aliveEels);
        if (want <= 0) return;

        var st = _assets.Mob(PrincessNoData.EelMob);
        var data = _assets.MobData(PrincessNoData.EelMob);
        float centerX = living.Count > 0 ? living[f.Rng.Next(living.Count)].x : 0f;
        for (int k = 0; k < want; k++)
        {
            float sx = Math.Clamp(centerX + (k - (want - 1) / 2f) * 90f, PrincessNoData.BattleLeftX + 60f, PrincessNoData.BattleRightX - 60f);
            float sy = PrincessNoData.BossGroundY - 10f;
            var m = Plant(_uids.NextMob(), PrincessNoData.EelMob, f.Map, sx, sy, st);
            m.MaxHp = st.Hp;
            m.Hp = st.Hp;
            m.Rooted = true;
            m.Harmless = true; // flying penalty eel has no contact damage; attacks with 10% fixDamR
            m.FacingRight = sx < centerX;
            AddMob(m);
            FightSpawn(m, m.FacingRight, firstAction: "fly");
            f.Summons.Add(new PrincessNoFight.SummonEntry
            {
                Uid = m.Uid,
                MobId = PrincessNoData.EelMob,
                TrigramIndex = -1,
                LifeLeftMs = data.RemoveAfter > 0 ? data.RemoveAfter * 1000 : PrincessNoData.EelRemoveAfterMs,
                AttackCdMs = 1000 + f.Rng.Next(500),
                FacingRight = m.FacingRight,
            });
        }
    }

    private void SpawnPrincessNoGeneral(PrincessNoFight f, int trigramIndex, List<(int id, int map, float x, float y)> living)
    {
        var def = f.Trigrams.Trigrams[trigramIndex];
        int mobId = def.SummonMobId;
        if (mobId == 0) return;
        if (f.Summons.Any(s => s.TrigramIndex == trigramIndex && LiveByUid(s.Uid) != null)) return;

        var st = _assets.Mob(mobId);
        var data = _assets.MobData(mobId);
        float sx;
        if (def.SummonPositions.Count > 0)
        {
            var pos = def.SummonPositions[f.Rng.Next(def.SummonPositions.Count)];
            sx = pos.X;
        }
        else
        {
            float baseX = living.Count > 0 ? living[f.Rng.Next(living.Count)].x : 0f;
            float offset = f.Rng.Next(2) == 0 ? -180f : 180f;
            sx = Math.Clamp(baseX + offset, PrincessNoData.BattleGroundLeftX + 40f, PrincessNoData.BattleGroundRightX - 40f);
        }
        float sy = PrincessNoData.BossGroundY;
        bool facingRight = !data.NoFlip && (living.Count > 0 ? living.OrderBy(p => Math.Abs(p.x - sx)).First().x > sx : sx < 0f);

        var m = Plant(_uids.NextMob(), mobId, f.Map, sx, sy, st);
        m.MaxHp = st.Hp;
        m.Hp = st.Hp;
        m.Rooted = true;
        m.Harmless = true;
        m.FacingRight = facingRight;
        AddMob(m);
        FightSpawn(m, facingRight, firstAction: "stand");
        f.Summons.Add(new PrincessNoFight.SummonEntry
        {
            Uid = m.Uid,
            MobId = mobId,
            TrigramIndex = trigramIndex,
            LifeLeftMs = data.RemoveAfter > 0 ? data.RemoveAfter * 1000 : PrincessNoData.GeneralRemoveAfterMs,
            AttackCdMs = 400,
            FacingRight = facingRight,
        });
    }

    private void TickPrincessNoSummons(PrincessNoFight f, int ms, List<(int id, int map, float x, float y)> living)
    {
        for (int i = f.Summons.Count - 1; i >= 0; i--)
        {
            var s = f.Summons[i];
            var mob = LiveByUid(s.Uid);
            if (mob == null || mob.Hp <= 0)
            {
                f.Summons.RemoveAt(i);
                continue;
            }
            s.LifeLeftMs -= ms;
            if (s.LifeLeftMs <= 0)
            {
                RemoveFightMob(mob);
                f.Summons.RemoveAt(i);
                continue;
            }
            if (mob.Statuses.Has(MobStatusKind.Bind)) continue;

            var data = _assets.MobData(s.MobId);
            if (data.Attacks is not { Count: > 0 }) continue;
            var atk = data.Attacks[0];

            if (s.AttackPendingMs > 0)
            {
                s.AttackPendingMs -= ms;
                if (s.AttackPendingMs <= 0)
                    ResolvePrincessNoSummonAttack(f, s, atk, living);
                continue;
            }
            s.AttackCdMs -= ms;
            if (s.AttackCdMs > 0 || living.Count == 0) continue;

            if (!data.NoFlip)
            {
                var target = living.OrderBy(p => Math.Abs(p.x - mob.X)).First();
                s.FacingRight = target.x > mob.X;
                mob.FacingRight = s.FacingRight;
            }
            s.AttackOriginX = mob.X;
            s.AttackOriginY = mob.Y;
            s.AttackPendingMs = atk.AttackAfter > 0 ? atk.AttackAfter : PrincessNoData.EelAttackDelayMs;
            s.AttackCdMs = atk.Cooltime > 0 ? atk.Cooltime : PrincessNoData.GeneralAttackCdMs;
            Events.Raise(new MobActionEvent(mob.Uid, "attack1", (sbyte)(s.FacingRight ? 1 : -1)));
        }
    }

    private void ResolvePrincessNoSummonAttack(
        PrincessNoFight f, PrincessNoFight.SummonEntry s, MobAttackDef atk,
        List<(int id, int map, float x, float y)> living)
    {
        if (s.MobId == PrincessNoData.GoldfishMob)
        {
            float spX = atk.Range?.SpX ?? -129;
            float spY = atk.Range?.SpY ?? -44;
            float startX = s.AttackOriginX + (s.FacingRight ? -spX : spX);
            float startY = s.AttackOriginY + spY;
            float endX = s.FacingRight ? PrincessNoData.BattleRightX + 120f : PrincessNoData.BattleLeftX - 120f;
            int hUid = _nextHazardUid++;
            f.Orbs.Add(new PrincessNoFight.OrbEntry
            {
                HazardUid = hUid,
                X = startX,
                Y = startY,
                TargetX = endX,
                Speed = PrincessNoData.GoldfishBallSpeedPxPerSec,
                DamagePct = PrincessNoData.GoldfishFixDamR, // WZ fixDamR = 20%
                StunMs = PrincessNoData.GoldfishStunMs,
            });
            Events.Raise(new HazardSpawnEvent(
                hUid, f.Map, Net.HazardOrb, PrincessNoData.GoldfishBallArt,
                startX, startY, endX, PrincessNoData.GoldfishBallSpeedPxPerSec, 0,
                PrincessNoData.GoldfishFixDamR, -1, 0));
            return;
        }

        if (atk.Range == null) return;
        float left = s.FacingRight ? s.AttackOriginX - (atk.Range.RbX ?? 0) : s.AttackOriginX + (atk.Range.LtX ?? 0);
        float right = s.FacingRight ? s.AttackOriginX - (atk.Range.LtX ?? 0) : s.AttackOriginX + (atk.Range.RbX ?? 0);
        var box = (Math.Min(left, right), s.AttackOriginY + (atk.Range.LtY ?? 0), Math.Max(left, right), s.AttackOriginY + (atk.Range.RbY ?? 0));
        int damPct = atk.FixDamR > 0 ? atk.FixDamR : 10;

        foreach (var pl in living)
        {
            if (!PrincessNoFight.OverlapsPlayer(box, pl.x, pl.y, Players.IsProne(pl.id))) continue;
            if (Players.IsInvincible(pl.id)) continue;
            switch (s.MobId)
            {
                case PrincessNoData.RenkaMob:
                    Events.Raise(new FixedHurtEvent(f.Map, damPct, pl.id, ShakeForce: 140));
                    Events.Raise(new PlayerDebuffEvent(f.Map, Net.DebuffWeakness, 0, PrincessNoData.RenkaWeaknessMs, pl.x, Owner: pl.id));
                    break;
                case PrincessNoData.MirokuMob:
                    Events.Raise(new FixedHurtEvent(f.Map, damPct, pl.id, Stun: false, Status: PlayerStatus.Stun, IgnoreResist: true, StatusMs: PrincessNoData.MirokuStunMs, ShakeForce: 160));
                    break;
                case PrincessNoData.OuraShogunMob:
                    Events.Raise(new FixedHurtEvent(f.Map, damPct, pl.id, ShakeForce: 200));
                    break;
                case PrincessNoData.EelMob:
                    Events.Raise(new FixedHurtEvent(f.Map, damPct, pl.id, ShakeForce: 80));
                    break;
            }
        }
    }

    private void TickPrincessNoOrbs(PrincessNoFight f, int ms, List<(int id, int map, float x, float y)> living)
    {
        float dtSec = ms / 1000f;
        for (int i = f.Orbs.Count - 1; i >= 0; i--)
        {
            var orb = f.Orbs[i];
            float dx = orb.TargetX - orb.X;
            float step = orb.Speed * dtSec;
            float nextX = Math.Abs(dx) <= step ? orb.TargetX : orb.X + Math.Sign(dx) * step;
            float minX = Math.Min(orb.X, nextX) - 24f;
            float maxX = Math.Max(orb.X, nextX) + 24f;
            bool hit = false;
            foreach (var pl in living)
            {
                var ch = CharaBox.At(pl.x, pl.y, Players.IsProne(pl.id));
                if (ch.Right < minX || ch.Left > maxX || ch.Bottom < orb.Y - 26f || ch.Top > orb.Y + 26f) continue;
                if (Players.IsInvincible(pl.id)) continue;
                Events.Raise(new FixedHurtEvent(f.Map, orb.DamagePct, pl.id, Stun: false, Status: PlayerStatus.Stun, StatusMs: orb.StunMs, ShakeForce: 140));
                hit = true;
                break;
            }
            if (hit || Math.Abs(nextX - orb.TargetX) < 0.01f)
            {
                Events.Raise(new HazardClearEvent(orb.HazardUid, f.Map));
                f.Orbs.RemoveAt(i);
            }
            else
            {
                orb.X = nextX;
            }
        }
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

            case "004": // Sakura Shower: skill5, black trigram only, 200% full-screen, boss takes 1 damage per hit during cast
                Events.Raise(new MobActionEvent(boss.Uid, def.Actions[0], facing));
                int castMs = def.Y > 0 ? def.Y : PrincessNoData.SakuraDurationMs;
                int screenDelayMs = 1_000; // WZ Info/effect/effect startTime=1000 (covers +1000..+3160ms across 3000ms hit)
                f.SakuraLeftMs = castMs;
                f.ActionBusyMs = castMs;
                boss.FixedDamage = 1;
                f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                {
                    Kind = PrincessNoFight.PendingKind.SakuraScreen,
                    PatternCode = "004",
                    DelayMs = screenDelayMs,
                });
                f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                {
                    Kind = PrincessNoFight.PendingKind.SakuraHit,
                    PatternCode = "004",
                    DelayMs = def.AttackDelayMs > 0 ? def.AttackDelayMs : PrincessNoData.SakuraHitDelayMs,
                    DamagePct = def.FixDamR > 0 ? def.FixDamR : PrincessNoData.SakuraDamPct,
                });
                f.PendingAttacks.Add(new PrincessNoFight.PendingAttack
                {
                    Kind = PrincessNoFight.PendingKind.SakuraEnd,
                    PatternCode = "004",
                    DelayMs = castMs,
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

            case PrincessNoFight.PendingKind.SakuraScreen:
                {
                    int screenUid = _nextHazardUid++;
                    f.SakuraScreenHazardUid = screenUid;
                    f.ActiveHazardUids.Add(screenUid);
                    Events.Raise(new HazardSpawnEvent(screenUid, f.Map, Net.HazardGround, "pno/fx_004_screen", 0f, 0f, 0f, 0f, 2160, 0, -1, 0));
                    break;
                }

            case PrincessNoFight.PendingKind.SakuraHit:
                {
                    foreach (var pl in living)
                    {
                        if (Players.IsInvincible(pl.id)) continue;
                        Events.Raise(new FixedHurtEvent(f.Map, p.DamagePct, pl.id, ShakeForce: 300));
                        int hitUid = _nextHazardUid++;
                        Events.Raise(new HazardSpawnEvent(hitUid, f.Map, Net.HazardGround, "pno/fx_004_hit", pl.x, pl.y, pl.y, 0f, 300, 0, -1, 0));
                    }
                    break;
                }

            case PrincessNoFight.PendingKind.SakuraEnd:
                {
                    if (f.SakuraScreenHazardUid != 0)
                        f.ActiveHazardUids.Remove(f.SakuraScreenHazardUid);
                    f.SakuraLeftMs = 0;
                    f.SakuraScreenHazardUid = 0;
                    boss.FixedDamage = 0;
                    break;
                }
        }
    }

    private void CancelPrincessNoSakura(PrincessNoFight f, Mob boss)
    {
        bool hadPending = f.PendingAttacks.RemoveAll(p =>
            p.Kind is PrincessNoFight.PendingKind.SakuraScreen
                or PrincessNoFight.PendingKind.SakuraHit
                or PrincessNoFight.PendingKind.SakuraEnd) > 0;
        if (f.SakuraLeftMs == 0 && boss.FixedDamage != 1 && !hadPending && f.SakuraScreenHazardUid == 0) return;

        f.SakuraLeftMs = 0;
        boss.FixedDamage = 0;
        if (f.SakuraScreenHazardUid != 0)
        {
            int uid = f.SakuraScreenHazardUid;
            f.SakuraScreenHazardUid = 0;
            f.ActiveHazardUids.Remove(uid);
            Events.Raise(new HazardClearEvent(uid, f.Map));
        }
    }
}
