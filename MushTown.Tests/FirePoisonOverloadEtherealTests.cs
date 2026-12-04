using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Mana Overload and Ethereal Form (T-20261201161943, A5): the two V skills every mage has. Mana Overload is a toggle that gives final damage to the skills that WZ skillList names it for and costs MP for each cast of them;
// Ethereal Form is a 3 s invincible timed buff that costs HP. Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Overload = WzSkillData.ManaOverload;
    private const int Ethereal = WzSkillData.EtherealForm;

    // Mana Overload as 40002.img writes it: x 2 (the percent of the max MP of a cast), t 0.1, z 5+d(x/10) (the final damage %), cooltime 60-x, 30 levels, a toggle with no mpCon and no subTime.
    private static WzSkillData OverloadData()
    {
        var data = new WzSkillData { SkillId = Overload, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true };
        data.Common["x"] = SkillFormula.Levels("2", 30);
        data.Common["t"] = SkillFormula.Levels("0.1", 30);
        data.Common["z"] = SkillFormula.Levels("5+d(x/10)", 30);
        data.Common["cooltime"] = SkillFormula.Levels("60-x", 30);
        data.EffectTemplate = @"Consumes #x% Max MP to increase the Final Damage of all your skills (excluding some skills) by #z%. \nConsumes #t% Max HP for jobs without MP. \nCan be toggled#c on/off#. \nCooldown: #cooltime sec";
        return data;
    }

    // Ethereal Form as 40002.img writes it: hpCon 1000, time 3, cooltime 75-d(x/2), 30 levels, WZ notIncBuffDuration.
    private static WzSkillData EtherealData()
    {
        var data = new WzSkillData { SkillId = Ethereal, MaxLevel = 30, Kind = WzSkillData.KindBuff, VSkill = true, NotIncBuffDuration = true };
        data.Common["hpCon"] = SkillFormula.Levels("1000", 30);
        data.Common["time"] = SkillFormula.Levels("3", 30);
        data.Common["cooltime"] = SkillFormula.Levels("75-d(x/2)", 30);
        data.Common["s"] = SkillFormula.Levels("16769792", 30);
        return data;
    }

    private static Build Overloaded(int level, bool on = true) => Mage.WithPassive(WzSkillData.LevelKey(Overload), level).WithPassive(WzSkillData.OnKey(Overload), on ? 1 : 0);

    // The numbers of the WZ: z is 5 at levels 1 to 9, one more for every ten levels (8 at level 30); the cost is x = 2 at every level; the cooldown is 60 - level seconds.
    [TestMethod]
    public void ManaOverload_NumbersFollowTheWz()
    {
        var wz = OverloadData();
        CollectionAssert.AreEqual(new[] { 5.0, 5, 6, 7, 7, 8 }, new[] { 1, 9, 10, 20, 29, 30 }.Select(level => wz.Value("z", level)).ToArray());
        Assert.IsTrue(Enumerable.Range(1, 30).All(level => wz.Value("x", level) == 2));
        Assert.AreEqual(59000f, SkillCost.CooldownMs(wz, 1));
        Assert.AreEqual(30000f, SkillCost.CooldownMs(wz, 30));
        var tip = SkillText.EffectAt(wz, 10);
        Assert.AreEqual("Consumes 2% Max MP to increase the Final Damage of all your skills (excluding some skills) by 6%.", tip[0]);
        Assert.AreEqual("Cooldown: 50 sec", tip[^1]);
        Assert.AreEqual(2, SkillRegistry.Default.Find(Overload)!.ListedCastMpPct(wz, 30));
    }

    // The toggle: the key turns it on only when the skill has a level and the cooldown is over, and then starts the cooldown (60-x s); it pays no MP (WZ has no mpCon), and it pulses and pays nothing as time goes. Turning it off is always allowed,
    // whatever the cooldown; turning it on again waits for the cooldown.
    [TestMethod]
    public void ManaOverload_Toggle_OnNeedsLevelAndCooldown_OffAlways_PaysNothing()
    {
        var wz = OverloadData();
        var skills = new Dictionary<int, WzSkillData> { [Overload] = wz };
        var chara = new CharaSlot { Level = 200, Mp = 1000 };
        var fighter = new Fighter();
        Assert.IsFalse(fighter.Toggle(chara, wz, 0), "level 0 is not learned");
        Assert.IsTrue(fighter.Toggle(chara, wz, 30));
        Assert.IsTrue(fighter.Toggles.ContainsKey(Overload));
        Assert.AreEqual(1000, chara.Mp, "it costs no MP of its own");
        Assert.AreEqual(30000f, fighter.Cooldowns[Overload]);
        for (int i = 0; i < 20; i++)
        {
            fighter.Tick(1000f);
            fighter.TickToggles(1000f, chara, skills);
            Assert.AreEqual(0, fighter.PulsesDue.Count + fighter.TogglesEnded.Count);
        }
        Assert.AreEqual(1000, chara.Mp, "it pays nothing every second");
        Assert.IsTrue(fighter.Toggles.ContainsKey(Overload));
        Assert.IsTrue(fighter.Toggle(chara, wz, 30), "off: allowed while the cooldown runs");
        Assert.IsFalse(fighter.Toggles.ContainsKey(Overload));
        Assert.IsFalse(fighter.Toggle(chara, wz, 30), "on again: 10 s of the cooldown are left");
        fighter.Tick(9000f);
        Assert.IsFalse(fighter.Toggle(chara, wz, 30));
        fighter.Tick(1000f);
        Assert.IsTrue(fighter.Toggle(chara, wz, 30));
    }

    // The final damage is made at the judge from the level and the switch in the Build: z of the level while it is on; off, or at level 0, nothing (and the WZ of a skill at level 0 is not read).
    [TestMethod]
    public void ManaOverload_JudgeNumbers_FinalDamageOnlyWhileOnAndLearned()
    {
        var wz = OverloadData();
        WzSkillData Read(int id) => id == Overload ? wz : throw new InvalidOperationException($"skill {id} must not be read");
        Assert.AreEqual(8, BoostSkill.Expand(Overloaded(30), Read).Passive(SkillBoost.Node(Overload, SkillBoost.ToggleFinal)));
        Assert.AreEqual(5, BoostSkill.Expand(Overloaded(1), Read).Passive(SkillBoost.Node(Overload, SkillBoost.ToggleFinal)));
        Assert.AreEqual(Overloaded(30, on: false), BoostSkill.Expand(Overloaded(30, on: false), Read), "off: no number");
        Assert.AreEqual(Overloaded(0), BoostSkill.Expand(Overloaded(0), Read), "level 0: no number");
    }

    // A cast at the judge: a skill whose WZ skillList names Mana Overload (the 5 listed here are what a bolt, a hit with a DoT, and a skill with none stand for) has its hits multiplied by 1 + z/100 while the toggle is on and learned: the
    // same cast with the toggle off, with level 0, or of a skill that does not name it, does the same damage as without. Same dice (same seed), so the damages are comparable.
    private static long FirstHit(WzSkillData bolt, Build build, bool listed)
    {
        using var assets = new TempAssets();
        bolt.SkillList.Clear();
        if (listed) bolt.SkillList.Add(Overload);
        assets.AddWzSkill(bolt);
        assets.AddWzSkill(OverloadData());
        var world = World(assets, (50, 100));
        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), build, Bolt, 78);
        for (int ms = 0; hits.Count == 0 && ms < 2000; ms += 100) hits = world.Tick(100, new()).Strikes.Select(s => s.hit).Where(h => !h.Dot).ToList();
        return hits[0].Damage;
    }

    [TestMethod]
    public void ManaOverload_FinalDamage_OnlyForTheSkillsThatListIt_OnlyWhileOnAndLearned()
    {
        var bolt = BoltData(false, "f", mobCount: 1, segments: 1, attackDelayMs: 0);
        long plain = FirstHit(bolt, Mage, listed: true);
        Assert.AreEqual(plain * 1.08, FirstHit(bolt, Overloaded(30), listed: true), plain * 0.002, "level 30: +8% final damage");
        Assert.AreEqual(plain * 1.05, FirstHit(bolt, Overloaded(1), listed: true), plain * 0.002, "level 1: +5%");
        Assert.AreEqual(plain, FirstHit(bolt, Overloaded(30, on: false), listed: true), "off");
        Assert.AreEqual(plain, FirstHit(bolt, Overloaded(0), listed: true), "level 0");
        Assert.AreEqual(plain, FirstHit(bolt, Overloaded(30), listed: false), "a skill whose skillList does not name it");
    }

    // The final damage is a factor of its own: with a boost node's final damage (+10%) the damage is 1.10 x 1.08, not 1.18.
    [TestMethod]
    public void ManaOverload_FinalDamage_IsItsOwnFactor_BesideTheBoostNodes()
    {
        var bolt = BoltData(false, "f", mobCount: 1, segments: 1, attackDelayMs: 0);
        var node = Noded(Bolt, SkillBoost.DamRFinal, 10);
        long plain = FirstHit(bolt, Mage, listed: true);
        Assert.AreEqual(plain * 1.10, FirstHit(bolt, node, listed: true), plain * 0.002);
        Assert.AreEqual(plain * 1.10 * 1.08, FirstHit(bolt, node.WithPassive(WzSkillData.LevelKey(Overload), 30).WithPassive(WzSkillData.OnKey(Overload), 1), listed: true), plain * 0.003);
    }

    // The ticks of the DoT of a listed skill take it too (the DoT is the skill's damage), and a skill that does not list it has none on its ticks.
    [TestMethod]
    public void ManaOverload_FinalDamage_ReachesTheTicksOfTheDoT()
    {
        long Tick(Build build, bool listed)
        {
            using var assets = new TempAssets();
            var bolt = BoltData(false, "f", mobCount: 1, segments: 1, attackDelayMs: 0);
            bolt.Common["dot"] = SkillFormula.Levels("100", 20);
            bolt.Common["dotInterval"] = SkillFormula.Levels("1", 20);
            bolt.Common["dotTime"] = SkillFormula.Levels("5", 20);
            if (listed) bolt.SkillList.Add(Overload);
            assets.AddWzSkill(bolt);
            assets.AddWzSkill(OverloadData());
            var world = World(assets, (50, 100));
            world.SkillStrike(7, 0, 100, true, new Random(1), build, Bolt, 78);
            for (int ms = 0; ms < 3000; ms += 100)
                if (world.Tick(100, new()).Strikes.Select(s => s.hit).FirstOrDefault(h => h.Dot) is { } tick) return tick.Damage;
            throw new InvalidOperationException("no tick came");
        }
        long plain = Tick(Mage, listed: true);
        Assert.AreEqual(plain * 1.08, Tick(Overloaded(30), listed: true), plain * 0.002);
        Assert.AreEqual(plain, Tick(Overloaded(30), listed: false));
    }

    // A child node has no json of its own: the blast of Creeping Toxin (2111014) is a child of the totem and WZ gives it its own skillList. The blast takes the final damage by the child's list (the totem's own list is empty here),
    // under the Build of the cast of the totem; with the toggle off or a blast that does not name it, nothing.
    private static long ToxinBlastDamage(Build build, bool listed)
    {
        using var assets = new TempAssets();
        var toxin = ToxinData();
        if (listed) toxin.Children.Single().SkillList.Add(Overload);
        assets.AddWzSkill(toxin);
        assets.AddWzSkill(FireData());
        assets.AddWzSkill(OverloadData());
        var world = ToxinWorld(assets, Floor, (0, 100));
        world.SkillStrike(7, 0 - WzSkillData.ToxinFrontPx, 100, true, new MiddleRandom(), build with { CritPct = 0 }, Toxin, 200);
        world.TakeSummons();
        world.TakeZones();
        ZoneRun(world, 6500);
        var hits = world.SkillStrike(7, 0, 100, true, new MiddleRandom(), Mage with { CritPct = 0 }, Bolt, 78).Where(h => h.Skill == Toxin && !h.Dot).ToList();
        Assert.IsTrue(hits.Count > 0, "the blast hit");
        return hits.Sum(h => h.Damage);
    }

    [TestMethod]
    public void ManaOverload_FinalDamage_ReachesTheBlastOfCreepingToxin_ByTheChildsOwnSkillList()
    {
        long plain = ToxinBlastDamage(Mage, listed: true);
        Assert.AreEqual(plain * 1.08, ToxinBlastDamage(Overloaded(30), listed: true), plain * 0.003, "level 30: +8% on the blast");
        Assert.AreEqual(plain, ToxinBlastDamage(Overloaded(30, on: false), listed: true), "off");
        Assert.AreEqual(plain, ToxinBlastDamage(Overloaded(30), listed: false), "the child does not name it");
    }

    // Each cast of a skill that names the toggle pays its x = 2% of the max MP (rounded down) on top of the skill's own MP, only while the toggle is on; a skill that does not name it pays nothing more. With less MP than that the
    // toggle goes off, costs nothing, and the cast goes without it.
    [TestMethod]
    public void ManaOverload_Cast_PaysTwoPercentOfMaxMp_ShortMpTurnsItOff()
    {
        var wz = OverloadData();
        var skills = new Dictionary<int, WzSkillData> { [Overload] = wz };
        var listed = BoltData(false);
        listed.SkillList.Add(Overload);
        var other = BoltData(false);
        var chara = new CharaSlot { Level = 200, Mp = 1000 };
        var fighter = new Fighter();
        Assert.AreEqual(0, fighter.PayListedCast(chara, listed, skills, 10001, _ => 30).Count);
        Assert.AreEqual(1000, chara.Mp, "off: nothing");
        fighter.Toggles[Overload] = new ToggleClock();
        Assert.AreEqual(0, fighter.PayListedCast(chara, listed, skills, 10001, _ => 30).Count);
        Assert.AreEqual(800, chara.Mp, "2% of 10001, rounded down: 200");
        Assert.AreEqual(0, fighter.PayListedCast(chara, other, skills, 10001, _ => 30).Count);
        Assert.AreEqual(800, chara.Mp, "a skill that does not name it pays nothing");
        chara.Mp = 199;
        CollectionAssert.AreEqual(new[] { Overload }, fighter.PayListedCast(chara, listed, skills, 10001, _ => 30));
        Assert.AreEqual(199, chara.Mp, "short: nothing is paid");
        Assert.IsFalse(fighter.Toggles.ContainsKey(Overload), "and the toggle is off");
    }

    // Ethereal Form: the cast pays hpCon (1000) HP and no MP, starts the 60 s cooldown (75-d(x/2) at level 30) and the 3 s invincible clock; the buff duration % does not lengthen the 3 s (WZ notIncBuffDuration), Epic Adventure's
    // time takes it as before. When the clock runs out he can be hit again.
    [TestMethod]
    public void EtherealForm_Cast_PaysHp_ThreeSeconds_CooldownSixtySeconds_NoDurationBonus()
    {
        var wz = EtherealData();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var fighter = new Fighter();
        Assert.IsFalse(fighter.Invincible);
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30, durationPct: 50));
        Assert.AreEqual(4000, chara.Hp);
        Assert.AreEqual(700, chara.Mp);
        Assert.AreEqual((3000f, 3000f), fighter.TimedBuffs[Ethereal], "3 s, not 4.5 s");
        Assert.AreEqual(60000f, fighter.Cooldowns[Ethereal]);
        Assert.IsTrue(fighter.Invincible);
        fighter.Tick(2900f);
        Assert.IsTrue(fighter.Invincible);
        fighter.Tick(100f);
        Assert.IsFalse(fighter.Invincible, "3 s: over");
        Assert.AreEqual(57000f, fighter.Cooldowns[Ethereal]);
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30), "the cooldown still runs");
        Assert.AreEqual(4000, chara.Hp);
        Assert.AreEqual(0, WzSkillStats.TimedBuffs(new[] { Ethereal }, new Dictionary<int, WzSkillData> { [Ethereal] = wz }).Count(), "a timed buff with no indieDamR gives no damage record");
    }

    // The HP cost cannot kill: with HP not above hpCon the cast is refused and nothing is paid; with one more it goes and leaves 1.
    [TestMethod]
    public void EtherealForm_Cast_NeedsMoreHpThanTheCost()
    {
        var wz = EtherealData();
        var chara = new CharaSlot { Level = 200, Hp = 1000, Mp = 700 };
        var fighter = new Fighter();
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.AreEqual(1000, chara.Hp);
        Assert.IsFalse(fighter.Invincible);
        Assert.AreEqual(0, fighter.Cooldowns.GetValueOrDefault(Ethereal));
        chara.Hp = 1001;
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.AreEqual(1, chara.Hp);
        Assert.IsFalse(new Fighter().TryCastTimedBuff(new SkillCost(), new CharaSlot { Level = 200, Hp = 5000 }, wz, 0), "level 0 is not learned");
    }

    // The same key while it runs brings him back: the buff ends at once, free (no HP), and the cooldown of the first cast goes on; a third press is a new cast and waits for the cooldown.
    [TestMethod]
    public void EtherealForm_SameKeyAgain_ReturnsAtOnce_Free_CooldownGoesOn()
    {
        var wz = EtherealData();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var fighter = new Fighter();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        fighter.Tick(1000f);
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30), "the key again");
        Assert.AreEqual(0, fighter.TimedBuffs.Count);
        Assert.IsFalse(fighter.Invincible);
        Assert.AreEqual(4000, chara.Hp, "free");
        Assert.AreEqual(59000f, fighter.Cooldowns[Ethereal]);
        Assert.IsFalse(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30), "a new cast waits for the cooldown");
        Assert.AreEqual(4000, chara.Hp);
        fighter.Tick(59000f);
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.AreEqual(3000, chara.Hp);
    }

    // A touch does nothing to him while it runs: the gate the game asks before the dodge roll and the damage (HurtGuard.CanBeHit) is shut for the 3 s, open before and after; an invincible second after a hit and a dead character
    // keep it shut as before. A touch that gets through hurts (HP goes down); the gated one leaves the HP as it was.
    [TestMethod]
    public void EtherealForm_Touch_DoesNothing_ForThreeSeconds()
    {
        var wz = EtherealData();
        var chara = new CharaSlot { Level = 200, Hp = 5000, Mp = 700 };
        var fighter = new Fighter();
        var hurt = new HurtGuard();
        long Touch() => hurt.CanBeHit(false, fighter.Invincible) ? hurt.Apply(chara, 300) : 0;
        Assert.AreEqual(300, Touch(), "before: it hurts");
        Assert.AreEqual(4700, chara.Hp);
        hurt.Clear();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), chara, wz, 30));
        Assert.AreEqual(3700, chara.Hp);
        for (int ms = 0; ms < 3000; ms += 100)
        {
            Assert.AreEqual(0, Touch(), $"{ms} ms");
            fighter.Tick(100f);
        }
        Assert.AreEqual(3700, chara.Hp, "no touch got through");
        Assert.IsFalse(hurt.Invincible, "no hit window was started either");
        Assert.AreEqual(300, Touch(), "after the 3 s: it hurts again");
        Assert.IsFalse(hurt.CanBeHit(false, false), "the second after a hit");
        Assert.IsFalse(new HurtGuard().CanBeHit(true, false), "dead");
        Assert.IsTrue(new HurtGuard().CanBeHit(false, false));
    }

    // Epic Adventure is a timed buff too but not an invincible one: running it makes no one invincible, and its time takes the duration % (no notIncBuffDuration).
    [TestMethod]
    public void EpicAdventure_IsNotInvincible_AndTakesTheDurationBonus()
    {
        var fighter = new Fighter();
        Assert.IsTrue(fighter.TryCastTimedBuff(new SkillCost(), new CharaSlot { Level = 200, Mp = 1000 }, EpicData(), 1, durationPct: 50));
        Assert.IsFalse(fighter.Invincible);
        Assert.AreEqual((90000f, 90000f), fighter.TimedBuffs[WzSkillData.EpicAdventure]);
    }

    // The Ethereal Form text at a level of its node: the numbers of that level (the HP cost and the 3 s do not change, the cooldown does).
    [TestMethod]
    public void EtherealForm_TipText_TakesTheNumbersOfTheLevel()
    {
        var wz = EtherealData();
        wz.EffectTemplate = @"HP Cost: #hpCon, Invincibility Duration: #time sec.\nCooldown: #cooltime sec.";
        CollectionAssert.AreEqual(new[] { "HP Cost: 1000, Invincibility Duration: 3 sec.", "Cooldown: 75 sec." }, SkillText.EffectAt(wz, 1));
        CollectionAssert.AreEqual(new[] { "HP Cost: 1000, Invincibility Duration: 3 sec.", "Cooldown: 60 sec." }, SkillText.EffectAt(wz, 30));
    }
}
