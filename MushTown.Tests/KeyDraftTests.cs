using MushTown.Shared;

namespace MushTown.Tests;

// S5 (T-20261129214158): the binding rules of the key window, now in Shared (KeyDraft): one key holds one target, a combo is two
// keys, a drop on the pool unbinds. They are tested here without a window.
[TestClass]
public class KeyDraftTests
{
    private static readonly HotkeyAction[] Pool = { HotkeyAction.Inventory, HotkeyAction.Stat, HotkeyAction.Attack, HotkeyAction.Jump };

    private static KeyDraft Draft(params (HotkeyAction Action, string Keys)[] bound)
    {
        var preset = bound.ToDictionary(b => b.Action, b => b.Keys);
        var draft = new KeyDraft();
        draft.Load(Pool, preset, new(), new(), new(), new());
        return draft;
    }

    [TestMethod]
    public void Load_FillsEveryPoolActionAndBlanksTheUnbound()
    {
        var draft = Draft((HotkeyAction.Inventory, "I"));
        Assert.AreEqual(Pool.Length, draft.Actions.Count);
        Assert.AreEqual("I", draft.Actions[HotkeyAction.Inventory]);
        Assert.AreEqual("", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Load_SkipsAPresetActionOutsideThePool()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new() { [HotkeyAction.Settings] = "F" }, new(), new(), new(), new());
        Assert.IsFalse(draft.Actions.ContainsKey(HotkeyAction.Settings));
    }

    [TestMethod]
    public void Drop_AnActionOnAFreeKey_BindsIt()
    {
        var draft = Draft();
        Assert.IsTrue(draft.Drop("B", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("B", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_AnActionOnTheKeyItAlreadyHas_ChangesNothing()
    {
        var draft = Draft((HotkeyAction.Stat, "S"));
        Assert.IsFalse(draft.Drop("S", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("S", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_AKeyAnotherActionHolds_TakesItAway()
    {
        var draft = Draft((HotkeyAction.Inventory, "I"), (HotkeyAction.Stat, "S"));
        Assert.IsTrue(draft.Drop("I", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("I", draft.Actions[HotkeyAction.Stat]);
        Assert.AreEqual("", draft.Actions[HotkeyAction.Inventory]);
    }

    [TestMethod]
    public void Drop_AKeyThatIsOnePartOfACombo_LeavesTheOtherPart()
    {
        var draft = Draft((HotkeyAction.Attack, "LeftControl+RightControl"));
        Assert.IsTrue(draft.Drop("LeftControl", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("LeftControl", draft.Actions[HotkeyAction.Stat]);
        Assert.AreEqual("RightControl", draft.Actions[HotkeyAction.Attack]);
    }

    [TestMethod]
    public void Drop_AnActionOnOnePartOfItsOwnCombo_ChangesNothing()
    {
        var draft = Draft((HotkeyAction.Attack, "LeftControl+RightControl"));
        Assert.IsFalse(draft.Drop("RightControl", BindTarget.Ui(HotkeyAction.Attack), combo: false));
        Assert.AreEqual("LeftControl+RightControl", draft.Actions[HotkeyAction.Attack]);
    }

    [TestMethod]
    public void Drop_AnActionOnAnotherKeyWithoutComboMode_ReplacesTheComboWhole()
    {
        var draft = Draft((HotkeyAction.Attack, "LeftControl+RightControl"));
        Assert.IsTrue(draft.Drop("X", BindTarget.Ui(HotkeyAction.Attack), combo: false));
        Assert.AreEqual("X", draft.Actions[HotkeyAction.Attack]);
    }

    [TestMethod]
    public void Drop_OnThePool_UnbindsTheActionCombo()
    {
        var draft = Draft((HotkeyAction.Attack, "LeftControl+RightControl"));
        Assert.IsTrue(draft.Drop("", BindTarget.Ui(HotkeyAction.Attack), combo: true)); // combo mode or not
        Assert.AreEqual("", draft.Actions[HotkeyAction.Attack]);
        Assert.IsFalse(draft.Drop("", BindTarget.Ui(HotkeyAction.Attack), combo: false)); // already free
    }

    [TestMethod]
    public void Combo_AnActionWithNoKeyJustTakesTheKey()
    {
        var draft = Draft();
        Assert.IsTrue(draft.Drop("I", BindTarget.Ui(HotkeyAction.Inventory), combo: true));
        Assert.AreEqual("I", draft.Actions[HotkeyAction.Inventory]);
    }

    [TestMethod]
    public void Combo_AnActionWithOneKeyGetsASecondOne()
    {
        var draft = Draft((HotkeyAction.Inventory, "I"));
        Assert.IsTrue(draft.Drop("K", BindTarget.Ui(HotkeyAction.Inventory), combo: true));
        Assert.AreEqual("I+K", draft.Actions[HotkeyAction.Inventory]);
        CollectionAssert.AreEqual(new[] { "I", "K" }, draft.Keys(HotkeyAction.Inventory));
    }

    [TestMethod]
    public void Combo_AThirdKeyReplacesTheSecond()
    {
        var draft = Draft((HotkeyAction.Inventory, "I+K"));
        Assert.IsTrue(draft.Drop("O", BindTarget.Ui(HotkeyAction.Inventory), combo: true));
        Assert.AreEqual("I+O", draft.Actions[HotkeyAction.Inventory]);
    }

    [TestMethod]
    public void Combo_ADropOnAKeyThatIsAlreadyAPart_ChangesNothing()
    {
        var draft = Draft((HotkeyAction.Inventory, "I+K"));
        Assert.IsFalse(draft.Drop("K", BindTarget.Ui(HotkeyAction.Inventory), combo: true));
        Assert.AreEqual("I+K", draft.Actions[HotkeyAction.Inventory]);
    }

    [TestMethod]
    public void Combo_TheSecondKeyIsTakenFromTheActionThatHeldIt()
    {
        var draft = Draft((HotkeyAction.Inventory, "I"), (HotkeyAction.Stat, "S+K"));
        Assert.IsTrue(draft.Drop("K", BindTarget.Ui(HotkeyAction.Inventory), combo: true));
        Assert.AreEqual("I+K", draft.Actions[HotkeyAction.Inventory]);
        Assert.AreEqual("S", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_ASkillOnAFreeKey_BindsItAndKeepsOtherTargets()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new() { [2101004] = "" }, new(), new(), new());
        Assert.IsTrue(draft.Drop("D", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.IsTrue(draft.Drop("F", new BindTarget(BindKind.Skill, 2101004), combo: false));
        Assert.AreEqual("F", draft.Skills[2101004]);
        Assert.AreEqual("D", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_ASkillOnAKeyAnActionHolds_TakesTheKeyFromTheAction()
    {
        var draft = Draft((HotkeyAction.Stat, "S"));
        Assert.IsTrue(draft.Drop("S", new BindTarget(BindKind.Skill, 2101004), combo: true)); // a skill never takes a combo
        Assert.AreEqual("", draft.Actions[HotkeyAction.Stat]);
        Assert.AreEqual("S", draft.Skills[2101004]);
    }

    [TestMethod]
    public void Drop_AnActionOnAKeyASkillHolds_TakesTheKeyFromTheSkill()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new() { [2101004] = "F" }, new(), new(), new());
        Assert.IsTrue(draft.Drop("F", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("", draft.Skills[2101004]);
        Assert.AreEqual("F", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_AnItemAndAMacro_GoToTheirOwnTables()
    {
        var draft = Draft();
        Assert.IsTrue(draft.Drop("X", new BindTarget(BindKind.Item, 2000000), combo: false));
        Assert.IsTrue(draft.Drop("C", new BindTarget(BindKind.Macro, 2), combo: false));
        Assert.AreEqual("X", draft.Items[2000000]);
        Assert.AreEqual("C", draft.Macros[2]);
        Assert.AreEqual(0, draft.Skills.Count);
    }

    [TestMethod]
    public void Drop_ATargetOnTheKeyItAlreadyHas_ChangesNothing()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new() { [2101004] = "F+G" }, new(), new(), new());
        Assert.IsFalse(draft.Drop("G", new BindTarget(BindKind.Skill, 2101004), combo: false)); // a combo keeps both parts
        Assert.AreEqual("F+G", draft.Skills[2101004]);
    }

    [TestMethod]
    public void Drop_ATargetOnThePool_LosesItsKeyOnlyWhenItHadOne()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new() { [2101004] = "F+G" }, new(), new(), new());
        var skill = new BindTarget(BindKind.Skill, 2101004);
        Assert.IsTrue(draft.Drop("", skill, combo: false));
        Assert.AreEqual("", draft.Skills[2101004]);
        Assert.IsFalse(draft.Drop("", skill, combo: false));
        Assert.IsFalse(draft.Drop("", new BindTarget(BindKind.Item, 5), combo: false)); // an item the draft does not know: nothing to lose
        Assert.IsFalse(draft.Items.ContainsKey(5));
    }

    [TestMethod]
    public void On_ReadsTheLastRebuild()
    {
        var draft = Draft((HotkeyAction.Stat, "S"));
        draft.Skills[2101004] = "F+G";
        Assert.IsNull(draft.On("S")); // the lookup is built by Rebuild, not live
        draft.Rebuild();
        Assert.AreEqual(BindTarget.Ui(HotkeyAction.Stat), draft.On("S"));
        Assert.AreEqual(new BindTarget(BindKind.Skill, 2101004), draft.On("F"));
        Assert.AreEqual(new BindTarget(BindKind.Skill, 2101004), draft.On("G")); // either key of a combo
        Assert.IsNull(draft.On("Z"));
        draft.Drop("S", new BindTarget(BindKind.Macro, 1), combo: false);
        draft.Rebuild();
        Assert.AreEqual(new BindTarget(BindKind.Macro, 1), draft.On("S"));
    }

    [TestMethod]
    public void Drop_AnActionOnAKeyAnItemHolds_TakesTheKeyFromTheItem()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new(), new() { [2000000] = "X" }, new(), new());
        Assert.IsTrue(draft.Drop("X", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("", draft.Items[2000000]);
        Assert.AreEqual("X", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void Drop_AnActionOnAKeyAMacroHolds_TakesTheKeyFromTheMacro()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new(), new(), new() { [2] = "C+V" }, new());
        Assert.IsTrue(draft.Drop("C", BindTarget.Ui(HotkeyAction.Stat), combo: false));
        Assert.AreEqual("V", draft.Macros[2]); // a combo loses only the dropped part
        Assert.AreEqual("C", draft.Actions[HotkeyAction.Stat]);
    }

    [TestMethod]
    public void On_TwoTargetsOnOneKey_TheFirstInRebuildOrderWins()
    {
        // A saved table never has this, but the lookup must still answer the same way every time: TryAdd keeps the first.
        // The order is the actions, then the skills, then the items, then the macros.
        var draft = new KeyDraft();
        draft.Load(Pool, new(), new() { [1] = "F" }, new() { [5] = "F" }, new() { [2] = "F" }, new());
        draft.Rebuild();
        Assert.AreEqual(new BindTarget(BindKind.Skill, 1), draft.On("F"));
        draft.Skills.Clear();
        draft.Rebuild();
        Assert.AreEqual(new BindTarget(BindKind.Item, 5), draft.On("F"));
        draft.Items.Clear();
        draft.Rebuild();
        Assert.AreEqual(new BindTarget(BindKind.Macro, 2), draft.On("F"));
        draft.Actions[HotkeyAction.Stat] = "F";
        draft.Macros[2] = "F";
        draft.Rebuild();
        Assert.AreEqual(BindTarget.Ui(HotkeyAction.Stat), draft.On("F")); // an action beats a skill, an item and a macro
    }

    [TestMethod]
    public void ResetActions_RestoresThePoolAndBlanksTheTargets()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new() { [HotkeyAction.Stat] = "B" }, new() { [2101004] = "F" }, new() { [5] = "X" }, new() { [2] = "C" }, new() { "Q" });
        draft.ResetActions(Pool, new() { [HotkeyAction.Inventory] = "I" });
        Assert.AreEqual("I", draft.Actions[HotkeyAction.Inventory]);
        Assert.AreEqual("", draft.Actions[HotkeyAction.Stat]);
        Assert.AreEqual("", draft.Skills[2101004]); // blanked, not dropped: Save writes the blank out
        Assert.AreEqual("", draft.Items[5]);
        Assert.AreEqual("", draft.Macros[2]);
        CollectionAssert.AreEqual(new[] { "Q" }, draft.Quick); // the strip keys are the window's to reset
    }

    [TestMethod]
    public void Clear_DropsTheBindingsButKeepsTheStripKeys()
    {
        var draft = new KeyDraft();
        draft.Load(Pool, new() { [HotkeyAction.Stat] = "S" }, new() { [1] = "F" }, new() { [2] = "G" }, new() { [3] = "H" }, new() { "Q", "W" });
        draft.Clear();
        Assert.AreEqual(0, draft.Actions.Count + draft.Skills.Count + draft.Items.Count + draft.Macros.Count);
        CollectionAssert.AreEqual(new[] { "Q", "W" }, draft.Quick);
    }

    [TestMethod]
    public void Parts_And_HasPart()
    {
        CollectionAssert.AreEqual(new[] { "I", "K" }, KeyDraft.Parts("I+K"));
        Assert.AreEqual(0, KeyDraft.Parts("").Length);
        Assert.IsTrue(KeyDraft.HasPart("LeftControl+RightControl", "RightControl"));
        Assert.IsFalse(KeyDraft.HasPart("", "I"));
    }
}
