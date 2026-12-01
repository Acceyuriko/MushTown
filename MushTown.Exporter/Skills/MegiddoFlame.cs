using System.Globalization;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter.Skills;

// Megiddo Flame: its flames are SecondAtom atoms, and their art is in Etc.wz, not under the skill node (see MushTown.Shared/Skills/FirePoison/MegiddoFlame.cs).
[ExportSkill(WzSkillData.MegiddoFlame)]
internal sealed class MegiddoFlame : SkillExporter
{
    // The atoms the skill lists (SecondAtom/atom/<n>: createDelay, enableDelay, expire, dataIndex, and pos for the ones that start above the caster): the ones with a pos are the flames, Vectors flame0..,
    // and the wait before they fly goes to Info["enableDelay"] (with createDelay and expire; the atom with no pos is the split flame: Info splitCreateDelay, splitEnableDelay). The atom they point to (Etc SecondAtom.img/atom/<dataIndex>) gives the flame in flight (layer/parentAtom: Art["ball"], BallFrames), where it lands
    // (layer/endEff: Art["special"], SpecialFrames) and its search box (command with type 20: Vectors atomLt, atomRb).
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        int id = data.SkillId;
        var atoms = Export.WzSkillNode(ctx.BaseRoot, id).Nodes["SecondAtom"]!.Nodes["atom"]!;
        var flames = atoms.Nodes.Where(a => a.Nodes["pos"] != null).OrderBy(a => int.Parse(a.Text, CultureInfo.InvariantCulture)).ToList();
        for (int i = 0; i < flames.Count; i++)
        {
            var pos = (Wz_Vector)flames[i].Nodes["pos"]!.Value;
            data.Vectors[$"flame{i}"] = new[] { pos.X, pos.Y };
        }
        data.Info["enableDelay"] = Export.Text(flames[0].Nodes["enableDelay"]); // the three fly together
        data.Info["createDelay"] = Export.Text(flames[0].Nodes["createDelay"]);
        data.Info["expire"] = Export.Text(flames[0].Nodes["expire"]); // how long the atoms of a cast live
        var split = atoms.Nodes.Single(a => a.Nodes["pos"] == null); // the atom with no pos is the flame a hit splits off: it comes up at the mob
        data.Info["splitCreateDelay"] = Export.Text(split.Nodes["createDelay"]);
        data.Info["splitEnableDelay"] = Export.Text(split.Nodes["enableDelay"]);
        var atom = ctx.BaseRoot.Find($"Etc/SecondAtom.img/atom/{Export.Text(flames[0].Nodes["dataIndex"])}");
        var box = atom?.Nodes["command"]?.Nodes.FirstOrDefault(c => Export.Text(c.Nodes["type"]) == "20");
        if (atom?.Nodes["layer"] == null || box == null)
        {
            Console.WriteLine($"skill {id} has no atom art or search box");
            return false;
        }
        foreach (var (path, key, into) in new[] { ("parentAtom", "ball", data.BallFrames), ("endEff", "special", data.SpecialFrames) })
        {
            if (!Export.SaveLinkedList(ctx, atom.Nodes["layer"]!.Nodes[path]!, id, key, data)) return false;
            into.AddRange(data.Art[key].Frames);
        }
        data.Vectors["atomLt"] = Vec(box, "lt");
        data.Vectors["atomRb"] = Vec(box, "rb");
        return true;
    }

    private static int[] Vec(Wz_Node box, string name)
    {
        var v = (Wz_Vector)box.Nodes[name]!.Value;
        return new[] { v.X, v.Y };
    }
}
