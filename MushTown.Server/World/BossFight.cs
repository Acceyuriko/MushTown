namespace MushTown.Server;

// One boss fight on one map: the body mob and its phase (Chaos Zakum today: the
// 8800102 body the altar spawns, T-20261220213446; the arms are the next ticket).
// The phases (user decision 2026-12-20): stage 1 is the opening (the body has its
// arms); stage 2 is "all eight arms down, before any of them comes back, while the
// body is still above 20%"; stage 3 is the body at or below 20% HP, when the arms
// that remain let go. A stage change never touches the body's HP — there is one HP
// pool for the whole fight (no revive chain, no finalMaxHP). The methods report
// whether the stage clicked over; the world turns that into the BossStateEvent the
// clients look at. Removing the arm mobs at stage 3 is the arms ticket's hook: it
// reads Stage (and drives ArmKilled as each arm dies).
public sealed class BossFight
{
    public int Map { get; }
    public int MobId { get; } // the body's mob id (the map's BossMobId)
    public int BodyUid { get; } // the body's live uid: the one mob of the fight
    public int Stage { get; private set; } = 1;
    public int ArmsAlive { get; private set; }
    public long BodyHp { get; private set; } // the body HP the fight last saw (full at the summon)
    public long BodyMaxHp { get; }

    public BossFight(int map, int mobId, int bodyUid, int armsAlive, long bodyMaxHp)
    {
        Map = map;
        MobId = mobId;
        BodyUid = bodyUid;
        ArmsAlive = armsAlive;
        BodyMaxHp = bodyMaxHp;
        BodyHp = bodyMaxHp;
    }

    // At or below 20% of the pool (integer form: hp * 5 <= max, no rounding games).
    public bool AtOrBelow20(long hp) => hp * 5 <= BodyMaxHp;

    // The world's per-tick look at the body's HP: true when this sighting clicks
    // the fight into stage 3 (from stage 1 or 2; stage 3 never goes back).
    public bool ObserveBodyHp(long hp)
    {
        BodyHp = hp;
        if (Stage < 3 && AtOrBelow20(hp))
        {
            Stage = 3;
            return true;
        }
        return false;
    }

    // One arm died: true when that was the last one and the fight clicks into
    // stage 2 — which needs the body still above 20% (at or below it the fight is
    // stage 3's, arms or not). Extra calls past zero stay harmless.
    public bool ArmKilled()
    {
        if (ArmsAlive > 0) ArmsAlive--;
        if (Stage == 1 && ArmsAlive == 0 && !AtOrBelow20(BodyHp))
        {
            Stage = 2;
            return true;
        }
        return false;
    }
}
