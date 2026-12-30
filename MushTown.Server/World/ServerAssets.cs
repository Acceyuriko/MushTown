using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Server;

// One mob's numbers as the world keeps them (read once from mob/<id>.json). Boxes: the data its hit boxes come from, for MobPose (null: its data has none).
internal readonly record struct MobStats(long Hp, double Def, long Exp, long Touch, int Speed, int Aggro, bool Boss, int Level, string ElemAttr, int BodyH, long MaxMp, int Revive, int ReviveCount, bool Flies, MobTouchBox? TouchBox, bool BodyAttack, (MobData Data, SpineRigData? Rig)? Boxes, long FixedDamage = 0, bool Invincible = false);

// The files the world reads, loaded when first needed and cached: mob numbers (and their drop tables), the WZ skills, the item defs. The rule stays: the tick never reads a file,
// a cast loads what its ball or zone will need later. Dir is the assets folder.
internal sealed class ServerAssets : Component
{
    public readonly string Dir;
    private readonly Dictionary<int, MobStats> _stats = new();
    private readonly Dictionary<int, WzSkillData> _wzSkills = new(); // the Fire/Poison skills (skill/wz/<id>.json), loaded when first needed
    private readonly Dictionary<int, DropTable> _dropTables = new();
    private readonly Dictionary<int, ItemData> _itemDefs = new();
    private readonly Dictionary<int, MinionKit> _minions = new();
    private readonly Dictionary<int, MobAttackKit?> _attacks = new();
    private MobSkillTable? _mobSkills; // assets/mobskill.json

    public ServerAssets(string dir) => Dir = dir;

    public static T LoadJson<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream)
            ?? throw new InvalidDataException($"{path} is empty or broken");
    }

    // One mob's numbers (and its drop table, which loads with them), read on first ask.
    public MobStats Mob(int mobId)
    {
        if (_stats.TryGetValue(mobId, out var st)) return st;
        var mob = LoadJson<MobData>(Path.Combine(Dir, "mob", $"{mobId}.json"));
        if (mob.MaxHp <= 0 || mob.Def is < 0 or > 5 || mob.Exp < 0)
            throw new InvalidDataException($"mob {mobId} has bad stats (hp {mob.MaxHp}, def {mob.Def}, exp {mob.Exp})");
        if (mob.Touch < 0 || mob.Speed <= 0 || mob.Aggro < 0)
            throw new InvalidDataException($"mob {mobId} has bad ai stats (touch {mob.Touch}, speed {mob.Speed}, aggro {mob.Aggro})");
        int bodyH = (int)mob.BodyHeight;
        var rig = mob.Spine is { } spine ? LoadJson<SpineRigData>(Path.Combine(Dir, spine.Rig)) : null;
        st = new MobStats(mob.MaxHp, mob.Def, mob.Exp, mob.Touch, mob.Speed, mob.Aggro, mob.Boss, mob.Level, mob.ElemAttr, bodyH, mob.MaxMp,
            mob.Revive is { Count: > 0 } ? mob.Revive[0] : 0, // the WZ revive target (an arm's petrified regen, 8800103 -> 8800130)
            mob.Revive?.Count ?? 0, mob.Flies, mob.TouchBox, mob.BodyAttack, // how many the list names (Opachu 8800115 splits into two 8800116)
            MobBox.HasBoxes(mob, rig) ? (mob, rig) : null, mob.FixedDamage, mob.Invincible);
        _dropTables[mobId] = new DropTable(LoadDropTable(mobId)); // before the numbers are cached: a table that fails to load leaves nothing half done
        _attacks[mobId] = MobAttackKit.Read(mob, () => _mobSkills ??= LoadJson<MobSkillTable>(Path.Combine(Dir, "mobskill.json")));
        _stats[mobId] = st;
        return st;
    }

    // Raw MobData (attacks, skills, effects) cached separately from MobStats so boss AIs can read WZ metadata.
    public MobData MobData(int mobId) => LoadJson<MobData>(Path.Combine(Dir, "mob", $"{mobId}.json"));

    // The attack kit Mob() cached with the mob's stats (MobAttackKit.Read): a cache
    // lookup only, so a mob added during a tick never reads a file there.
    public MobAttackKit? Attacks(int mobId) => _attacks.GetValueOrDefault(mobId);

    public MobSkillTable MobSkills() => _mobSkills ??= LoadJson<MobSkillTable>(Path.Combine(Dir, "mobskill.json"));

    // What a summon does by itself (MinionKit.Read), read on first ask.
    public MinionKit Minion(int mobId)
    {
        if (!_minions.TryGetValue(mobId, out var kit))
            _minions[mobId] = kit = MinionKit.Read(LoadJson<MobData>(Path.Combine(Dir, "mob", $"{mobId}.json")),
                () => _mobSkills ??= LoadJson<MobSkillTable>(Path.Combine(Dir, "mobskill.json")));
        return kit;
    }

    // The drop table of a mob that Mob() loaded.
    public DropTable DropTable(int mobId) => _dropTables[mobId];

    public string WzPath(int skill) => Path.Combine(Dir, "skill", "wz", $"{skill}.json");

    public WzSkillData Wz(int skill)
    {
        if (!_wzSkills.TryGetValue(skill, out var wz))
            _wzSkills[skill] = wz = LoadJson<WzSkillData>(WzPath(skill));
        return wz;
    }

    // A skill id that came from a client: the skill, or an error when there is no such skill file.
    public WzSkillData KnownWz(int skill)
    {
        if (!_wzSkills.ContainsKey(skill) && !File.Exists(WzPath(skill)))
            throw new InvalidDataException($"bad skill id {skill}");
        return Wz(skill);
    }

    // One mob's drop table (drops/{mob}.json, repo data): a meso range plus
    // per-item chances. Ranges fail loud here; the client proves item ids
    // against its defs at boot (join mode trusts the host's rolls like
    // every other server-sent id). The pre-check names the hand-data fix
    // (restore from git): a bare missing-file error would not say where
    // the file comes from.
    private DropData LoadDropTable(int mobId)
    {
        string path = Path.Combine(Path.GetDirectoryName(Dir)!, "drops", $"{mobId}.json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"missing drop table for mob {mobId}: {Path.GetFullPath(path)} (repo data: restore it from git)", path);
        var table = LoadJson<DropData>(path);
        if (table.MobId != mobId)
            throw new InvalidDataException($"drop table {mobId} names mob {table.MobId}");
        if (table.MesoMin < 0 || table.MesoMax < table.MesoMin)
            throw new InvalidDataException($"drop table {mobId} has a bad meso range ({table.MesoMin}-{table.MesoMax})");
        foreach (var d in table.Items)
            if (d.Chance <= 0 || d.Chance > 1 || d.Count <= 0)
                throw new InvalidDataException($"drop table {mobId} has a bad entry (item {d.Item}, chance {d.Chance}, count {d.Count})");
        return table;
    }

    // The item def and its info/icon width, cached per id. Item defs are repo
    // data; a missing or old def fails loud so the row never guesses.
    public ItemData ItemDef(int id)
    {
        if (_itemDefs.TryGetValue(id, out var data)) return data;
        string path = Path.Combine(Dir, "item", $"{id}.json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"missing item def for drop {id}: {Path.GetFullPath(path)}", path);
        data = LoadJson<ItemData>(path);
        if (data.IconW <= 0)
            throw new InvalidDataException($"item {id} has no icon width (rerun the exporter)");
        _itemDefs[id] = data;
        return data;
    }
}
