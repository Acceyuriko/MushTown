using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The pet's teleport effect (T-20261214104050): Effect/PetEff.img/Basic/Teleport, the five frames pets warp with (80/80/90/100/110 ms,
// 460 ms in all), with their origins. WZ stores the pictures as 1x1 placeholders behind _outlink into _Canvas; UiPng follows the link.
// Run `panel petteleport` after pulling this change: the client reads assets/effect/petteleport.json and the five pngs under
// assets/effect/petteleport/ when it draws a pet's teleport. The pet art export (`petart`) does not cover this Effect node.
public static partial class Export
{
    internal static bool ExportPetTeleport(WzRoot effect, string outDir)
    {
        var data = new UiFramesData();
        for (int f = 0; f < 5; f++)
            if (!AddDeathFrame(data, effect, "Effect", $"PetEff.img/Basic/Teleport/{f}", $"effect/petteleport/{f}.png", outDir))
                return false;
        WriteJson(Path.Combine(outDir, "effect", "petteleport.json"), data);
        Console.WriteLine("pet teleport: PetEff Basic/Teleport 5 frames");
        return true;
    }
}
