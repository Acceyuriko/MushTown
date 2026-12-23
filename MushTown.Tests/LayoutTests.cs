using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class LayoutTests
{
    private const string Full = """{"plate":[5,6],"hpmp":[7,8],"qslot":[13,14],"qslotcap":[3,4],"qslotpitch":[36,37],"qslotselect":[-3,-4]}""";

    // Layout fields are shared statics: leave them as found.
    private ((int X, int Y) plate, (int X, int Y) hpmp, (int X, int Y) qslot, (int X, int Y) qslotcap, (int X, int Y) qslotpitch, (int X, int Y) qslotselect) _saved;

    [TestInitialize]
    public void Save() => _saved = (Layout.Plate, Layout.HpMp, Layout.Qslot, Layout.QslotCap, Layout.QslotPitch, Layout.QslotSelect);

    [TestCleanup]
    public void Restore() => (Layout.Plate, Layout.HpMp, Layout.Qslot, Layout.QslotCap, Layout.QslotPitch, Layout.QslotSelect) = _saved;

    [TestMethod]
    public void Load_FullFile_OverridesAll()
    {
        string path = WriteTemp(Full);
        try
        {
            Layout.Load(path);
            Assert.AreEqual((5, 6), Layout.Plate);
            Assert.AreEqual((7, 8), Layout.HpMp);
            Assert.AreEqual((13, 14), Layout.Qslot);
            Assert.AreEqual((3, 4), Layout.QslotCap);
            Assert.AreEqual((36, 37), Layout.QslotPitch);
            Assert.AreEqual((-3, -4), Layout.QslotSelect);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void Load_PartialFile_KeepsMissing()
    {
        string path = WriteTemp(Full);
        try
        {
            LayoutContract.AssertPartialFileKeepsMissing(
                Layout.Load,
                path,
                """{"_help":"ignored","qslot":[100,200]}""",
                () =>
                {
                    Assert.AreEqual((100, 200), Layout.Qslot);
                    Assert.AreEqual((5, 6), Layout.Plate);
                    Assert.AreEqual((7, 8), Layout.HpMp);
                    Assert.AreEqual((3, 4), Layout.QslotCap);
                    Assert.AreEqual((36, 37), Layout.QslotPitch);
                    Assert.AreEqual((-3, -4), Layout.QslotSelect);
                });
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void Load_BadValue_ThrowsAndKeepsOld()
    {
        string path = WriteTemp(Full);
        try
        {
            string[] bad = ["{\"qslot\":[100,200],\"plate\":[1]}", "{\"qslot\":[100,200],\"plate\":\"bad\"}", "{\"qslot\":[100,200],\"hpmp\":[1.5,2]}", "{\"qslot\":[100,200],\"plate\":[1,2,3]}"];
            LayoutContract.AssertBadValuesThrowAndKeepOld(
                Layout.Load,
                path,
                Full,
                bad,
                json =>
                {
                    Assert.AreEqual((13, 14), Layout.Qslot, json);
                    Assert.AreEqual((7, 8), Layout.HpMp, json);
                });
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void Load_BadJson_Throws()
    {
        string path = WriteTemp("{oops");
        try
        {
            LayoutContract.AssertBadJsonThrows(Layout.Load, path);
        }
        finally { File.Delete(path); }
    }

    // The boxes of a boss battle map (T-20261221183116) take every spot from the file.
    [TestMethod]
    public void Load_BossRoomBoxes_ReadsEverySpot()
    {
        var saved = (Layout.BossTimer, Layout.BossTimerX, Layout.BossTimerY, Layout.BossDeath, Layout.BossDeathX, Layout.BossDeathY, Layout.BossDeathDx, Layout.BossDeathDy);
        string path = WriteTemp("""{"bosstimer":[1,2],"bosstimerx":[3,4,5,6],"bosstimery":7,"bossdeath":[8,9],"bossdeathx":[10,11],"bossdeathy":12,"bossdeathdx":[1,1,1,1,1,1,1,1,1,1],"bossdeathdy":[2,2,2,2,2,2,2,2,2,2]}""");
        try
        {
            Layout.Load(path);
            Assert.AreEqual((1, 2), Layout.BossTimer);
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 6 }, Layout.BossTimerX);
            Assert.AreEqual(7, Layout.BossTimerY);
            Assert.AreEqual((8, 9), Layout.BossDeath);
            CollectionAssert.AreEqual(new[] { 10, 11 }, Layout.BossDeathX);
            Assert.AreEqual(12, Layout.BossDeathY);
            CollectionAssert.AreEqual(Enumerable.Repeat(1, 10).ToArray(), Layout.BossDeathDx);
            CollectionAssert.AreEqual(Enumerable.Repeat(2, 10).ToArray(), Layout.BossDeathDy);
        }
        finally
        {
            File.Delete(path);
            (Layout.BossTimer, Layout.BossTimerX, Layout.BossTimerY, Layout.BossDeath, Layout.BossDeathX, Layout.BossDeathY, Layout.BossDeathDx, Layout.BossDeathDy) = saved;
        }
    }

    [TestMethod]
    public void Load_MissingFile_Throws()
    {
        string path = Path.Combine(Path.GetTempPath(), $"layout-nope-{Guid.NewGuid():N}.json");
        LayoutContract.AssertMissingFileThrows(Layout.Load, path);
    }

    private static string WriteTemp(string json)
    {
        string path = Path.Combine(Path.GetTempPath(), $"layout-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }
}
