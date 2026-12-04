using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// One key press, many frames (T-20261201161943): the keys of a skill are polled every frame and a skill fires on a held key (FireFrames: 0), so a key that a press turns over (Mana Overload's switch, Ethereal Form's return)
// must fire only on the frame it goes down. The loop below is the game's: Poll, then InputController.SkillCasts with the predicate the game gives (WzSkillData.TurnedOverByPress), then the same Fighter call as the cast.
[TestClass]
public class KeyCastTests
{
    private const int Overload = WzSkillData.ManaOverload;
    private const int Ethereal = WzSkillData.EtherealForm;

    private static WzSkillData OverloadData()
    {
        var data = new WzSkillData { SkillId = Overload, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true };
        data.Common["cooltime"] = SkillFormula.Levels("60-x", 30);
        data.Common["x"] = SkillFormula.Levels("2", 30);
        return data;
    }

    private static WzSkillData EtherealData()
    {
        var data = new WzSkillData { SkillId = Ethereal, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true, NotIncBuffDuration = true };
        data.Common["hpCon"] = SkillFormula.Levels("1000", 30);
        data.Common["time"] = SkillFormula.Levels("3", 30);
        data.Common["cooltime"] = SkillFormula.Levels("75-d(x/2)", 30);
        return data;
    }

    // The keyboard of each frame (true = the key is down), the casts the game would make, and what the Fighter does with them. Returns how many casts each frame made.
    private static int[] Frames(string keyId, int skill, WzSkillData wz, Fighter fighter, CharaSlot chara, params bool[] down)
    {
        var input = new InputController();
        input.Install(new Dictionary<string, string> { [keyId] = $"Skill:{skill}" });
        var key = Enum.Parse<Keys>(keyId);
        var made = new List<int>();
        foreach (bool isDown in down)
        {
            input.Poll(isDown ? new KeyboardState(key) : new KeyboardState(), default, false, false, 0);
            int n = 0;
            if (input.SkillCasts(id => id == wz.SkillId && wz.TurnedOverByPress) is { } casts)
                foreach (var cast in casts)
                {
                    n++;
                    if (wz.Traits.HasFlag(SkillTraits.Toggle)) fighter.Toggle(chara, wz, 30);
                    else fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30);
                }
            made.Add(n);
            fighter.Tick(16f);
        }
        return made.ToArray();
    }

    // One press that lasts three frames: Ethereal Form is cast on the first and stays on (the held frames after it are not a second press, which would bring him back at once).
    [TestMethod]
    public void EtherealForm_OnePressHeldForSeveralFrames_CastsOnce_AndStaysOn()
    {
        var fighter = new Fighter();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        CollectionAssert.AreEqual(new[] { 1, 0, 0, 0 }, Frames("D1", Ethereal, EtherealData(), fighter, chara, true, true, true, false));
        Assert.IsTrue(fighter.Invincible, "the buff is on after the key is up");
        Assert.AreEqual(4000, chara.Hp, "paid once");
    }

    // A tap of one frame (down, then up) is one cast too.
    [TestMethod]
    public void EtherealForm_AOneFrameTap_CastsOnce_AndStaysOn()
    {
        var fighter = new Fighter();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        CollectionAssert.AreEqual(new[] { 1, 0, 0 }, Frames("D1", Ethereal, EtherealData(), fighter, chara, true, false, false));
        Assert.IsTrue(fighter.Invincible);
    }

    // The return still works: a second press, after the key was up, while the buff runs, ends it (free); a long hold of that second press does not cast again.
    [TestMethod]
    public void EtherealForm_ASecondPress_ReturnsOnce_AHeldKeyDoesNotCastAgain()
    {
        var fighter = new Fighter();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var wz = EtherealData();
        CollectionAssert.AreEqual(new[] { 1, 0, 0 }, Frames("D1", Ethereal, wz, fighter, chara, true, true, false));
        Assert.IsTrue(fighter.Invincible);
        CollectionAssert.AreEqual(new[] { 1, 0, 0 }, Frames("D1", Ethereal, wz, fighter, chara, true, true, true));
        Assert.IsFalse(fighter.Invincible, "the second press brought him back");
        Assert.AreEqual(4000, chara.Hp, "the return is free");
    }

    // Mana Overload: one press turns it on once, whatever the length of the press (not on and off again), and the next press turns it off.
    [TestMethod]
    public void ManaOverload_OnePress_SwitchesOnce_ForAnyLengthOfPress()
    {
        var wz = OverloadData();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var fighter = new Fighter();
        CollectionAssert.AreEqual(new[] { 1, 0, 0, 0 }, Frames("D2", Overload, wz, fighter, chara, true, true, true, false));
        Assert.IsTrue(fighter.Toggles.ContainsKey(Overload), "on after a held press");
        CollectionAssert.AreEqual(new[] { 1, 0 }, Frames("D2", Overload, wz, fighter, chara, true, false));
        Assert.IsFalse(fighter.Toggles.ContainsKey(Overload), "the next press turns it off");
    }

    // A damage skill is not turned over by a press: a held key repeats its cast every frame (the old rule, unchanged), and so does a timed buff that does not end by its key (Epic Adventure: the cooldown holds it).
    [TestMethod]
    public void PlainSkills_AHeldKeyStillRepeats()
    {
        var input = new InputController();
        input.Install(new Dictionary<string, string> { ["D3"] = $"Skill:{WzSkillData.Explosion}", ["D4"] = $"Skill:{WzSkillData.EpicAdventure}" });
        for (int frame = 0; frame < 3; frame++)
        {
            input.Poll(new KeyboardState(Keys.D3, Keys.D4), default, false, false, 0);
            var casts = input.SkillCasts(id => new WzSkillData { SkillId = id }.TurnedOverByPress)!;
            CollectionAssert.AreEqual(new[] { WzSkillData.Explosion, WzSkillData.EpicAdventure }, casts.Select(c => c.Target.Id).ToArray(), $"frame {frame}: in ascending id order");
        }
    }

    // The traits say which skills a press turns over: the toggles and Ethereal Form, no other skill of the page.
    [TestMethod]
    public void TurnedOverByPress_IsTheToggles_AndEtherealForm()
    {
        var ids = new[] { WzSkillData.ManaOverload, WzSkillData.EtherealForm, WzSkillData.InfernoAura, WzSkillData.EpicAdventure, WzSkillData.Explosion, WzSkillData.ElementalAdaptation, WzSkillData.DotPunisher };
        CollectionAssert.AreEqual(new[] { WzSkillData.ManaOverload, WzSkillData.EtherealForm, WzSkillData.InfernoAura },
            ids.Where(id => new WzSkillData { SkillId = id }.TurnedOverByPress).ToArray());
    }

    // A macro key held for several frames (T-20261201161943): the macro runs and its skills cast at once, so the next held frame would start it again. With Ethereal Form or a toggle in it the run must start on the press only, the loop
    // below is UpdateMacro's: Poll, InputController.MacroStarts with its predicate (a skill of the macro that TurnedOverByPress), MacroRun.Start and Step with the same Fighter calls as the cast.
    private static (int Starts, Fighter Fighter, CharaSlot Chara) HeldMacro(int skill, WzSkillData wz, int heldFrames)
    {
        var input = new InputController();
        input.Install(new Dictionary<string, string> { ["D5"] = "Macro:0" });
        var macros = new List<List<int>> { new() { skill, 0, 0 } };
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var fighter = new Fighter();
        var run = new MacroRun();
        int starts = 0;
        for (int frame = 0; frame < heldFrames + 1; frame++)
        {
            input.Poll(frame < heldFrames ? new KeyboardState(Keys.D5) : new KeyboardState(), default, false, false, 0);
            if (input.MacroStarts(macro => macros[macro].Any(id => new WzSkillData { SkillId = id }.TurnedOverByPress)) is { } fired)
                foreach (var action in fired)
                {
                    starts++;
                    run.Start(macros[action.Target.Id]);
                }
            run.Step(() => false, id =>
            {
                if (wz.Traits.HasFlag(SkillTraits.Toggle)) fighter.Toggle(chara, wz, 30);
                else fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30);
            });
            fighter.Tick(16f);
        }
        return (starts, fighter, chara);
    }

    [TestMethod]
    public void Macro_WithEtherealForm_HeldForThreeFrames_StartsOnce_AndEtherealStaysOn()
    {
        var (starts, fighter, chara) = HeldMacro(Ethereal, EtherealData(), 3);
        Assert.AreEqual(1, starts);
        Assert.IsTrue(fighter.Invincible);
        Assert.AreEqual(4000, chara.Hp, "paid once");
    }

    [TestMethod]
    public void Macro_WithManaOverload_HeldForThreeFrames_SwitchesOnce()
    {
        var (starts, fighter, _) = HeldMacro(Overload, OverloadData(), 3);
        Assert.AreEqual(1, starts);
        Assert.IsTrue(fighter.Toggles.ContainsKey(Overload), "on, not on and off again");
    }

    // A macro with no such skill still repeats while the key is held (the old rule, unchanged): one start each held frame.
    [TestMethod]
    public void Macro_WithAPlainSkill_HeldKey_StillStartsEveryFrame()
    {
        var plain = new WzSkillData { SkillId = WzSkillData.EpicAdventure, MaxLevel = 30, Kind = WzSkillData.KindBuff };
        plain.Common["time"] = SkillFormula.Levels("60", 30);
        var (starts, _, _) = HeldMacro(WzSkillData.EpicAdventure, plain, 3);
        Assert.AreEqual(3, starts);
    }

    // The limits of Ethereal Form: not enough HP and the cooldown refuse the cast, and the return (the same key again) is free.
    [TestMethod]
    public void EtherealForm_HpAndCooldownRefuseTheCast_AndTheReturnIsFree()
    {
        var wz = EtherealData();
        var fighter = new Fighter();
        var poor = new CharaSlot { Level = 200, Hp = 1000, Mp = 700 };
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), poor, wz, 30), "HP not above hpCon");
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30), "the return");
        Assert.AreEqual(4000, chara.Hp, "the return is free");
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30), "cooling down");
    }
}
