using MushTown.Shared;

namespace MushTown.Server;

// Hard Gollux Phase 1 Jaw (9390600) attack state machine (T-20261223102907):
// Drives all 4 WZ attack groups:
//   - attack 0: Normal Stun Attack (purple gas, fixDamR=50, 123/52 stun 2s ignoreResist=1, mpBurn=800, cooltime=5s)
//   - attack 1: Seduce / Pull (orange inhale, fixDamR=50, 188/3 pull + bossHeal=10%, mpBurn=800, cooltime=5s)
//   - attack 2: Exclude (user ruling: mandatory WZ mechanic, action=3, type=6, fixDamR=100, notMissAttack=1, trembleForce=400, cooltime=30s)
//   - attack 3/4 & 5/6: Inner/Outer Left/Right Hand Smack (fixDamR=100, knockback=1, oneWay=-1/+1, cooltime=15s/7s, un-dodgeable by prone)
public sealed class GolluxJawAi
{
    public const int PlayerStandHeight = 60; // full standing height: hand smacks cannot be dodged by proning
    public const int PullTouchGraceMs = 250; // brief delay after pull starts so a <=50% HP client's death state arrives before KO+heal

    public sealed record Cast(MobAttackDef Attack, bool FacingRight)
    {
        public int ElapsedMs { get; set; }
        public bool HitFired { get; set; }
    }

    public sealed record TickResult(
        MobActionEvent? StartedAction,
        List<FixedHurtEvent> Hits,
        int HealPct);

    private readonly List<MobAttackDef> _attacks;
    private readonly MobSkillTable? _skills;
    private readonly Dictionary<int, int> _cooldowns = new();
    private readonly Dictionary<int, (int LeftMs, int BossHealPct)> _pulls = new();
    private int _afterDelayMs;
    private int _nextIndex;

    public Cast? ActiveCast { get; private set; }
    public IReadOnlyDictionary<int, (int LeftMs, int BossHealPct)> Pulls => _pulls;

    public GolluxJawAi(MobData mobData, MobSkillTable? skills = null)
    {
        _attacks = mobData.Attacks?.OrderBy(a => a.Index).ToList() ?? new();
        _skills = skills;
    }

    public void Clear()
    {
        ActiveCast = null;
        _pulls.Clear();
        _afterDelayMs = 0;
        _cooldowns.Clear();
    }

    public int CooldownLeft(int attackIndex) => _cooldowns.TryGetValue(attackIndex, out int left) ? left : 0;

    // WZ attack ranges face LEFT by default (negative X). When facingRight is true, flip horizontally around bossX.
    public static bool InRange(float bossX, float bossY, bool facingRight, MobAttackRange? range, float px, float py)
    {
        if (range?.LtX is not { } ltX || range.LtY is not { } ltY || range.RbX is not { } rbX || range.RbY is not { } rbY)
            return false;
        float x1 = facingRight ? bossX - rbX : bossX + ltX;
        float x2 = facingRight ? bossX - ltX : bossX + rbX;
        float y1 = bossY + ltY;
        float y2 = bossY + rbY;
        // Always check standing body height so players cannot crouch under hand smacks or gas.
        float pTop = py - PlayerStandHeight;
        return px >= x1 && px <= x2 && py >= y1 && pTop <= y2;
    }

    public TickResult Tick(
        int map,
        int bossUid,
        float bossX,
        float bossY,
        int ms,
        IReadOnlyList<(int id, int map, float x, float y)> players,
        bool bossAlive = true,
        Func<int, bool>? isImmune = null)
    {
        var hits = new List<FixedHurtEvent>();
        int healPct = 0;
        if (!bossAlive)
        {
            Clear();
            return new(null, hits, 0);
        }

        foreach (int idx in _cooldowns.Keys.ToList())
        {
            int left = _cooldowns[idx] - ms;
            if (left <= 0) _cooldowns.Remove(idx);
            else _cooldowns[idx] = left;
        }
        if (_afterDelayMs > 0) _afterDelayMs = Math.Max(0, _afterDelayMs - ms);

        // Check active seduce pulls: skip/remove dead or actively invincible players so they never trigger KO or +10% Boss heal.
        foreach (int pid in _pulls.Keys.ToList())
        {
            var (leftMs, pct) = _pulls[pid];
            leftMs -= ms;
            var p = players.FirstOrDefault(pl => pl.id == pid && pl.map == map);
            bool immune = isImmune?.Invoke(pid) == true;
            if (immune || leftMs <= 0 || p.id != pid)
            {
                _pulls.Remove(pid);
                continue;
            }
            if (Math.Abs(p.x - bossX) <= GolluxData.JawTouchHalfWidth)
            {
                if (GolluxData.SeducePullMaxMs - leftMs < PullTouchGraceMs)
                {
                    _pulls[pid] = (leftMs, pct); // wait out grace window for client death state
                    continue;
                }
                _pulls.Remove(pid);
                hits.Add(new FixedHurtEvent(map, 100, pid, ShakeForce: 200));
                healPct += pct;
            }
            else
            {
                _pulls[pid] = (leftMs, pct);
            }
        }

        MobActionEvent? started = null;
        if (ActiveCast != null)
        {
            ActiveCast.ElapsedMs += ms;
            if (!ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter)
            {
                ActiveCast.HitFired = true;
                FireCast(map, bossX, bossY, ActiveCast, players, hits, isImmune);
            }
            if (ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter + 400)
                ActiveCast = null;
            return new(null, hits, healPct);
        }

        if (_afterDelayMs > 0 || players.Count == 0 || _attacks.Count == 0)
            return new(null, hits, healPct);

        // Pick next ready attack (rotating start index so all 4 groups including Exclude rotate cleanly).
        for (int offset = 0; offset < _attacks.Count; offset++)
        {
            int pos = (_nextIndex + offset) % _attacks.Count;
            var atk = _attacks[pos];
            if (_cooldowns.ContainsKey(atk.Index)) continue;
            bool facingRight = ChooseFacing(map, atk, bossX, players);
            if (!players.Any(p => p.map == map && InRange(bossX, bossY, facingRight, atk.Range, p.x, p.y)))
                continue;

            _nextIndex = (pos + 1) % _attacks.Count;
            ActiveCast = new Cast(atk, facingRight);
            _cooldowns[atk.Index] = Math.Max(0, atk.Cooltime);
            _afterDelayMs = Math.Max(0, atk.AfterDelay);
            sbyte facing = facingRight ? (sbyte)1 : (sbyte)-1;
            started = new MobActionEvent(bossUid, $"attack{atk.Action}", facing);
            break;
        }

        return new(started, hits, healPct);
    }

    // Force-start a specific attack index (used by unit tests and deterministic scenarios).
    public MobActionEvent? ForceStart(int bossUid, int attackIndex, bool facingRight)
    {
        var atk = _attacks.FirstOrDefault(a => a.Index == attackIndex);
        if (atk == null) return null;
        ActiveCast = new Cast(atk, facingRight);
        _cooldowns[atk.Index] = Math.Max(0, atk.Cooltime);
        _afterDelayMs = Math.Max(0, atk.AfterDelay);
        return new MobActionEvent(bossUid, $"attack{atk.Action}", facingRight ? (sbyte)1 : (sbyte)-1);
    }

    private static bool ChooseFacing(int map, MobAttackDef atk, float bossX, IReadOnlyList<(int id, int map, float x, float y)> players)
    {
        if (atk.OneWay != 0) return atk.OneWay > 0;
        var first = players.FirstOrDefault(p => p.map == map);
        return first.id != 0 && first.x > bossX;
    }

    private void FireCast(
        int map,
        float bossX,
        float bossY,
        Cast cast,
        IReadOnlyList<(int id, int map, float x, float y)> players,
        List<FixedHurtEvent> hits,
        Func<int, bool>? isImmune)
    {
        var atk = cast.Attack;
        var skill = atk.Disease > 0 && atk.Level > 0 ? _skills?.Find(atk.Disease, atk.Level) : null;
        bool isStun = atk.Disease == 123;
        bool isPull = atk.Disease == 188;
        bool ignoreResist = skill?.IgnoreResist ?? (isStun || isPull);
        int stunMs = isStun ? (skill?.Time > 0 ? skill.Time * 1000 : GolluxData.P1StunMs) : 0;
        int healPct = isPull ? (skill?.BossHeal > 0 ? skill.BossHeal : 10) : 0;
        int shake = atk.TrembleForce > 0 ? atk.TrembleForce : (atk.Tremble ? 150 : 0);

        foreach (var p in players)
        {
            if (p.map != map) continue;
            if (!InRange(bossX, bossY, cast.FacingRight, atk.Range, p.x, p.y)) continue;

            sbyte knockDir = 0;
            if (atk.Knockback)
                knockDir = p.x >= bossX ? (sbyte)1 : (sbyte)-1;

            bool pullable = isPull && isImmune?.Invoke(p.id) != true;
            int pullToX = pullable ? (int)bossX : int.MinValue;
            int pullMs = pullable ? GolluxData.SeducePullMaxMs : 0;
            if (pullable) _pulls[p.id] = (pullMs, healPct);

            hits.Add(new FixedHurtEvent(
                map,
                atk.FixDamR,
                p.id,
                Stun: isStun,
                IgnoreInvincible: false,
                MpBurn: atk.MpBurn,
                KnockDir: knockDir,
                ShakeForce: shake,
                IgnoreResist: ignoreResist,
                StatusMs: stunMs,
                PullToX: pullToX,
                PullMs: pullMs));
        }
    }
}
