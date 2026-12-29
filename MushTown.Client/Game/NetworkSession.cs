using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Owns the connection and optional hosted server. Game applies received events in its original frame order.
internal sealed class NetworkSession : Component
{
    internal GameServer? Server;
    internal NetClient? Client;

    internal void Start(bool host, string? joinHost, Action<string> log, string assetsDir, int port = Net.Port, double finalRatio = 1)
    {
        if (host)
        {
            Server = new GameServer(log, assetsDir, port, onFatal: ex => { CrashFile.Write(ex); Environment.Exit(1); }, finalRatio: finalRatio);
            try
            {
                Server.Start();
            }
            catch (Exception ex)
            {
                Server = null;
                throw new IOException($"cannot host: port {port} busy? ({ex.Message})", ex);
            }
        }
        Client = new NetClient(log);
        Client.Connect(host ? "127.0.0.1" : joinHost!, host ? Server!.Port : port);
    }

    // Transport methods keep the original call order in the game frame.
    internal void SendState(int map, float x, float y, byte action, byte frame, bool facingRight, bool faded = false, bool dead = false, bool stunned = false, bool slowed = false, bool blasted = false, bool invincible = false, bool reversed = false, byte more = 0, byte extra = 0) => Client?.SendState(map, x, y, action, frame, facingRight, faded, dead, stunned, slowed, blasted, invincible, reversed, more, extra);
    internal void SendCashShop() => Client?.SendCashShop();
    internal void SendDied() => Client?.SendDied();
    internal void SendRevived() => Client?.SendRevived();
    internal void SendAttack() => Client?.SendAttack();
    internal void SendBuild(Build build) => Client?.SendBuild(build);
    internal void SendSkillCast(int skill, int pct) => Client?.SendSkillCast(skill, pct);
    internal void SendPickup(int uid) => Client?.SendPickup(uid);
    internal void SendPetPickup(int uid, float petX, float petY) => Client?.SendPetPickup(uid, petX, petY);
    internal bool SendDropItem(int itemId, int count, string tab, EquipEnhance? enhance = null, bool sacrifice = false, long price = 0) => Client!.SendDropItem(itemId, count, tab, enhance, sacrifice, price);
    internal bool SendDropMesos(long amount) => Client!.SendDropMesos(amount);
    internal void SendAppearance(CharaSlot chara) => Client?.SendAppearance(chara);
    internal void SendPetState(int warp, IReadOnlyList<PetStateEntry> pets) => Client?.SendPetState(warp, pets);
    internal void SendChair(int chairId) => Client?.SendChair(chairId);
    internal void SendPnoHold(bool holding) => Client?.SendPnoHold(holding);
    internal void SendPapulatusSeal() => Client?.SendPapulatusSeal();
    internal void SendName(string name, int plate) => Client?.SendName(name, plate);
    internal void SendQuestSync(CharaSlot chara) => Client?.SendQuestSync(chara);
    internal void SendQuestAccept(int quest) => Client?.SendQuestAccept(quest);
    internal void SendQuestComplete(int quest) => Client?.SendQuestComplete(quest);
    internal void SendQuestAbandon(int quest) => Client?.SendQuestAbandon(quest);
    internal void SendChat(string text) => Client?.SendChat(text);
    internal void SendPartyMake() => Client?.SendPartyMake();
    internal void SendPartyInvite(int target) => Client?.SendPartyInvite(target);
    internal void SendPartyAnswer(bool accept) => Client?.SendPartyAnswer(accept);
    internal void SendPartyLeave() => Client?.SendPartyLeave();
    internal void SendPartyChat(string text) => Client?.SendPartyChat(text);
    internal void SendPartyList() => Client?.SendPartyList();
    internal void SendPartyHp(int pct) => Client?.SendPartyHp(pct);
    internal void SendBossJoin(int room) => Client?.SendBossJoin(room);
    internal void SendBossReady(int map) => Client?.SendBossReady(map);
    internal void SendReactorClick(int reactorId) => Client?.SendReactorClick(reactorId);
    internal void SendUserEffect(byte kind) => Client?.SendUserEffect(kind);
    internal bool TryTake(out RemoteEvent e) => Client!.TryTake(out e);
    internal bool TryTakeMob(out MobEvent e) => Client!.TryTakeMob(out e);
    internal bool TryTakeFx(out SkillFxEvent e) => Client!.TryTakeFx(out e);
    internal List<IWorldEvent> TakeWorldEvents(IEnumerable<Type> order) => Client!.TakeWorldEvents(order);
    internal bool TryTakeMove(out MoveEvent e) => Client!.TryTakeMove(out e);
    internal bool TryTakeHurt(out HurtEvent e) => Client!.TryTakeHurt(out e);
    internal bool TryTakeDrop(out DropEvent e) => Client!.TryTakeDrop(out e);
    internal bool TryTakeName(out NameEvent e) => Client!.TryTakeName(out e);
    internal bool TryTakeAppearance(out AppearanceEvent e) => Client!.TryTakeAppearance(out e);
    internal bool TryTakePetState(out PetStateEvent e) => Client!.TryTakePetState(out e);
    internal bool TryTakeChair(out ChairEvent e) => Client!.TryTakeChair(out e);
    internal bool TryTakeQuest(out QuestEvent e) => Client!.TryTakeQuest(out e);
    internal bool TryTakeChat(out ChatEvent e) => Client!.TryTakeChat(out e);
    internal bool TryTakeParty(out PartyEvent e) => Client!.TryTakeParty(out e);
    internal bool TryTakePartyPlayers(out PartyPlayersEvent e) => Client!.TryTakePartyPlayers(out e);
    internal bool TryTakePartyAsk(out PartyAskEvent e) => Client!.TryTakePartyAsk(out e);
    internal bool TryTakeExp(out long exp) => Client!.TryTakeExp(out exp);
    internal bool TryTakeBossCall(out BossCallEvent e) => Client!.TryTakeBossCall(out e);

    internal void Dispose()
    {
        Client?.Dispose();
        Server?.Dispose();
    }

    internal void Clear()
    {
        Dispose();
        Client = null;
        Server = null;
    }
}
