using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// A MushTownGame with the exported tables loaded (the items, the skills, the V Matrix) and an empty doll, for the tests that run a window's real code up to a gear change
// (PushBuild reads every item and skill, PushAppearance walks the doll). The assets come from the repo: no assets/ above the test output = Inconclusive.
internal static class TestGame
{
    public static T Get<T>(object o, string field) =>
        (T)typeof(MushTownGame).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    public static void Set(MushTownGame game, string field, object? value) =>
        typeof(MushTownGame).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(game, value);

    public static void Call(MushTownGame game, string method) =>
        typeof(MushTownGame).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, null);

    // The character is slot 0 of a fresh save.
    public static MushTownGame Loaded(string shotName, CharaSlot chara, bool sureEnhance = false, int startStars = 0)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) break;
            if (d.Parent == null) Assert.Inconclusive("no exported assets/ui/enchfx/fx.json above the test output: this check needs the repo (run: dotnet run --project MushTown.Exporter -- panel enhance)");
        }
        var game = new MushTownGame(new ShotOptions { Path = shotName }, false, null, false, sureEnhance, startStars);
        var save = new SaveData();
        save.Slots[0] = chara;
        Set(game, "_save", save);
        Set(game, "_slot", 0);
        Call(game, "LoadManifest");
        Call(game, "LoadItemDefs");
        Call(game, "LoadSkillDefs");
        Call(game, "LoadVMatrix");
        var charas = Get<Dictionary<(int skin, string action), CharaData>>(game, "_charas");
        foreach (string action in Net.Actions) charas[(0, action)] = new CharaData();
        return game;
    }
}
