using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class GolluxRewardAndShopTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "repo root not found");
        return dir.FullName;
    }

    private static T LoadJson<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path))!;

    private static Build WeakBuild() => new(Str: 10, Dex: 10, WeaponAtk: 10, DmgPct: 0, CritPct: 0, Level: 190, Job: StatTables.FirePoisonMage);

    private static Build HugeBuild() => new(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);

    [TestMethod]
    public void Hellux_RealDropTables_LoadAndSpawnTwoDeltaWaves()
    {
        var assets = new ServerAssets(Path.Combine(RepoRoot(), "assets"));
        const int delta = GolluxData.VeilstoneHardMob;
        foreach (int id in new[] { GolluxData.P1JawMob, GolluxData.P2EyesMob, GolluxData.P3JewelMob,
                                   delta, GolluxData.RewardHeartMob, GolluxData.RewardHeartDoneMob })
            assets.Mob(id);
        var drops = assets.DropTable(delta).Def;
        Assert.AreEqual(0, drops.MesoMin);
        Assert.AreEqual(0, drops.MesoMax);
        Assert.AreEqual(0, drops.Items.Count);

        const int map = GolluxData.HeadMap;
        var world = new MobWorld(assets.Dir);
        world.EnterMap(map);
        world.Players.SetInvincible(1, true);
        var players = new List<(int id, int map, float x, float y)> { (1, map, -300, GolluxData.GroundY) };
        for (int wave = 1; wave <= 2; wave++)
        {
            for (int tick = 0; tick < 60; tick++)
                world.Tick(100, players);
            Assert.AreEqual(wave, world.MobsOn(map).Count(m => m.Mob == delta));
        }
    }

    [TestMethod]
    public void ExportedAssets_RewardMapMobsAnd16Accessories_MatchSpec()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var rewardMap = LoadJson<MapData>(Path.Combine(assets, "maps", "863010700.json"));
        var out00 = rewardMap.Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual(GolluxData.LobbyMap, out00.Tm);
        Assert.AreEqual("sp", out00.Tn);
        Assert.IsFalse(out00.Return);

        var heart = LoadJson<MobData>(Path.Combine(assets, "mob", "9601462.json"));
        Assert.AreEqual(10_000_000L, heart.MaxHp);
        Assert.AreEqual(10_000_000L, heart.FixedDamage);
        Assert.IsTrue(heart.HideHp);
        Assert.IsTrue(heart.Boss);
        CollectionAssert.AreEqual(new[] { 9601463 }, heart.Revive);

        var done = LoadJson<MobData>(Path.Combine(assets, "mob", "9601463.json"));
        Assert.IsTrue(done.Invincible);

        var coin = LoadJson<ItemData>(Path.Combine(assets, "item", "4310288.json"));
        Assert.IsTrue(coin.IconW > 0);
        Assert.IsTrue(File.Exists(Path.Combine(assets, coin.Image)));

        var defs = new Dictionary<int, ItemData>();
        int[] all =
        {
            1032220, 1113072, 1122264, 1132243,
            1032221, 1113073, 1122265, 1132244,
            1032222, 1113074, 1122266, 1132245,
            1032223, 1113075, 1122267, 1132246,
        };
        foreach (int id in all)
        {
            var d = LoadJson<ItemData>(Path.Combine(assets, "item", $"{id}.json"));
            Assert.IsTrue(d.IconW > 0, $"missing iconW for {id}");
            Assert.IsTrue(File.Exists(Path.Combine(assets, d.Image)), $"missing icon png for {id}");
            defs[id] = d;
        }

        Assert.IsTrue(EquipSlots.Accepts("earrings", 1032220, defs));
        Assert.IsTrue(EquipSlots.Accepts("ring1", 1113072, defs));
        Assert.IsTrue(EquipSlots.Accepts("pendant1", 1122264, defs));
        Assert.IsTrue(EquipSlots.Accepts("belt", 1132243, defs));
        Assert.IsTrue(EquipSlots.Accepts("earrings", 1032223, defs));
        Assert.IsTrue(EquipSlots.Accepts("ring1", 1113075, defs));
        Assert.IsTrue(EquipSlots.Accepts("pendant1", 1122267, defs));
        Assert.IsTrue(EquipSlots.Accepts("belt", 1132246, defs));
    }

    [TestMethod]
    public void DropTable_9601462And9601463_MatchHelluxWikiAndDbSpec()
    {
        string dropsDir = Path.Combine(RepoRoot(), "drops");
        var heartDrop = LoadJson<DropData>(Path.Combine(dropsDir, "9601462.json"));
        Assert.AreEqual(0, heartDrop.MesoMin);
        Assert.AreEqual(0, heartDrop.MesoMax);

        var coinRow = heartDrop.Items.Single(i => i.Item == ItemData.GolluxCoin);
        Assert.AreEqual(1.0, coinRow.Chance, 1e-9);
        Assert.AreEqual(1, coinRow.Count);
        Assert.AreEqual(25, coinRow.Times);
        Assert.AreEqual(30, coinRow.TimesMax);
        Assert.IsTrue(coinRow.PerPlayer);

        // No pendants, no cubes, no souls
        foreach (int pendant in new[] { 1122264, 1122265, 1122266, 1122267 })
            Assert.IsFalse(heartDrop.Items.Any(i => i.Item == pendant), $"pendant {pendant} should not drop directly");

        Assert.AreEqual(0.01, heartDrop.Items.Single(i => i.Item == 1032220).Chance, 1e-9);
        Assert.AreEqual(0.01, heartDrop.Items.Single(i => i.Item == 1032221).Chance, 1e-9);
        Assert.AreEqual(0.01, heartDrop.Items.Single(i => i.Item == 1032222).Chance, 1e-9);
        Assert.AreEqual(0.01, heartDrop.Items.Single(i => i.Item == 1032223).Chance, 1e-9);
        Assert.AreEqual(0.10, heartDrop.Items.Single(i => i.Item == 1132243).Chance, 1e-9);
        Assert.AreEqual(0.06, heartDrop.Items.Single(i => i.Item == 1132244).Chance, 1e-9);
        Assert.AreEqual(0.04, heartDrop.Items.Single(i => i.Item == 1132245).Chance, 1e-9);
        Assert.AreEqual(0.02, heartDrop.Items.Single(i => i.Item == 1132246).Chance, 1e-9);
        Assert.AreEqual(1.0, heartDrop.Items.Single(i => i.Item == 2000005).Chance, 1e-9);
        Assert.AreEqual(1.0, heartDrop.Items.Single(i => i.Item == 2433103).Chance, 1e-9);

        // Two players get independent 25..30 coin rolls (50..60 total) and no 0-meso drop.
        var table = new DropTable(heartDrop);
        var payouts = table.Roll(new Random(42), jobs: new[] { StatTables.FirePoisonMage, StatTables.FirePoisonMage });
        Assert.IsFalse(payouts.Any(p => p.kind == DropKind.Mesos));
        int coins = payouts.Count(p => p.kind == DropKind.Item && p.id == ItemData.GolluxCoin);
        Assert.IsTrue(coins is >= 50 and <= 60, $"expected 50..60 coins for 2 players, got {coins}");

        var doneDrop = LoadJson<DropData>(Path.Combine(dropsDir, "9601463.json"));
        Assert.AreEqual(0, doneDrop.MesoMax);
        Assert.AreEqual(0, doneDrop.Items.Count);
    }

    [TestMethod]
    public void LuciaCoinShop_NoPurchaseLimit_ChecksCoinsAndFullBag()
    {
        string root = RepoRoot();
        var shop = LoadJson<ShopData>(Path.Combine(root, "shops", "9390123.json"));
        Assert.AreEqual(GolluxData.LuciaNpc, shop.Npc);
        Assert.IsTrue(shop.Direct);
        Assert.AreEqual(ItemData.GolluxCoin, shop.CurrencyItemId);
        Assert.AreEqual(16, shop.Stock.Count);

        foreach (int id in new[] { 1032220, 1113072, 1122264, 1132243 }) Assert.AreEqual(100L, shop.PriceOf(id, -1));
        foreach (int id in new[] { 1032221, 1113073, 1122265, 1132244 }) Assert.AreEqual(250L, shop.PriceOf(id, -1));
        foreach (int id in new[] { 1032222, 1113074, 1122266, 1132245 }) Assert.AreEqual(450L, shop.PriceOf(id, -1));
        foreach (int id in new[] { 1032223, 1113075, 1122267, 1132246 }) Assert.AreEqual(700L, shop.PriceOf(id, -1));

        var chara = new CharaSlot { Name = "Tester", Job = StatTables.FirePoisonMage };
        Inventory.Ensure(chara);
        Inventory.Add(chara, "etc", ItemData.GolluxCoin, 1500);

        var items = new Dictionary<int, ItemData>
        {
            [1113075] = new() { ItemId = 1113075, Slot = "Ri", ReqLevel = 150 },
            [1032220] = new() { ItemId = 1032220, Slot = "Ae", ReqLevel = 120 },
        };
        var rng = new Random(1);

        // Repeat buy Superior Ring (700 coins) twice — no weekly/daily purchase limit.
        Assert.IsTrue(Shop.BuyWithItem(chara, 1113075, ItemData.GolluxCoin, 700, "equip", 1, items, rng));
        Assert.IsTrue(Shop.BuyWithItem(chara, 1113075, ItemData.GolluxCoin, 700, "equip", 1, items, rng));
        Assert.AreEqual(100, Inventory.Count(chara, "etc", ItemData.GolluxCoin));
        Assert.AreEqual(2, Inventory.Count(chara, "equip", 1113075));

        // Short balance fails without changing bag or coins.
        Assert.IsFalse(Shop.BuyWithItem(chara, 1113075, ItemData.GolluxCoin, 700, "equip", 1, items, rng));
        Assert.AreEqual(100, Inventory.Count(chara, "etc", ItemData.GolluxCoin));
        Assert.AreEqual(2, Inventory.Count(chara, "equip", 1113075));

        // Full equip bag fails without charging coins.
        while (Inventory.Used(chara, "equip") < Inventory.Capacity)
            Assert.IsTrue(TestGear.AddPlain(chara, 1032220, 1));
        Assert.IsFalse(Shop.BuyWithItem(chara, 1032220, ItemData.GolluxCoin, 100, "equip", 1, items, rng));
        Assert.AreEqual(100, Inventory.Count(chara, "etc", ItemData.GolluxCoin));
    }

    [TestMethod]
    public void RewardMap_OneHitFixedDamage_RevivesInvincibleHeartAndDropsRewards()
    {
        // At explicit 10x DropRate, Gollux Coin follows generic dropFactor (25..30 x 10 = 250..300).
        var world = new MobWorld(Path.Combine(RepoRoot(), "assets"), new WorldRates(10, 10, 10));
        world.EnterMap(GolluxData.RewardMap);

        var spawned = world.MobsOn(GolluxData.RewardMap);
        var heart = spawned.Single(m => m.Mob == GolluxData.RewardHeartMob);
        Assert.AreEqual(10_000_000L, heart.MaxHp);

        // Even a weak swing kills 9601462 in 1 hit via FixedDamage=10M.
        var hits = world.Strike(GolluxData.RewardMap, heart.X, heart.Y, true, new Random(7), WeakBuild(), attacker: 1);
        Assert.AreEqual(1, hits.Count);
        Assert.AreEqual(10_000_000L, hits[0].Damage);
        Assert.AreEqual(0L, hits[0].HpLeft);

        var after = world.MobsOn(GolluxData.RewardMap);
        Assert.IsFalse(after.Any(m => m.Mob == GolluxData.RewardHeartMob));
        var done = after.Single(m => m.Mob == GolluxData.RewardHeartDoneMob);

        var drops = world.DropsOn(GolluxData.RewardMap);
        int coinDrops = drops.Count(d => d.Kind == DropKind.Item && d.Id == ItemData.GolluxCoin);
        Assert.IsTrue(coinDrops is >= 250 and <= 300, $"expected 250..300 coin drops at 10x drop rate, got {coinDrops}");
        Assert.IsTrue(drops.Any(d => d.Id == 2000005));
        Assert.IsTrue(drops.Any(d => d.Id == 2433103));
        Assert.IsFalse(drops.Any(d => d.Kind == DropKind.Mesos));

        // Invincible revived heart cannot be damaged.
        var noHits = world.Strike(GolluxData.RewardMap, done.X, done.Y, true, new Random(8), HugeBuild(), attacker: 1);
        Assert.AreEqual(0, noHits.Count);
        Assert.AreEqual(done.MaxHp, world.MobsOn(GolluxData.RewardMap).Single(m => m.Mob == GolluxData.RewardHeartDoneMob).Hp);
    }

    [TestMethod]
    public void EnergyCrystal_SplitPriceScalesWithDropMultiplier_At10x()
    {
        var zakumDrop = LoadJson<DropData>(Path.Combine(RepoRoot(), "drops", "8800102.json"));
        var table = new DropTable(zakumDrop);
        var payouts = table.Roll(new Random(7), dropFactor: 10, jobs: new[] { StatTables.FirePoisonMage, StatTables.FirePoisonMage });
        int crystals = payouts.Count(p => p.kind == DropKind.Item && p.id == 4001928);
        Assert.AreEqual(20, crystals, "SplitPrice > 0 crystals scale with 10x drop rate (10 per player)");
    }

    [TestMethod]
    public void P3JewelKill_RaisesBossLeaveEventToRewardMap()
    {
        var world = new MobWorld(Path.Combine(RepoRoot(), "assets"));
        world.EnterMap(GolluxData.HeadMap);
        world.JoinRoom(GolluxData.HeadMap, 1);
        world.Players.SetPos(1, GolluxData.HeadMap, 0, GolluxData.GroundY, false);
        var g = world.GolluxOf(GolluxData.HeadMap)!;

        // Kill P1 (ground), P2 (mid platforms), then P3 jewel (top platform, left of center with NoFlip).
        var dmg = HugeBuild();
        float[] strikeYs = { GolluxData.GroundY, GolluxData.P2PlatformY - 120f, GolluxData.P3PlatformY - 80f };
        for (int phase = 1; phase <= 3; phase++)
        {
            Assert.AreEqual(phase, g.Phase);
            var boss = world.MobsOn(GolluxData.HeadMap).Single(m => m.Uid == g.BossUid);
            for (int guard = 0; guard < 100 && g.Phase == phase; guard++)
                world.Strike(GolluxData.HeadMap, boss.X, strikeYs[phase - 1], false, new Random(100 + guard), dmg, attacker: 1);
        }

        Assert.IsTrue(g.Cleared);
        var leaves = world.Events.Take<BossLeaveEvent>();
        Assert.IsTrue(leaves.Any(e => e.Map == GolluxData.HeadMap && e.Owner == 1 && e.TargetMap == GolluxData.RewardMap));
    }

    [TestMethod]
    public void RewardMap_ResetMap_RespawnsCorruptedHeartForSecondRun()
    {
        var world = new MobWorld(Path.Combine(RepoRoot(), "assets"));
        world.EnterMap(GolluxData.RewardMap);
        var firstHeart = world.MobsOn(GolluxData.RewardMap).Single(m => m.Mob == GolluxData.RewardHeartMob);
        world.Strike(GolluxData.RewardMap, firstHeart.X, firstHeart.Y, true, new Random(7), WeakBuild(), attacker: 1);
        Assert.IsTrue(world.MobsOn(GolluxData.RewardMap).Any(m => m.Mob == GolluxData.RewardHeartDoneMob));
        Assert.IsTrue(world.DropsOn(GolluxData.RewardMap).Count > 0);

        world.ResetMap(GolluxData.RewardMap);
        Assert.AreEqual(0, world.MobsOn(GolluxData.RewardMap).Count);
        Assert.AreEqual(0, world.DropsOn(GolluxData.RewardMap).Count);

        world.EnterMap(GolluxData.RewardMap);
        var secondRunMobs = world.MobsOn(GolluxData.RewardMap);
        Assert.AreEqual(1, secondRunMobs.Count);
        Assert.AreEqual(GolluxData.RewardHeartMob, secondRunMobs[0].Mob);
    }
}
