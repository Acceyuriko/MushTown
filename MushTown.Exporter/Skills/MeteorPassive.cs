using System.Globalization;
using System.Text.RegularExpressions;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter.Skills;

// Meteor Shower's passive: its own String h is a copy of an active's, and its falls link into the active's tile pictures (see MushTown.Shared/Skills/FirePoison/MeteorPassive.cs).
[ExportSkill(WzSkillData.MeteorPassive)]
internal sealed class MeteorPassive : SkillExporter
{
    // The passive line of Meteor Shower's String h (212.img 2121007), with the names of this node's numbers: what the passive's own entry says.
    public override string? EffectText => "#c[Final Attack Skill]# Your attack skills have a #prop% chance to drop a meteorite, dealing #damage% damage.";

    // The six falls hit/0..5 as Art["drop<i>"]. Every frame follows its _outlink into the active's tile pictures (2121007/tile<a>/<b>.png, saved before: the active is exported
    // first), so no png is written here; the delay from the start of a fall to its damage (WZ delayShowDamage) goes to Info["delayShowDamage<i>"].
    public override bool ExportExtra(ExportContext ctx, WzSkillData data)
    {
        int id = data.SkillId;
        var hit = Export.WzSkillNode(ctx.BaseRoot, id).Nodes["hit"];
        for (int i = 0; i < WzSkillData.MeteorDrops; i++)
        {
            if (hit?.Nodes[i.ToString(CultureInfo.InvariantCulture)] is not { } list || list.Nodes["delayShowDamage"] == null)
            {
                Console.WriteLine($"skill {id} has no hit/{i} or its delayShowDamage");
                return false;
            }
            var art = Export.ReadWzArt(list);
            foreach (Wz_Node f in list.Nodes.Where(f => int.TryParse(f.Text, out _) && f.Nodes["origin"] != null).OrderBy(f => int.Parse(f.Text, CultureInfo.InvariantCulture)))
            {
                var link = Regex.Match(Export.Text(f.Nodes["_outlink"]), @"/skill/2121007/tile/(\d+)/(\d+)$");
                string path = $"skill/wz/{WzSkillData.MeteorShower}/tile{link.Groups[1].Value}/{link.Groups[2].Value}.png";
                if (!link.Success || !File.Exists(Path.Combine(ctx.OutDir, path)))
                {
                    Console.WriteLine($"skill {id} hit/{i} frame {f.Text}: no active tile picture ({path})");
                    return false;
                }
                art.Frames.Add(path);
            }
            data.Art[$"drop{i}"] = art;
            data.Info[$"delayShowDamage{i}"] = Export.Text(list.Nodes["delayShowDamage"]);
        }
        return true;
    }
}
