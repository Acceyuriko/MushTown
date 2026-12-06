using System.Reflection;
using System.Text.Json;

namespace MushTown.Shared;

// One step of the Star Force table: the odds of the next star in percent and what it costs in meso (140-level gear).
public readonly record struct StarForceStep(double Success, double Fail, double Destroy, long Cost);

// The Star Force numbers of a 140-level piece, read once from Data/starforce.json (the numbers and their sources are in
// .dsh/research/gmsr-enhancement.md section 3). This ticket only shows them in the enhancement window; the Star Force
// ticket (T-20261114000513) rolls the RNG and spends the meso with the same numbers. The table is 140-level only: 140+
// gear is out of scope.
public static class StarForceTable
{
    public const int MaxStars = 30;

    private sealed class Table
    {
        public List<StarForceStep> Steps { get; set; } = new();
    }

    // Step(stars) is the chance to go from that many stars to the next.
    private static readonly List<StarForceStep> Steps = Load();

    public static StarForceStep Step(int stars) => Steps[Math.Clamp(stars, 0, MaxStars - 1)];

    private static List<StarForceStep> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("starforce.json")!;
        return JsonSerializer.Deserialize<Table>(stream)!.Steps;
    }
}
