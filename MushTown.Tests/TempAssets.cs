namespace MushTown.Tests;

using System.Globalization;
using MushTown.Shared;

// A throwaway assets dir with minimal map/mob json (the server reads
// Life/Footholds/VR plus mob stats, so Actions and art stay out, except a body-height stand action). Deleted on dispose.
public sealed class TempAssets : IDisposable
{
    public string Dir { get; }

    public TempAssets()
    {
        Dir = Path.Combine(Path.GetTempPath(), "mushtown-test-" + Guid.NewGuid(), "assets");
        Directory.CreateDirectory(Path.Combine(Dir, "maps"));
        Directory.CreateDirectory(Path.Combine(Dir, "mob"));
        Directory.CreateDirectory(Path.Combine(Dir, "item"));
        // The drop layout reads the icon width from the exported item def.
        // Tests that place drops use these ids without a real export.
        foreach (int id in new[] { 2000000, 2000002, 2000003, 2000006, 1040012, 1040015, 1302007, 1442004, 1040039 })
            AddItem(id);
        AddSymbolDrops("""{"Areas":[]}"""); // no Arcane Symbol drops unless a test asks for them (T-20261114000523)
    }

    // The Arcane Symbol table beside assets/ (drops/symbols/arcane.json), as the server reads it.
    public void AddSymbolDrops(string json)
    {
        string dir = Path.Combine(Path.GetDirectoryName(Dir)!, "drops", "symbols");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "arcane.json"), json);
    }

    // data/settings.json (ExpRate), beside assets/ too.
    public void AddSettings(string json)
    {
        string dir = Path.Combine(Path.GetDirectoryName(Dir)!, "data");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "settings.json"), json);
    }

    public void AddItem(int id, int iconW = 24) =>
        File.WriteAllText(Path.Combine(Dir, "item", $"{id}.json"),
            $"{{\"ItemId\":{id},\"Name\":\"Item {id}\",\"Image\":\"item/{id}.png\",\"IconW\":{iconW}}}");

    public void AddMap(int map, string lifeJson = "[]", string fhJson = "[]",
        int vrLeft = -1000, int vrTop = -1000, int vrRight = 1000, int vrBottom = 1000, string reactorsJson = "[]", int bossMobId = 0) =>
        File.WriteAllText(Path.Combine(Dir, "maps", $"{map}.json"),
            $"{{\"MapId\":{map},\"Life\":{lifeJson},\"Footholds\":{fhJson},\"Reactors\":{reactorsJson}," +
            $"\"Info\":{{\"VrLeft\":{vrLeft},\"VrTop\":{vrTop},\"VrRight\":{vrRight},\"VrBottom\":{vrBottom}" +
            (bossMobId == 0 ? "" : $",\"BossMobId\":{bossMobId}") + "}}");

    public void AddMob(int mob, long hp, double def = 0, long exp = 0,
        long touch = 5, int speed = 40, int aggro = 200, bool boss = false,
        int level = 0, string elemAttr = "", int bodyH = 0, long maxMp = 0, int revive = 0, int reviveCount = 1, bool fly = false, bool bodyAttack = true)
    {
        string frames = bodyH == 0 ? "" : """{"Image":"","Delay":180,"OriginX":0,"OriginY":""" + bodyH + "}";
        string actions = fly ? "[{\"Name\":\"fly\",\"Frames\":[" + frames + "]}]"
            : bodyH == 0
            ? "[]"
            : "[{\"Name\":\"stand\",\"Frames\":[" + frames + "]}]";
        File.WriteAllText(Path.Combine(Dir, "mob", $"{mob}.json"),
            $"{{\"MobId\":{mob},\"Level\":{level},\"ElemAttr\":\"{elemAttr}\",\"MaxHp\":{hp},\"MaxMp\":{maxMp},\"Def\":{def.ToString(CultureInfo.InvariantCulture)},\"Exp\":{exp}," +
            $"\"Touch\":{touch},\"BodyAttack\":{(bodyAttack ? "true" : "false")},\"Speed\":{speed},\"Aggro\":{aggro},\"Boss\":{(boss ? "true" : "false")},\"Actions\":{actions}" +
            (revive == 0 ? "" : $",\"Revive\":[{string.Join(',', Enumerable.Repeat(revive, reviveCount))}]") + "}");
        if (boss) // spawned mobs need a table: the boss purse or plain potions
            AddDrops(mob, """[{"Item":2000000,"Chance":1,"Count":2},{"Item":2000003,"Chance":1,"Count":1},{"Item":1442004,"Chance":1,"Count":1}]""", 150, 300);
        else
            AddDrops(mob, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1}]""");
    }

    // A ground mob with one WZ type-0 attack1 (the normal-mob melee AI): attack1's
    // frame delays give the animation time, attackAfter and lt/rb the blow. No box.
    public void AddMeleeMob(int mob, long hp, long touch = 5, int attackAfter = 500, int attackMs = 500,
        int ltX = -100, int ltY = -100, int rbX = 100, int rbY = 0, int attackRatio = 100, int cooltime = 0,
        long exp = 0, int level = 0, int revive = 0)
    {
        File.WriteAllText(Path.Combine(Dir, "mob", $"{mob}.json"),
            $"{{\"MobId\":{mob},\"Level\":{level},\"MaxHp\":{hp},\"Def\":0,\"Exp\":{exp},\"Touch\":{touch},\"BodyAttack\":true," +
            "\"Speed\":40,\"Aggro\":200,\"Boss\":false," +
            "\"Actions\":[{\"Name\":\"stand\",\"Frames\":[{\"Image\":\"\",\"Delay\":180,\"OriginX\":0,\"OriginY\":0}]}," +
            $"{{\"Name\":\"attack1\",\"Frames\":[{{\"Image\":\"\",\"Delay\":{attackMs},\"OriginX\":0,\"OriginY\":0}}]}}]," +
            $"\"Attacks\":[{{\"Index\":0,\"Action\":1,\"AttackRatio\":{attackRatio},\"Cooltime\":{cooltime},\"AttackAfter\":{attackAfter}," +
            $"\"Range\":{{\"LtX\":{ltX},\"LtY\":{ltY},\"RbX\":{rbX},\"RbY\":{rbY}}}}}]" +
            (revive == 0 ? "" : $",\"Revive\":[{revive}]") + "}");
        AddDrops(mob, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1}]""");
    }

    // A ground mob with one WZ type-2 shot (T-20261230002332): attack1's frame
    // delay is the animation time, sp/r/bulletSpeed the WZ shot.
    public void AddBallMob(int mob, long hp, long touch = 5, int attackAfter = 300, int attackMs = 600,
        int spX = -50, int spY = -30, int range = 500, int bulletSpeed = 300, int attackRatio = 100,
        long exp = 0, int level = 0)
    {
        File.WriteAllText(Path.Combine(Dir, "mob", $"{mob}.json"),
            $"{{\"MobId\":{mob},\"Level\":{level},\"MaxHp\":{hp},\"Def\":0,\"Exp\":{exp},\"Touch\":{touch},\"BodyAttack\":true," +
            "\"Speed\":40,\"Aggro\":200,\"Boss\":false," +
            "\"Actions\":[{\"Name\":\"stand\",\"Frames\":[{\"Image\":\"\",\"Delay\":180,\"OriginX\":0,\"OriginY\":0}]}," +
            $"{{\"Name\":\"attack1\",\"Frames\":[{{\"Image\":\"\",\"Delay\":{attackMs},\"OriginX\":0,\"OriginY\":0}}]}}]," +
            $"\"Attacks\":[{{\"Index\":0,\"Action\":1,\"Type\":2,\"AttackRatio\":{attackRatio},\"BulletSpeed\":{bulletSpeed},\"AttackAfter\":{attackAfter}," +
            $"\"Range\":{{\"SpX\":{spX},\"SpY\":{spY},\"R\":{range}}}}}]," +
            "\"AttackBalls\":[{\"Name\":\"attack1\",\"Frames\":[{\"Image\":\"\",\"Delay\":120,\"OriginX\":0,\"OriginY\":0}]}]}");
        AddDrops(mob, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1}]""");
    }

    // The 0+2 pair (T-20261230002332): attack1 is the WZ melee box, attack2 a shot.
    public void AddDualSlotMob(int mob, long hp, long touch = 5, int attackAfter = 300, int attackMs = 600,
        int ltX = -100, int ltY = -100, int rbX = 0, int rbY = 0,
        int spX = -50, int spY = -30, int range = 600, int bulletSpeed = 300, int attackRatio = 100,
        long exp = 0, int level = 0)
    {
        File.WriteAllText(Path.Combine(Dir, "mob", $"{mob}.json"),
            $"{{\"MobId\":{mob},\"Level\":{level},\"MaxHp\":{hp},\"Def\":0,\"Exp\":{exp},\"Touch\":{touch},\"BodyAttack\":true," +
            "\"Speed\":40,\"Aggro\":200,\"Boss\":false," +
            "\"Actions\":[{\"Name\":\"stand\",\"Frames\":[{\"Image\":\"\",\"Delay\":180,\"OriginX\":0,\"OriginY\":0}]}," +
            $"{{\"Name\":\"attack1\",\"Frames\":[{{\"Image\":\"\",\"Delay\":{attackMs},\"OriginX\":0,\"OriginY\":0}}]}}," +
            $"{{\"Name\":\"attack2\",\"Frames\":[{{\"Image\":\"\",\"Delay\":{attackMs},\"OriginX\":0,\"OriginY\":0}}]}}]," +
            $"\"Attacks\":[{{\"Index\":0,\"Action\":1,\"AttackRatio\":{attackRatio},\"AttackAfter\":{attackAfter}," +
            $"\"Range\":{{\"LtX\":{ltX},\"LtY\":{ltY},\"RbX\":{rbX},\"RbY\":{rbY}}}}}," +
            $"{{\"Index\":1,\"Action\":2,\"Type\":2,\"AttackRatio\":{attackRatio},\"BulletSpeed\":{bulletSpeed},\"AttackAfter\":{attackAfter}," +
            $"\"Range\":{{\"SpX\":{spX},\"SpY\":{spY},\"R\":{range}}}}}]," +
            "\"AttackBalls\":[{\"Name\":\"attack2\",\"Frames\":[{\"Image\":\"\",\"Delay\":120,\"OriginX\":0,\"OriginY\":0}]}]}");
        AddDrops(mob, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1}]""");
    }

    // A ground mob with one WZ type-7 instant range attack (T-20261230002333): attack1's
    // frame delay is the animation time, lt/rb and sp the WZ box, the rotate fields the
    // WZ values and AttackEffects the frames the client draws and turns.
    public void AddRotateMob(int mob, long hp, long touch = 5, int attackAfter = 300, int attackMs = 600,
        int ltX = -200, int ltY = -100, int rbX = 20, int rbY = 20, int spX = -20, int spY = -40,
        int rotateMinAngle = 15, int rotateMaxAngle = 30, int rotateMinDistance = 50, int attackRatio = 100,
        long exp = 0, int level = 0)
    {
        File.WriteAllText(Path.Combine(Dir, "mob", $"{mob}.json"),
            $"{{\"MobId\":{mob},\"Level\":{level},\"MaxHp\":{hp},\"Def\":0,\"Exp\":{exp},\"Touch\":{touch},\"BodyAttack\":true," +
            "\"Speed\":40,\"Aggro\":200,\"Boss\":false," +
            "\"Actions\":[{\"Name\":\"stand\",\"Frames\":[{\"Image\":\"\",\"Delay\":180,\"OriginX\":0,\"OriginY\":0}]}," +
            $"{{\"Name\":\"attack1\",\"Frames\":[{{\"Image\":\"\",\"Delay\":{attackMs},\"OriginX\":0,\"OriginY\":0}}]}}]," +
            $"\"Attacks\":[{{\"Index\":0,\"Action\":1,\"Type\":7,\"AttackRatio\":{attackRatio},\"AttackAfter\":{attackAfter}," +
            $"\"RotateMinAngle\":{rotateMinAngle},\"RotateMaxAngle\":{rotateMaxAngle},\"RotateMinDistance\":{rotateMinDistance}," +
            $"\"Range\":{{\"LtX\":{ltX},\"LtY\":{ltY},\"RbX\":{rbX},\"RbY\":{rbY},\"SpX\":{spX},\"SpY\":{spY}}}}}]," +
            "\"AttackEffects\":[{\"Name\":\"attack1\",\"Frames\":[{\"Image\":\"\",\"Delay\":120,\"OriginX\":0,\"OriginY\":0}]}]}");
        AddDrops(mob, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1}]""");
    }

    // assets/mobskill.json as the server reads it (MobAttackKit.Read / MinionKit.Read's table callback).
    public void AddMobSkills(params MobSkillData[] skills) =>
        File.WriteAllText(Path.Combine(Dir, "mobskill.json"),
            System.Text.Json.JsonSerializer.Serialize(new MobSkillTable { Skills = skills.ToList() }));

    // A boss with a rig and its bounding box, like the Zakum body: -149..128 x, -372..-8 y from the feet, on one bone which the dive (attack9) takes 400 px down
    // in 1.37 s and the coming out (skillAfter7) brings back. vertices: another box (x y pairs from the feet, y up).
    public void AddRigMob(int mob, long hp, string vertices = "-149,8,128,8,128,372,-149,372")
    {
        AddMob(mob, hp, boss: true, bodyAttack: false);
        string dir = Path.Combine(Dir, "spineboss", $"{mob}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "rig.json"), """
            {"bones":[{"name":"root"}],
             "slots":[{"name":"box_body","bone":0,"attachment":"box_body"}],
             "skins":{"default":{"box_body":{"box_body":{"type":1,"vertices":[VERTICES]}}}},
             "animations":{"01_stand":{"duration":1},
              "05_teleport_down":{"duration":1.37,"bones":[{"bone":0,"translate":[{"t":0,"x":0,"y":0},{"t":1.37,"x":0,"y":-400}]}]},
              "05_teleport_up":{"duration":1.5,"bones":[{"bone":0,"translate":[{"t":0,"x":0,"y":-333},{"t":0.167,"x":0,"y":0}]}]}}}
            """.Replace("VERTICES", vertices));
        string path = Path.Combine(Dir, "mob", $"{mob}.json");
        File.WriteAllText(path, File.ReadAllText(path).TrimEnd('}') + $",\"Spine\":{{\"Rig\":\"spineboss/{mob}/rig.json\",\"Idle\":\"stand\",\"NoFlip\":true," +
            "\"Actions\":{\"stand\":\"01_stand\",\"attack9\":\"05_teleport_down\",\"skillAfter7\":\"05_teleport_up\"}}}");
    }

    // Drop tables live beside assets/ (repo data, like quests/), so the temp
    // world nests assets one deeper and each test owns its drops sibDir.
    public void AddDrops(int mob, string itemsJson, long mesoMin = 10, long mesoMax = 30)
    {
        string dir = Path.Combine(Path.GetDirectoryName(Dir)!, "drops");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"{mob}.json"),
            $"{{\"MobId\":{mob},\"MesoMin\":{mesoMin},\"MesoMax\":{mesoMax},\"Items\":{itemsJson}}}");
    }

    // The server only reads ids, level band, kills, and rewards, so text stays out.
    public void AddQuest(int quest, int mob, int count, int lvMin = 1, int lvMax = 0, int rewardExp = 0)
    {
        Directory.CreateDirectory(Path.Combine(Dir, "quest"));
        File.WriteAllText(Path.Combine(Dir, "quest", $"{quest}.json"),
            $"{{\"QuestId\":{quest},\"Npc0\":1,\"Npc1\":1,\"LvMin\":{lvMin},\"LvMax\":{lvMax}," +
            $"\"Kills\":[{{\"Mob\":{mob},\"Count\":{count}}}],\"RewardExp\":{rewardExp}}}");
    }

    // A WZ damage skill that judges in the cast (no ball, no action, one segment): the box is 400 wide and 320 tall around the caster,
    // the cap is mobCount mobs.
    public void AddStrikeSkill(int skill, int mobCount = 6)
    {
        var data = new WzSkillData { SkillId = skill, MaxLevel = 10, Kind = WzSkillData.KindActive };
        data.Common["damage"] = SkillFormula.Levels("100", 10);
        data.Common["attackCount"] = SkillFormula.Levels("1", 10);
        data.Common["mobCount"] = SkillFormula.Levels(mobCount.ToString(), 10);
        data.Vectors["lt"] = new[] { -200, -200 };
        data.Vectors["rb"] = new[] { 200, 120 };
        AddWzSkill(data);
    }

    // A WZ buff (no damage line): the server only relays its effect.
    public void AddBuffSkill(int skill) =>
        AddWzSkill(new WzSkillData { SkillId = skill, MaxLevel = 10, Kind = WzSkillData.KindBuff });

    // A WZ skill (the Fire/Poison table): the server reads the whole json (common, vectors, info, element).
    public void AddWzSkill(WzSkillData skill)
    {
        Directory.CreateDirectory(Path.Combine(Dir, "skill", "wz"));
        File.WriteAllText(Path.Combine(Dir, "skill", "wz", $"{skill.SkillId}.json"), System.Text.Json.JsonSerializer.Serialize(skill));
    }

    public void Dispose()
    {
        Directory.Delete(Path.GetDirectoryName(Dir)!, true); // the guid root: assets plus its drops sibDir
    }
}
