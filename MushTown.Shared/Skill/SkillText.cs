using System.Globalization;

namespace MushTown.Shared;

// The tooltip text of a skill: the String.wz text with its #names replaced by numbers. The exporter fills the max-level text with it, and the client fills the text of a V skill at
// the level of its node (EffectAt: the skill window tooltip and the V Matrix node tip both read it, so the two never differ).
public static class SkillText
{
    // The WZ text has the two characters backslash-n as a line break. Each #name is the number that `number` gives for that name: a name with no number fails
    // loud (the text must never show a raw mark). #c opens a colour span and a bare # closes it: both marks are dropped, the text and the numbers
    // inside the span stay (a name is tried first: #cooltime is a number).
    public static string Fill(string text, Func<string, double?> number)
    {
        text = text.Replace(@"\r\n", "\n").Replace(@"\n", "\n");
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '#') { sb.Append(text[i]); continue; }
            int end = i + 1;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
            string name = text[(i + 1)..end];
            if (number(name) is { } value)
            {
                sb.Append(value.ToString("0.##", CultureInfo.InvariantCulture));
                i = end - 1;
            }
            else if (name.Length > 0 && name[0] == 'c') // the colour start mark "#c": drop it, keep the text and any numbers after it
            {
                i += 1;
            }
            else if (name.Length == 0) // the colour close mark "#": drop it
            {
            }
            else throw new InvalidDataException($"skill text has no number for #{name}: {text}");
        }
        return sb.ToString();
    }

    public static List<string> Lines(string text) =>
        text.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();

    // The WZ text lines about a feature the game does not have (Mana Overload: "Right-click to lock activation effect."): the exporter drops them from the Desc, the way it drops the switch line of a passive.
    private static readonly string[] NotInGame = { "Right-click to lock activation effect" };

    public static List<string> WithoutNotInGame(List<string> lines) => lines.Where(l => !NotInGame.Any(l.StartsWith)).ToList();

    // The effect lines of a V skill at a level of its node: the numbers of that level. Level 0 (a node nobody raised) has no effect.
    public static List<string> EffectAt(WzSkillData wz, int level) =>
        level == 0 ? new List<string>() : Lines(Fill(wz.EffectTemplate, name => wz.Common.TryGetValue(name, out var values) ? values[level - 1] : null));
}
