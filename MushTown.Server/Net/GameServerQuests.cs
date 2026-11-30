using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Server;

// The quests: the server keeps one copy of each client's quest log over the shared quest defs (official plus customs). The client's Sync is adopted as the copy, accept, turn-in and forfeit
// intents run the same act on it and are confirmed, and a judged kill ticks the killer's quests and pushes the bumped counters back to him alone.
public sealed partial class GameServer
{
    private readonly Dictionary<int, QuestData> _questDefs = new(); // quest defs (shared ref: one log per client over these)
    private readonly Dictionary<int, (QuestLog log, CharaSlot chara)> _questLogs = new(); // quest copies per client (missing = CLI or pre-Sync)
    private readonly Dictionary<int, HashSet<int>> _questDropped = new(); // quests whose complete/forfeit already landed: a trailing Sync must not restore them

    // Quest defs the server judges against: official plus customs (same
    // files, same clash rule as the client). No validation here: the host's
    // client already fails loud on bad customs at boot; a joiner's foreign
    // customs simply match no def and its intents go unanswered.
    private void LoadQuestDefs(string assetsDir)
    {
        string questDir = Path.Combine(assetsDir, "quest");
        if (Directory.Exists(questDir))
            foreach (string f in Directory.GetFiles(questDir, "*.json"))
            {
                var q = LoadJson<QuestData>(f);
                _questDefs[q.QuestId] = q;
            }
        string custom = Path.Combine(Path.GetDirectoryName(assetsDir)!, "quests");
        if (Directory.Exists(custom))
            foreach (string f in Directory.GetFiles(custom, "*.json"))
            {
                var q = LoadJson<QuestData>(f);
                _questDefs[q.QuestId] = q;
            }
    }

    private static T LoadJson<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream)
            ?? throw new InvalidDataException($"{path} is empty or broken");
    }

    // A client's quest state: level plus taken/done ids plus kill counters.
    // Adopted as the authoritative copy (it is the player's save); from here
    // the server evolves it through judged kills and confirmed intents, and
    // the client re-syncs on level-up to carry the mirror. Malformed means a
    // foreign client. One log per client over the shared defs: states are
    // per-log, so a shared log would tangle clients.
    private void OnQuestSync(int id, byte[] payload)
    {
        var chara = new CharaSlot();
        try
        {
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var r = new BinaryReader(ms);
            chara.Level = r.ReadInt32();
            for (int n = r.ReadInt32(); n > 0; n--) chara.Quests.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) chara.QuestsDone.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) chara.QuestKills[r.ReadString()] = r.ReadInt32();
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            throw new InvalidDataException($"bad quest sync from {id} ({ex.Message})");
        }
        int oldLevel = 0;
        lock (_mobLock)
        {
            // Re-syncs merge, never clobber: a level-up Sync can trail an
            // intent or a kill push still in flight, so membership unions
            // and counters take the max (a Sync racing its QuestOk re-grows
            // then re-shrinks: harmless, payouts stay client-guarded).
            if (_questLogs.TryGetValue(id, out var old))
            {
                oldLevel = old.chara.Level;
                foreach (int q in old.chara.Quests) if (!chara.Quests.Contains(q)) chara.Quests.Add(q);
                foreach (int q in old.chara.QuestsDone) if (!chara.QuestsDone.Contains(q)) chara.QuestsDone.Add(q);
                foreach (var kv in old.chara.QuestKills)
                    chara.QuestKills[kv.Key] = Math.Max(kv.Value, chara.QuestKills.TryGetValue(kv.Key, out int n) ? n : 0);
            }
            // A Sync can trail a complete/forfeit: the client has not seen the
            // answer yet, so its snapshot still names the quest. The server
            // already removed it; do not let the union take it back.
            if (_questDropped.TryGetValue(id, out var dropped))
                foreach (int q in dropped)
                {
                    chara.Quests.Remove(q);
                    if (_questDefs.TryGetValue(q, out var def))
                        for (int i = 0; i < def.Kills.Count; i++) chara.QuestKills.Remove($"{q}:{i}");
                }
            var log = new QuestLog(_questDefs);
            log.Sync(chara);
            _questLogs[id] = (log, chara);
        }
        if (oldLevel != chara.Level) // a level-up: the party list shows the level
        {
            lock (_partyOps)
            {
                int party = _party.PartyOf(id);
                if (party != 0) PushParty(party);
            }
        }
    }

    // An accept/turn-in/forfeit intent: the server runs the same act on its
    // copy and confirms, so a client can only take what it may, turn in what
    // it finished, and drop what it holds. A failed act answers nothing (the
    // client pre-checks on the same state, so only a hacked client hears
    // silence). Unknown quests (joiner customs the host lacks) and missing
    // copies (CLI, pre-Sync) also answer nothing: logged, never fatal.
    private void OnQuestIntent(int id, bool complete, bool abandon, int quest)
    {
        lock (_mobLock)
        {
            if (!_questLogs.TryGetValue(id, out var q) || !_questDefs.ContainsKey(quest))
            {
                _log($"client {id} asked about untracked quest {quest}");
                return;
            }
            bool ok = abandon ? q.log.Abandon(q.chara, quest)
                : complete ? q.log.Complete(q.chara, quest) : q.log.Accept(q.chara, quest);
            if (!ok) return;
            if (complete || abandon)
            {
                if (!_questDropped.TryGetValue(id, out var dropped))
                    _questDropped[id] = dropped = new HashSet<int>();
                dropped.Add(quest);
            }
            else if (_questDropped.TryGetValue(id, out var accepted))
                accepted.Remove(quest);
            if (abandon) Send(_clients[id], Net.Encode(Net.QuestGone, w => w.Write(quest)));
            else Send(_clients[id], Net.Encode(Net.QuestOk, w => { w.Write(quest); w.Write(complete); }));
        }
    }

    // One of the attacker's kills: its quests tick on the server's copy and
    // each bumped counter is pushed back (the client sets, never bumps, in
    // net play). No copy means nothing hunts (CLI, pre-Sync): skip quietly.
    private void PushQuestKills(int attacker, int mob)
    {
        if (!_questLogs.TryGetValue(attacker, out var q)) return;
        var client = _clients[attacker]; // our own read loop: this id is always present
        foreach (var b in q.log.BumpKills(q.chara, mob))
            Send(client, Net.Encode(Net.QuestKill, w =>
            {
                w.Write(b.quest);
                w.Write(b.index);
                w.Write(b.count);
            }));
    }
}
