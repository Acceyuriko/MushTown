namespace MushTown.Server;

// The room of one boss battle map: the time left and each player's death count. It opens with the first player on the map and closes when no player is on it
// (MobWorld.TickRooms), so it is not the fight: its time runs before the summon and after the body's death (then it is the time to get out).
public sealed class BossRoomState
{
    public const int TimeLimitMs = 20 * 60 * 1000; // 20 minutes: the wiki and the user's decision (the videos show 30)
    public const int ClearedMs = 5 * 60 * 1000; // the time left once the body has died (practice mode video; sending everyone out at its end is the user's decision)
    public const int StartDeaths = 5;

    public int LeftMs { get; set; } = TimeLimitMs;
    public Dictionary<int, int> Deaths { get; } = new(); // player id -> his deaths left
    public Dictionary<string, int> DeathsByName { get; } = new(); // the same by character name, for those that died: a reconnect is a new player id
}
