namespace MushTown.Server;

// The room of one boss battle map: the time left and each player's death count. It opens with the first player on the map and closes when no player is on it
// (MobWorld.TickRooms), so it is not the fight: its time runs before the summon and after the body's death.
public sealed class BossRoomState
{
    public const int TimeLimitMs = 20 * 60 * 1000; // 20 minutes: the wiki and the user's decision (the videos show 30)
    public const int StartDeaths = 5;

    public int LeftMs { get; set; } = TimeLimitMs;
    public Dictionary<int, int> Deaths { get; } = new(); // player id -> his deaths left
}
