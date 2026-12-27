using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class GameSettingsPanelTests
{
    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "MushTown.SettingsTest." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [TestMethod]
    public void LegacySettingsWithoutPanelFieldsLoadAsNull()
    {
        string dir = TempDir();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{"Bgm":55,"Sfx":66,"SkillSfx":44,"MesoRate":20,"ExpRate":30,"DropRate":40,"Shake":false,"OwnSkillFx":70,"OtherSkillFx":35}""");

            var s = GameSettings.Load(path);
            Assert.AreEqual(55, s.Bgm);
            Assert.AreEqual(66, s.Sfx);
            Assert.AreEqual(44, s.SkillSfx);
            Assert.AreEqual(new WorldRates(20, 30, 40), s.Rates);
            Assert.IsFalse(s.Shake);
            Assert.AreEqual(70, s.OwnSkillFx);
            Assert.AreEqual(35, s.OtherSkillFx);
            Assert.IsNull(s.PanelPositions);
            Assert.IsNull(s.PanelStates);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void DirtyPanelEntriesAreIgnoredWithoutLosingValidSettings()
    {
        string dir = TempDir();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """
                {
                  "Bgm": 42,
                  "Sfx": 77,
                  "PanelPositions": {
                    "BadNull": null,
                    "BadString": "oops",
                    "BadEmpty": [],
                    "BadOne": [10],
                    "BadThree": [1, 2, 3],
                    "BadElem": [10, "x"],
                    "UnknownWindow": [123, 456],
                    "Inventory": [200, 150]
                  },
                  "PanelStates": {
                    "BadState": "yes",
                    "BadNum": 1,
                    "BadNull": null,
                    "UnknownState": false,
                    "ChatMinimised": true
                  }
                }
                """);

            var s = GameSettings.Load(path);
            Assert.AreEqual(42, s.Bgm);
            Assert.AreEqual(77, s.Sfx);
            Assert.IsNotNull(s.PanelPositions);
            Assert.AreEqual(2, s.PanelPositions.Count);
            CollectionAssert.AreEqual(new[] { 123, 456 }, s.PanelPositions["UnknownWindow"]);
            CollectionAssert.AreEqual(new[] { 200, 150 }, s.PanelPositions["Inventory"]);
            Assert.IsNotNull(s.PanelStates);
            Assert.AreEqual(2, s.PanelStates.Count);
            Assert.IsFalse(s.PanelStates["UnknownState"]);
            Assert.IsTrue(s.PanelStates["ChatMinimised"]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void NonObjectPanelContainersLoadAsNull()
    {
        string dir = TempDir();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{"Bgm":33,"PanelPositions":[1,2],"PanelStates":"invalid"}""");

            var s = GameSettings.Load(path);
            Assert.AreEqual(33, s.Bgm);
            Assert.IsNull(s.PanelPositions);
            Assert.IsNull(s.PanelStates);
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void SaveMergesPanelPositionsStatesAndAudioIndependently()
    {
        string dir = TempDir();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            GameSettings.Save(path, s =>
            {
                s.PanelPositions = new Dictionary<string, int[]> { ["Equip"] = new[] { 120, 80 } };
            });
            GameSettings.Save(path, s =>
            {
                s.PanelStates ??= new Dictionary<string, bool>();
                s.PanelStates["ChatMinimised"] = true;
            });
            GameSettings.Save(path, s => s.Bgm = 25);

            var loaded = GameSettings.Load(path);
            Assert.AreEqual(25, loaded.Bgm);
            Assert.IsNotNull(loaded.PanelPositions);
            CollectionAssert.AreEqual(new[] { 120, 80 }, loaded.PanelPositions["Equip"]);
            Assert.IsNotNull(loaded.PanelStates);
            Assert.IsTrue(loaded.PanelStates["ChatMinimised"]);
        }
        finally { Directory.Delete(dir, true); }
    }
}
