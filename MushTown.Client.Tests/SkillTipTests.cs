using MushTown.Client;

namespace MushTown.Client.Tests;

// The skill tooltip (SkillTip.Measure): its box must fit the screen height whatever the text is. Poison Chain's text (T-20261201161936) made the box 993 px tall at the base width 270 on a 768 px
// screen, and the hover crashed the game (TipAnchor.At clamps the box into the screen). No graphics device is needed: the wrap only measures with GDI+, so the UiText has no device.
[TestClass]
public class SkillTipTests
{
    private static readonly Func<string, int, int> Defaults = (_, def) => def;

    private static readonly string[] ChainDesc =
    {
        "Unleash a fatal poison on a chain of enemies. Poisoned enemies periodically release clouds of additional poison, damaging both themselves and other nearby enemies. Even if they survive the initial explosion, the poison effect stacks, raising the power of further explosions. If an enemy dies or disappears before an explosion, the poison spreads to nearby enemies immediately. If there are no enemies, the effect remains as a crystal for a certain amount of time, ready to spread to nearby enemies and then disappear. Once a certain number of explosions has occurred, the poison will wear off from every enemy simultaneously. Doesn't activate Elemental Drain, and poison is unaffected by attack reflection.",
    };

    private static readonly string[] ChainEffect =
    {
        "MP Cost: 1000, Enemies Hit: 2, Damage: 550%, Number of Attacks: 4, Poison Duration: 20 sec. Explosions from poisoned enemies attack 5 times with 330% damage periodically, and spread to 3 enemies nearby that aren't poisoned.",
        "If there are no enemies nearby, this skill creates a poison crystal for 5 sec. The poison crystal either spreads to 1 enemy nearby and disappears or naturally disappears, without spreading, when the duration ends.",
        "Poison accumulates up to 5 times. Explosion damage increases 60% points each in proportion to the accumulated poison.",
        "Explosions can occur up to 9 times on 1 enemy and up to 17 times on all enemies in total.",
        "If the skill ended because the available explosions were used up, all poison is removed, followed by an additional explosion.",
        "Cooldown: 25 sec.",
    };

    private static SkillView View(string[] desc, string[] effect) => new("Poison Chain", "icon", 30, 30, desc, effect, 400021101, false);

    // The long text widens the box until it fits the screen height; the lines are the ones of that width (more beside the icon than a narrow box would need under it).
    [TestMethod]
    public void LongText_WidensTheBox_UntilItFitsTheScreen()
    {
        using var ui = new UiText(null!, "no-fonts");
        var box = SkillTip.Measure(ui, View(ChainDesc, ChainEffect), 66, 66, Defaults);
        Assert.IsTrue(box.H <= MushTownGame.GameHeight, $"height {box.H}");
        Assert.IsTrue(box.W > 270, $"width {box.W}: at 270 the box is taller than the screen");
        Assert.IsTrue(box.W <= MushTownGame.GameWidth);
    }

    // A short text keeps the base width.
    [TestMethod]
    public void ShortText_KeepsTheBaseWidth()
    {
        using var ui = new UiText(null!, "no-fonts");
        var box = SkillTip.Measure(ui, View(new[] { "A short text." }, new[] { "MP Cost: 10." }), 66, 66, Defaults);
        Assert.AreEqual(360, box.W);
        Assert.IsTrue(box.H < MushTownGame.GameHeight);
    }

    // A boost skill's tip (the reference picture): the orange milestone rows follow the description after one empty row, so the box is taller by (1 + rows) lines than the same view without them.
    [TestMethod]
    public void Milestones_AddAnEmptyRowAndTheirOwnRows_BelowTheDescription()
    {
        using var ui = new UiText(null!, "no-fonts");
        var plain = new SkillView("Flame Orb Boost", "icon", 60, 60, new[] { "Enhances Flame Orb." }, new[] { "Flame Orb Final Damage: +300%" }, 400004177, true);
        var withRows = plain with { Milestones = new[] { "Lv. 20 - Max Targets: +1", "Lv. 40 - Ignore Defense: +20%" } };
        var a = SkillTip.Measure(ui, plain, 66, 66, Defaults);
        var b = SkillTip.Measure(ui, withRows, 66, 66, Defaults);
        Assert.AreEqual(0, a.Milestones.Count);
        CollectionAssert.AreEqual(withRows.Milestones.ToList(), b.Milestones);
        Assert.AreEqual(a.W, b.W);
        Assert.IsTrue(b.LineY >= a.LineY && b.H >= a.H, "the box does not shrink");
        var tall = SkillTip.Measure(ui, plain with { Desc = new[] { "x", "x", "x" } }, 40, 40, Defaults); // a short icon frame and three description lines: the text decides the height of the top part
        var tallRows = SkillTip.Measure(ui, withRows with { Desc = new[] { "x", "x", "x" } }, 40, 40, Defaults);
        Assert.AreEqual(16 * (1 + 2), tallRows.LineY - tall.LineY, "an empty row and two rows");
    }

    // A text that is too tall at every width does not measure for ever: the width stops at tipMaxW and the box is taller than the screen (it scrolls).
    [TestMethod]
    public void HugeText_StopsAtTheMaxWidth()
    {
        using var ui = new UiText(null!, "no-fonts");
        var huge = Enumerable.Repeat(ChainDesc[0], 8).ToArray();
        var box = SkillTip.Measure(ui, View(huge, huge), 66, 66, Defaults);
        Assert.AreEqual(900, box.W);
        Assert.IsTrue(box.H > MushTownGame.GameHeight);
        var narrow = SkillTip.Measure(ui, View(huge, huge), 66, 66, (key, def) => key == "tipMaxW" ? 500 : def);
        Assert.AreEqual(500, narrow.W, "the limit comes from the layout key");
    }
}
