using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class BuildWirePrecisionTests
{
    [DataTestMethod]
    [DataRow(38.0, 30.0)]
    [DataRow(41.45, 52.75)]
    public void BuildWire_RoundTripsBothPreciseFieldsAndFollowingFields(double finalDamage, double ied)
    {
        var build = new Build(100, 50, 160, 1, 2, 3, 4, finalDamage, 5, ied, 200, (int)WeaponType.Staff, Arc: 123, Job: StatTables.FirePoisonMage);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        Net.WriteBuild(writer, build);
        Assert.AreEqual(100L, stream.Length);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        Assert.AreEqual(build, Net.ReadBuild(reader));
        Assert.AreEqual(stream.Length, stream.Position);
    }
}
