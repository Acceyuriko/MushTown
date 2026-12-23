namespace MushTown.Server;

// When the server's rounds start (T-20261222220531, user 2026-12-23): a round is due TickMs after the round before it was DUE (not after
// it ended), so neither the work of a round nor a late wake-up adds up, and the clocks that count TickMs a round (the boss fight: arm slam,
// arm clap, ground flame) keep real time. A round that runs past its TickMs is followed at once by the next one, until they are on time again.
public sealed class RoundPacer
{
    private long _dueMs; // when the last round asked for was due, on the server's clock

    // Asked once before each round, with the clock's time: how long to wait for it (0 = it is late: start now).
    public int NextWaitMs(long nowMs)
    {
        _dueMs += MobWorld.TickMs;
        return (int)Math.Max(0, _dueMs - nowMs);
    }
}
