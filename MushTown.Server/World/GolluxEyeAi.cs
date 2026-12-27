using MushTown.Shared;

namespace MushTown.Server;

// Hard Gollux Phase 2 Eyes (9390601) full WZ attack & skill state machine (T-20261223102908):
//   - attack 0: Knock Back / Blaze Shockwave (WZ full-map box -1000..1000, fixDamR=30, knockback=1, CD 30s)
//   - attack 1: Poison Gas (onlyFsm=1 follow-up after Skill 171/7, fixDamR=30, magic=1, knockback=1, range -350..250, -527..-351)
//   - attack 2: AOE Warning (type=3 ground explosion columns, fixDamR=50, CD 7s, areaCount=13, attackCount=9)
//   - attack 3: Ground Shaker (type=6, notMissAttack=1, triggers when a player stands on ground, fixDamR=50, CD 15s)
//   - attack 4/5: Upper Left/Right Hand Smack (oneWay=-1/+1, fixDamR=100, CD 15s, no prone dodge)
//   - attack 6/7 & 8/9: Lower Inner/Outer Left/Right Hand Smack (oneWay=-1/+1, fixDamR=100, CD 20s, no prone dodge)
//   - skill 0: MobSkill 145/26 Immune / Damage Reflect (x=100000, y=500, interval=30s, time=4s, HPDeltaR=5)
//   - skill 1: MobSkill 171/7 Reverse Bomb (WZ time=3s, interval=20s, 99% fixDamR + Reverse + 2s Stun, bombInfo -220..220/-150..0, cleared by out00/death/invincible)
public sealed class GolluxEyeAi
{
    public sealed record Cast(MobAttackDef Attack, bool FacingRight, List<float>? WarningXs = null)
    {
        public int ElapsedMs { get; set; }
        public bool HitFired { get; set; }
    }

    public sealed record TickResult(
        MobActionEvent? StartedAction,
        List<AreaWarningEvent> Warnings,
        List<FixedHurtEvent> Hits,
        List<GolluxBombEvent> Bombs,
        bool ReflectActivated);

    private readonly List<MobAttackDef> _attacks;
    private readonly MobSkillTable? _skills;
    private readonly Dictionary<int, int> _attackCooldowns = new();
    private int _bombCooldownMs;
    private int _reflectCooldownMs;
    private int _afterDelayMs;
    private int _nextIndex;
    private bool _queuedPoisonGas;
    private long _lastReflectCheckHpPct = 100;
    private readonly Dictionary<int, int> _bombs = new(); // playerId -> leftMs

    public Cast? ActiveCast { get; private set; }
    public IReadOnlyDictionary<int, int> Bombs => _bombs;
    public bool PoisonGasQueued => _queuedPoisonGas;

    public GolluxEyeAi(MobData mobData, MobSkillTable? skills = null)
    {
        _attacks = mobData.Attacks?.OrderBy(a => a.Index).ToList() ?? new();
        _skills = skills;
    }

    public int AttackCooldownLeft(int idx) => _attackCooldowns.TryGetValue(idx, out int left) ? left : 0;
    public int BombCooldownLeft => _bombCooldownMs;
    public int ReflectCooldownLeft => _reflectCooldownMs;

    public void Clear()
    {
        ActiveCast = null;
        _attackCooldowns.Clear();
        _bombs.Clear();
        _afterDelayMs = 0;
        _bombCooldownMs = 0;
        _reflectCooldownMs = 0;
        _queuedPoisonGas = false;
    }

    // Clear a player's active bomb (out00 exit, disconnect, death, or active invincibility).
    public GolluxBombEvent? ClearPlayerBomb(int map, int playerId) =>
        _bombs.Remove(playerId) ? new GolluxBombEvent(map, 0, playerId) : null;

    public MobActionEvent? ForceStartAttack(int bossUid, int attackIndex, bool facingRight, List<AreaWarningEvent>? warnings = null)
    {
        var atk = _attacks.FirstOrDefault(a => a.Index == attackIndex);
        if (atk == null) return null;
        List<float>? warnXs = null;
        if (atk.Type == 3 && atk.Range?.AttackCount > 0)
        {
            warnXs = BuildExplosionXs(atk.Range.AttackCount);
            if (warnings != null)
                foreach (float x in warnXs) warnings.Add(new AreaWarningEvent(bossUid, $"attack{atk.Action}", x, GolluxData.GroundY));
        }
        ActiveCast = new Cast(atk, facingRight, warnXs);
        _attackCooldowns[atk.Index] = Math.Max(0, atk.Cooltime);
        _afterDelayMs = Math.Max(0, atk.AfterDelay);
        return new MobActionEvent(bossUid, $"attack{atk.Action}", facingRight ? (sbyte)1 : (sbyte)-1);
    }

    public static List<float> BuildExplosionXs(int count)
    {
        var xs = new List<float>(count);
        if (count <= 0) return xs;
        if (count == 1) { xs.Add(0); return xs; }
        float left = GolluxData.GroundLeftX + 100, right = GolluxData.GroundRightX - 100;
        float step = (right - left) / (count - 1);
        for (int i = 0; i < count; i++) xs.Add(left + step * i);
        return xs;
    }

    public TickResult Tick(
        int map,
        int bossUid,
        float bossX,
        float bossY,
        long bossHp,
        long bossMaxHp,
        int ms,
        IReadOnlyList<(int id, int map, float x, float y)> players,
        bool bossAlive = true,
        Func<int, bool>? isImmune = null)
    {
        var warnings = new List<AreaWarningEvent>();
        var hits = new List<FixedHurtEvent>();
        var bombs = new List<GolluxBombEvent>();

        if (!bossAlive)
        {
            foreach (int pid in _bombs.Keys.ToList())
                bombs.Add(new GolluxBombEvent(map, 0, pid));
            Clear();
            return new(null, warnings, hits, bombs, false);
        }

        foreach (int idx in _attackCooldowns.Keys.ToList())
        {
            int left = _attackCooldowns[idx] - ms;
            if (left <= 0) _attackCooldowns.Remove(idx);
            else _attackCooldowns[idx] = left;
        }
        if (_bombCooldownMs > 0) _bombCooldownMs = Math.Max(0, _bombCooldownMs - ms);
        if (_reflectCooldownMs > 0) _reflectCooldownMs = Math.Max(0, _reflectCooldownMs - ms);
        if (_afterDelayMs > 0) _afterDelayMs = Math.Max(0, _afterDelayMs - ms);

        // Tick active reverse bombs (3s WZ timer; leaving/dying/invincible clears bomb).
        foreach (int pid in _bombs.Keys.ToList())
        {
            var holder = players.FirstOrDefault(p => p.id == pid && p.map == map);
            if (holder.id != pid || isImmune?.Invoke(pid) == true)
            {
                _bombs.Remove(pid);
                bombs.Add(new GolluxBombEvent(map, 0, pid));
                continue;
            }
            int prevSec = (_bombs[pid] + 999) / 1000;
            int left = _bombs[pid] - ms;
            if (left <= 0)
            {
                _bombs.Remove(pid);
                bombs.Add(new GolluxBombEvent(map, 0, pid));
                DetonateBomb(map, holder.x, holder.y, players, hits);
            }
            else
            {
                _bombs[pid] = left;
                if ((left + 999) / 1000 != prevSec)
                    bombs.Add(new GolluxBombEvent(map, left, pid));
            }
        }

        // Handle active attack cast.
        if (ActiveCast != null)
        {
            ActiveCast.ElapsedMs += ms;
            if (!ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter)
            {
                ActiveCast.HitFired = true;
                FireCast(map, bossX, bossY, ActiveCast, players, hits);
            }
            if (ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter + 400)
                ActiveCast = null;
            return new(null, warnings, hits, bombs, false);
        }

        var here = players.Where(p => p.map == map).ToList();
        if (_afterDelayMs > 0 || here.Count == 0)
            return new(null, warnings, hits, bombs, false);

        // Priority 1: FSM follow-up Poison Gas (attack 1, onlyFsm=1) immediately after Skill 171/7!
        if (_queuedPoisonGas)
        {
            _queuedPoisonGas = false;
            var gas = ForceStartAttack(bossUid, 1, facingRight: false, warnings);
            return new(gas, warnings, hits, bombs, false);
        }

        // Priority 2: Skill 145/26 Immune / Damage Reflect (interval=30s, time=4s, HPDeltaR=5).
        long hpPct = bossMaxHp > 0 ? bossHp * 100 / bossMaxHp : 100;
        if (_reflectCooldownMs == 0 && _lastReflectCheckHpPct - hpPct >= GolluxData.ReflectHpDeltaR)
        {
            var sk = _skills?.Find(GolluxData.ReflectSkillId, GolluxData.ReflectSkillLevel);
            _reflectCooldownMs = sk is { Interval: > 0 } ? sk.Interval * 1000 : GolluxData.ReflectCooldownMs;
            _afterDelayMs = 2000;
            _lastReflectCheckHpPct = hpPct;
            return new(new MobActionEvent(bossUid, "skill1"), warnings, hits, bombs, true);
        }

        // Priority 3: Skill 171/7 Reverse Bomb (interval=20s, time=3s, queues Poison Gas follow-up).
        if (_bombCooldownMs == 0)
        {
            var target = here.FirstOrDefault(p => !_bombs.ContainsKey(p.id) && isImmune?.Invoke(p.id) != true);
            if (target.id != 0)
            {
                var sk = _skills?.Find(GolluxData.BombSkillId, GolluxData.BombSkillLevel);
                int bombMs = sk is { Time: > 0 } ? sk.Time * 1000 : GolluxData.BombTimeMs;
                _bombCooldownMs = sk is { Interval: > 0 } ? sk.Interval * 1000 : GolluxData.BombCooldownMs;
                _bombs[target.id] = bombMs;
                bombs.Add(new GolluxBombEvent(map, bombMs, target.id));
                // Reverse direction keys immediately while carrying the bomb (3s WZ countdown); bypasses Elemental Adaptation shield (4a-A).
                hits.Add(new FixedHurtEvent(map, 0, target.id, Status: PlayerStatus.Reverse, IgnoreResist: true, StatusMs: bombMs, IgnoreShield: true));
                _queuedPoisonGas = true; // WZ attack 1: "Attack that follows Skill 171, Poison Gas"
                _afterDelayMs = 1000;
                return new(new MobActionEvent(bossUid, "skill2"), warnings, hits, bombs, false);
            }
        }

        // Priority 4: rotate non-onlyFsm attacks (0, 2..9).
        bool anyOnGround = here.Any(p => p.y >= GolluxData.GroundY - 20);
        for (int offset = 0; offset < _attacks.Count; offset++)
        {
            int pos = (_nextIndex + offset) % _attacks.Count;
            var atk = _attacks[pos];
            if (atk.OnlyFsm || _attackCooldowns.ContainsKey(atk.Index)) continue;
            if (atk.Index == 3 && !anyOnGround) continue; // Ground Shaker only triggers when someone stands on ground
            bool facingRight = atk.OneWay != 0 ? atk.OneWay > 0 : false;
            bool inZone = atk.Type == 3
                ? anyOnGround
                : here.Any(p => GolluxJawAi.InRange(bossX, bossY, facingRight, atk.Range, p.x, p.y));
            if (!inZone) continue;
            _nextIndex = (pos + 1) % _attacks.Count;
            var started = ForceStartAttack(bossUid, atk.Index, facingRight, warnings);
            return new(started, warnings, hits, bombs, false);
        }

        return new(null, warnings, hits, bombs, false);
    }

    public bool TryPlantBombForTest(int map, int playerId, int leftMs, out GolluxBombEvent ev)
    {
        _bombs[playerId] = leftMs;
        _queuedPoisonGas = true;
        ev = new GolluxBombEvent(map, leftMs, playerId);
        return true;
    }

    private void DetonateBomb(int map, float bx, float by, IReadOnlyList<(int id, int map, float x, float y)> players, List<FixedHurtEvent> hits)
    {
        foreach (var p in players)
        {
            if (p.map != map) continue;
            if (p.x < bx + GolluxData.BombLtX || p.x > bx + GolluxData.BombRbX) continue;
            if (p.y < by + GolluxData.BombLtY || p.y - GolluxJawAi.PlayerStandHeight > by + GolluxData.BombRbY) continue;
            hits.Add(new FixedHurtEvent(
                map,
                GolluxData.BombDamagePct,
                p.id,
                Stun: true,
                ShakeForce: 300,
                IgnoreResist: true,
                StatusMs: GolluxData.BombStunMs,
                IgnoreShield: true));
        }
    }

    private static void FireCast(
        int map,
        float bossX,
        float bossY,
        Cast cast,
        IReadOnlyList<(int id, int map, float x, float y)> players,
        List<FixedHurtEvent> hits)
    {
        var atk = cast.Attack;
        int shake = atk.TrembleForce > 0 ? atk.TrembleForce : (atk.Tremble ? 150 : 0);

        foreach (var p in players)
        {
            if (p.map != map) continue;
            bool hit;
            if (atk.Type == 3 && cast.WarningXs != null && atk.Range != null)
            {
                hit = cast.WarningXs.Any(wx => GolluxJawAi.InRange(wx, GolluxData.GroundY, false, atk.Range, p.x, p.y));
            }
            else
            {
                hit = GolluxJawAi.InRange(bossX, bossY, cast.FacingRight, atk.Range, p.x, p.y);
            }
            if (!hit) continue;

            sbyte knockDir = atk.Knockback ? (p.x >= bossX ? (sbyte)1 : (sbyte)-1) : (sbyte)0;
            hits.Add(new FixedHurtEvent(map, atk.FixDamR, p.id, KnockDir: knockDir, ShakeForce: shake));
        }
    }
}
