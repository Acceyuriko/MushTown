using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261222214403: the Skill SFX slider. A quiet game plays nothing, so the test reads what every effect was asked to
// play at (MushTownGame.SfxAsked).
[TestClass]
public class SkillSfxTests
{
    [TestMethod]
    public void SkillSfxOff_SilencesWhatSkillsPlay_AndNothingElse()
    {
        string path = Path.GetTempFileName();
        try
        {
            GameSettings.Save(path, settings => settings.SkillSfx = 0);
            var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage, Mp = 1_000_000 };
            using var game = TestGame.Loaded("skill-sfx.png", chara);
            TestGame.Get<CharaSession>(game, "_session").SettingsPath = path;
            TestGame.Call(game, "LoadSettings");
            var floor = new MapData { Footholds = { new FootholdItem { X1 = -1000, Y1 = 0, X2 = 1000, Y2 = 0 } } };
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000, floor);
            TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "LoadQuestData"); // a kill counts toward the quests
            TestGame.Call(game, "RefreshStats");
            var asked = new List<(string Key, int Volume)>();
            game.SfxAsked = (key, volume) => asked.Add((key.StartsWith("swing", StringComparison.Ordinal) ? "swing" : key, volume));

            var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
            WzSkillData Skill(int id)
            {
                var wz = skills[id];
                wz.VSkill = false; // a V skill would need a node
                return wz;
            }
            TestGame.Call(game, "UpdateManaWave", true, true); // first: a cast below locks the character
            TestGame.Call(game, "CastTimedBuff", Skill(WzSkillData.ArcaneOverdrive));
            TestGame.Call(game, "ToggleSkill", Skill(WzSkillData.ManaOverload));
            TestGame.Call(game, "CastShield", Skill(WzSkillData.ElementalAdaptation));
            TestGame.Call(game, "CastWzActive", Skill(WzSkillData.EnergyBolt));
            TestGame.Get<CombatSession>(game, "_combat").Fighter.AttackLock = 0;
            TestGame.Call(game, "CastFountain", Skill(WzSkillData.ErdaShower), Skill(WzSkillData.ErdaFountain));
            CollectionAssert.AreEqual(new[] { ("jump", 0), ("buff", 0), ("buff", 0), ("buff", 0), ("swing", 0), ("swing", 0) }, asked, "what the casts play");

            asked.Clear();
            const int snail = 100000;
            TestGame.Call(game, "ApplySpawn", 900001, snail, 0f, 0f, 100L, 100L);
            Hit(game, WzSkillData.EnergyBolt, 50); // a skill's hit
            Hit(game, 0, 30); // a basic swing's hit
            Hit(game, WzSkillData.EnergyBolt, 0); // the death cry is the mob's, even from a skill
            TestGame.Call(game, "ApplyDropTake", 9, -1, true, DropKind.Mesos, 0, 0, 5L);
            CollectionAssert.AreEqual(new[] { ("hit", 0), ("hit", 80), ("die_snail", 80), ("pickup", 80) }, asked, "what the hits and a pickup play");
            Assert.AreEqual(80, TestGame.Get<BgmPlayer>(game, "_bgm").Volume, "the music is left alone");
        }
        finally { File.Delete(path); }
    }

    private static void Hit(MushTownGame game, int skill, long hpLeft) =>
        TestGame.Call(game, "ApplyHit", 900001, 10L, hpLeft, true, 0L, skill, false, true, 0, false);
}
