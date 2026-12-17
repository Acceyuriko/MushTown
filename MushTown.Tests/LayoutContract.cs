using System.Text.Json;

namespace MushTown.Tests;

// The load contract every static layout class shares. Each test keeps its own
// temp file and its own static save/restore; these helpers only run one
// scenario on the path the test prepared.
internal static class LayoutContract
{
    public static void AssertPartialFileKeepsMissing(
        Action<string> load,
        string path,
        string partialJson,
        Action assertPartial)
    {
        load(path);
        File.WriteAllText(path, partialJson);
        load(path);
        assertPartial();
    }

    public static void AssertBadValuesThrowAndKeepOld(
        Action<string> load,
        string path,
        string fullJson,
        string[] badJsons,
        Action<string> assertBadKept)
    {
        foreach (string json in badJsons)
        {
            load(path);
            File.WriteAllText(path, json);
            try { load(path); Assert.Fail($"expected a JsonException for {json}"); }
            catch (JsonException) { }
            assertBadKept(json);
            File.WriteAllText(path, fullJson);
        }
    }

    public static void AssertBadJsonThrows(Action<string> load, string path)
    {
        try { load(path); Assert.Fail("expected a JsonException"); }
        catch (JsonException) { } // the runtime subtype is internal; the base type is the contract
    }

    public static void AssertMissingFileThrows(Action<string> load, string path) =>
        Assert.ThrowsException<FileNotFoundException>(() => load(path));
}
