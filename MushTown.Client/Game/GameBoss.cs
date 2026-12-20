using MushTown.Shared;

namespace MushTown.Client;

// A boss room: the family and difficulty that was entered, and the world instance it runs in.
// The room is a value, not one player's trip: InstanceId 0 is the shared world (everyone on the
// map is in the same room); a party entry later makes one room per party with its own instance id
// and the same travel code runs for it. The members of a room are the players of its instance,
// which the server side will own: nothing here holds one player.
internal sealed record BossRoom(int FamilyId, int Difficulty, int MapId, int InstanceId);

// The Boss UI's data and the boss field trip: the boss table from assets/bossparty.json, the room
// the player entered, and the saved map the official exit goes back to.
public partial class MushTownGame
{
    private BossPartyData _bossParty = new();
    private BossRoom? _bossRoom; // the room of this session (null after a relog: the saved return map still knows the way back)
    private BossWindow _bossWindow = null!; // made in the game constructor; the HUD hands it the wheel

    internal BossPartyData BossParty => _bossParty;
    internal BossRoom? BossRoom => _bossRoom;

    private void LoadBossParty() => _bossParty = LoadJson<BossPartyData>(Path.Combine(_assetsDir, "bossparty.json"));

    // The player stands in a boss field with a way back: a boss map of the table, entered from somewhere.
    internal bool InBossField =>
        Chara is { BossReturnMap: > 0 } && _bossParty.InField(_mapSession.Id).Any();

    // A family opens when its entry field has the official way out: the return portal the entry map
    // marks. Teams and levels do not decide it. An entry with an NPC exit joins this check when that
    // entry gets its NPC; today only Zakum has a return portal, so only Zakum is open.
    internal bool BossOpen(BossFamily family) =>
        family.Difficulties.Any(d => WorldMapUi.MapFile(d.EnterFieldId).Portals.Any(p => p.Return));

    // The boss difficulties this game has implemented, as (family key, difficulty number): the Move page
    // lists only these families and difficulties, the detail (Level Requirement, Item Requirement) and
    // the lobby entry use the first one. Today only Zakum Chaos; add a pair here when another difficulty is implemented.
    private static readonly (int Family, int Difficulty)[] ImplementedBoss =
    {
        (1, 3),
    };

    internal static List<BossDifficulty> ImplementedDifficulties(BossFamily family) =>
        family.Difficulties.Where(d => ImplementedBoss.Contains((family.Id, d.Difficulty))).ToList();

    internal static BossDifficulty? DefaultDifficulty(BossFamily family) => ImplementedDifficulties(family).FirstOrDefault();

    internal static List<BossFamily> ImplementedFamilies(BossPartyData party) =>
        party.Ordered().Where(f => ImplementedDifficulties(f).Count > 0).ToList();

    // A map change remembers the trip of a boss field: entering one (with none on disk) keeps the
    // map the player came from, so the official exit always has a way back, even when the world
    // map drops the player in. A return map already saved is kept (a relog lands on the boss map
    // with it), and arriving outside a boss field forgets it and drops the room: every way out
    // (the return door, the world map, death) goes through here. No save here: the next save (the return door,
    // the character screen) writes it.
    private void RememberBossTrip(int mapId)
    {
        if (_bossParty.InField(mapId).Any())
        {
            if (Chara is { BossReturnMap: 0 } inBoss) inBoss.BossReturnMap = _mapSession.Id;
        }
        else
        {
            _bossRoom = null; // left the field: no stale room id
            if (Chara is { BossReturnMap: > 0 } outBoss) outBoss.BossReturnMap = 0;
        }
    }

    // Enter a boss family's lobby: the entry map of its implemented difficulty. The Move page does not
    // pick a difficulty, so the room is not set here (only entering a battle map sets it). The open check
    // is the window's (it disables the button); the map change remembers where the player came from.
    internal void EnterBossLobby(BossFamily family)
    {
        TravelTo(DefaultDifficulty(family)!.EnterFieldId);
        SaveChara(); // the return map is on disk: leaving works after a relog
    }

    // Leave the boss field (the return door): back to the map the player entered from.
    internal void LeaveBoss()
    {
        if (Chara is not { BossReturnMap: > 0 } chara) return;
        int back = chara.BossReturnMap;
        _bossRoom = null;
        TravelTo(back); // the arrival outside a boss field clears the return map
        SaveChara();
    }
}
