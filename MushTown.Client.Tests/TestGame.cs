using System.Reflection;
using MushTown.Client;
using Microsoft.Xna.Framework.Input;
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

    public static object? Call(object o, string method, params object?[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    // One item taken off the ground: the claim a client makes when the take reaches it (the drop of uid 9, taken by this
    // client, of DropKind.Item).
    public static void TakeSymbol(MushTownGame game, int id) =>
        Call(game, "ApplyDropTake", 9, -1, true, DropKind.Item, id, 1, 0L);

    // The real keyboard and mouse must not reach a test: a held left button turns the cursor to the click hand, a key held on the real keyboard would be read as a press.
    public static void EmptyInput(MushTownGame game) => game.UseInput(() => new KeyboardState(), () => new MouseState());

    // The character is slot 0 of a fresh save.
    public static MushTownGame Loaded(string shotName, CharaSlot chara, bool sureEnhance = false, int startStars = 0, double finalRatio = 1)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) break;
            if (d.Parent == null) Assert.Inconclusive("no exported assets/ui/enchfx/fx.json above the test output: this check needs the repo (run: dotnet run --project MushTown.Exporter -- panel enhance)");
        }
        // A game owns the windows: the list is static, and WindowFor reads the first window of an action, so a game made after
        // another one would answer with the dead game's windows.
        UiWindow.List.Clear();
        var game = new MushTownGame(new ShotOptions { Path = shotName }, false, null, false, sureEnhance, startStars, finalRatio);
        try
        {
            EmptyInput(game);
            var save = new SaveData();
            save.Slots[0] = chara;
            Get<CharaSession>(game, "_session").Save = save;
            Get<CharaSession>(game, "_session").Slot = 0;
            Call(game, "LoadManifest");
            Call(game, "LoadItemDefs");
            Call(game, "LoadSkillDefs");
            Call(game, "LoadVMatrix");
            var charas = Get<Dictionary<(int skin, string action), CharaData>>(game, "_charas");
            foreach (string action in Net.Actions) charas[(0, action)] = new CharaData();
            return game;
        }
        catch { game.Dispose(); throw; }
    }
}
