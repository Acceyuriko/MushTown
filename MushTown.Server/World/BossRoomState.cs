namespace MushTown.Server;

// The room of one boss battle map: the time left and each player's death count. It opens with the first player on the map and closes when no player is on it
// (MobWorld.TickRooms), so it is not the fight: its time runs before the summon and after the body's death (then it is the time to get out).
public sealed class BossRoomState
{
    public const int TimeLimitMs = 20 * 60 * 1000; // 20 minutes: the wiki and the user's decision (the videos show 30)
    public const int ClearedMs = 5 * 60 * 1000; // the time left once the body has died (practice mode video; sending everyone out at its end is the user's decision)
    public const int ReadyTimeoutMs = 15_000; // fallback wait for all BossReady signals before force-starting the room
    public const int StartDeaths = 5;

    public int LeftMs { get; set; }
    public bool Started { get; set; }
    public bool Ended { get; set; }
    public int ReadyWaitMs { get; set; }
    public HashSet<int> ReadyPlayers { get; } = new();
    public HashSet<int> AwaitingCall { get; } = new();
    public Dictionary<int, int> Deaths { get; } = new(); // player id -> his deaths left

    public BossRoomState(int timeLimitMs = TimeLimitMs, bool started = true)
    {
        LeftMs = timeLimitMs;
        Started = started;
    }

    public void MarkReady(int playerId)
    {
        ReadyPlayers.Add(playerId);
        AwaitingCall.Remove(playerId);
    }
}
