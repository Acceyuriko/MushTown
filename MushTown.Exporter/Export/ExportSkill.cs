using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Skill art export helper (ExportWzSkill uses it).
public static partial class Export
{
    // Saves one flat frame list (int-named png children) as dir/{i}.png.
    private static bool SaveSkillFrames(Wz_Node list, string dir, List<string> into, string outDir, HashSet<string> saved, int id)
    {
        var frames = new List<(int key, Wz_Node node)>();
        foreach (Wz_Node f in list.Nodes)
        {
            if (!int.TryParse(f.Text, out int key))
            {
                Console.WriteLine($"skill {id} {dir}: non-frame child {f.Text}");
                return false;
            }
            frames.Add((key, f));
        }
        int i = 0;
        foreach ((int _, Wz_Node f) in frames.OrderBy(t => t.key))
        {
            if (f.Value is not Wz_Png png)
            {
                Console.WriteLine($"skill {id} {dir} frame {f.Text}: not a png");
                return false;
            }
            string path = $"{dir}/{i}.png";
            SaveOnce(png, Path.Combine(outDir, path), saved);
            into.Add(path);
            i++;
        }
        if (into.Count == 0)
        {
            Console.WriteLine($"skill {id} {dir}: no frames");
            return false;
        }
        return true;
    }
}
