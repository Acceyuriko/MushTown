using MushTown.Shared;

namespace MushTown.Server;

// Normal ground mobs' type-2 shots (T-20261230002332): launched at WZ sp, they
// fly straight at bulletSpeed up to r px and hurt the first player their swept
// segment meets. The same shot goes to the client as a HazardOrb whose ArtKey
// names the mob's AttackBalls frames (mobball/<mobId>/attack<N>).
public sealed partial class MobWorld
{
    private sealed class MobBall
    {
        public int Uid; // the HazardOrb uid the client draws and clears
        public int Map;
        public int MobUid;
        public int MobId;
        public string ArtKey = "";
        public float X;
        public float Y;
        public int Dir; // 1 right, -1 left
        public float Remaining; // px of the WZ r left
        public float Speed;
        public long Damage;
        public PlayerStatus? Status;
        public int StatusMs;
    }

    private readonly List<MobBall> _mobBalls = new();

    internal void LaunchMobBall(Mob mob, MobAttackMove move)
    {
        float startX = mob.X + (mob.FacingRight ? -move.SpX : move.SpX);
        float startY = mob.Y + move.SpY;
        int dir = mob.FacingRight ? 1 : -1;
        var ball = new MobBall
        {
            Uid = _nextHazardUid++,
            Map = mob.Map,
            MobUid = mob.Uid,
            MobId = mob.MobId,
            ArtKey = $"mobball/{mob.MobId}/{move.Action}",
            X = startX,
            Y = startY,
            Dir = dir,
            Remaining = move.Range,
            Speed = move.BulletSpeed,
            Damage = mob.Touch * move.AttackRatio / 100,
            Status = move.Status,
            StatusMs = move.StatusMs,
        };
        _mobBalls.Add(ball);
        Events.Raise(new HazardSpawnEvent(
            ball.Uid, ball.Map, Net.HazardOrb, ball.ArtKey, startX, startY,
            startX + dir * move.Range, move.BulletSpeed, 0, 0, -1, 0));
    }

    private void TickMobBalls(int ms, List<(int id, int map, float x, float y)> players)
    {
        if (_mobBalls.Count == 0 || ms <= 0) return;
        for (int i = _mobBalls.Count - 1; i >= 0; i--)
        {
            var ball = _mobBalls[i];
            float step = Math.Min(ball.Speed * (ms / 1000f), ball.Remaining);
            float nextX = ball.X + ball.Dir * step;
            float left = Math.Min(ball.X, nextX) - MobAttackMove.BallHalfWidth;
            float right = Math.Max(ball.X, nextX) + MobAttackMove.BallHalfWidth;
            bool hit = false;
            foreach (var p in players)
            {
                if (p.map != ball.Map || Players.IsDead(p.id)) continue;
                var who = BoxOf(p.id, p.x, p.y);
                if (who.Right < left || who.Left > right) continue;
                if (who.Bottom < ball.Y - MobAttackMove.BallHalfHeight || who.Top > ball.Y + MobAttackMove.BallHalfHeight) continue;
                _hurts.Add(new Hurt(p.id, ball.MobUid, ball.MobId, ball.Map, ball.Damage, ball.Status, ball.StatusMs));
                hit = true;
                break; // one victim: the shot is gone
            }
            ball.Remaining -= step;
            if (hit || ball.Remaining <= 0f)
            {
                Events.Raise(new HazardClearEvent(ball.Uid, ball.Map));
                _mobBalls.RemoveAt(i);
            }
            else ball.X = nextX;
        }
    }
}
