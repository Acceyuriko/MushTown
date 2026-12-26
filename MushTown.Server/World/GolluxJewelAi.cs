using MushTown.Shared;

namespace MushTown.Server;

// Hard Gollux Phase 3 Jewel (9390602) WZ attack & skill state machine (T-20261223102908):
//   - attack 0: weak knockback shockwave (attack1, range -600..600/-910..100, no fixDamR -> PADamage=8500, CD 5s)
//   - skill 0: MobSkill 142/8 Non-Critical Attack x / HARDSKIN (hp<=10%, interval=1s, time=10s)
public sealed class GolluxJewelAi
{
    public sealed record Cast(MobAttackDef Attack)
    {
        public int ElapsedMs { get; set; }
        public bool HitFired { get; set; }
    }

    public sealed record TickResult(
        MobActionEvent? StartedAction,
        List<FixedHurtEvent> Hits,
        bool HardSkinActivated);

    private readonly MobAttackDef? _shockwave;
    private readonly int _padamage;
    private int _attackCooldownMs;
    private int _hardSkinCooldownMs;
    private int _afterDelayMs;

    public Cast? ActiveCast { get; private set; }

    public GolluxJewelAi(MobData mobData)
    {
        _shockwave = mobData.Attacks?.FirstOrDefault(a => a.Index == 0);
        _padamage = mobData.Touch > 0 ? (int)Math.Min(int.MaxValue, mobData.Touch) : GolluxData.JewelShockwaveDamage;
    }

    public void Clear()
    {
        ActiveCast = null;
        _attackCooldownMs = 0;
        _hardSkinCooldownMs = 0;
        _afterDelayMs = 0;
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
        bool hadHardSkin = false)
    {
        var hits = new List<FixedHurtEvent>();
        bool hardSkinActivated = false;
        if (!bossAlive)
        {
            Clear();
            return new(null, hits, false);
        }

        if (_attackCooldownMs > 0) _attackCooldownMs = Math.Max(0, _attackCooldownMs - ms);
        if (_hardSkinCooldownMs > 0) _hardSkinCooldownMs = Math.Max(0, _hardSkinCooldownMs - ms);
        if (_afterDelayMs > 0) _afterDelayMs = Math.Max(0, _afterDelayMs - ms);

        // Skill 142/8 HARDSKIN: refresh every 1s while HP <= 10%.
        if (_hardSkinCooldownMs == 0 && bossMaxHp > 0 && bossHp * 100 <= bossMaxHp * GolluxData.HardSkinHpPct)
        {
            _hardSkinCooldownMs = GolluxData.HardSkinCooldownMs;
            hardSkinActivated = true;
        }

        if (ActiveCast != null)
        {
            ActiveCast.ElapsedMs += ms;
            if (!ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter)
            {
                ActiveCast.HitFired = true;
                int shake = ActiveCast.Attack.TrembleForce > 0 ? ActiveCast.Attack.TrembleForce : 200;
                foreach (var p in players)
                {
                    if (p.map != map) continue;
                    if (!GolluxJawAi.InRange(bossX, bossY, false, ActiveCast.Attack.Range, p.x, p.y)) continue;
                    sbyte kb = p.x >= bossX ? (sbyte)1 : (sbyte)-1;
                    hits.Add(new FixedHurtEvent(map, 0, p.id, KnockDir: kb, ShakeForce: shake, FlatDamage: _padamage));
                }
            }
            if (ActiveCast.HitFired && ActiveCast.ElapsedMs >= ActiveCast.Attack.AttackAfter + 400)
                ActiveCast = null;
            return new(null, hits, hardSkinActivated); // never interrupt active attack1 with skill1
        }

        if (_afterDelayMs == 0 && _attackCooldownMs == 0 && _shockwave != null)
        {
            bool any = players.Any(p => p.map == map && GolluxJawAi.InRange(bossX, bossY, false, _shockwave.Range, p.x, p.y));
            if (any)
            {
                ActiveCast = new Cast(_shockwave);
                _attackCooldownMs = Math.Max(0, _shockwave.Cooltime);
                _afterDelayMs = Math.Max(0, _shockwave.AfterDelay);
                return new(new MobActionEvent(bossUid, $"attack{_shockwave.Action}"), hits, hardSkinActivated);
            }
        }

        return new(hardSkinActivated && !hadHardSkin ? new MobActionEvent(bossUid, "skill1") : null, hits, hardSkinActivated);
    }
}
