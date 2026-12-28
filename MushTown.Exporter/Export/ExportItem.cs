using System.Text.RegularExpressions;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Item exports: potion defs, ETC item defs, cash coupons, and wearable defs + icons.
public static partial class Export
{
    private static readonly int[] PotionIds = ExportList.Load("potions");
    private static readonly int[] VStoneIds = ExportList.Load("vstones");
    private static readonly int[] EtcItemIds = { ItemData.EyeOfFire, ItemData.WeeklyPowerCrystal, ItemData.GolluxCoin, 4021031, 4310064, 4310065 };

    // CRA gear (Magician Set 248 + Normal/Chaos Boss Hats 1003715..1003722).
    private static readonly int[] CraEquipIds =
    {
        1003798, 1042255, 1062166, 1372177, 1382208,
        1003715, 1003716, 1003717, 1003718, 1003719, 1003720, 1003721, 1003722,
    };
    private static readonly int[] CygnusEquipIds = CygnusData.Set26MageIds;
    // Whitelisted medals for T-20261227160004 (existing 1140002/1142100 + representative boss medals incl. 1142922 imdR=10).
    private static readonly int[] MedalEquipIds = { 1140002, 1142100, 1142500, 1142922 };

    // Gollux accessories (Cracked, Solid, Reinforced, Superior): exported as icon-only gear defs (Ri/Pe/Ae/Be).
    private static readonly int[] GolluxItemIds =
    {
        1032220, 1113072, 1122264, 1132243,
        1032221, 1113073, 1122265, 1132244,
        1032222, 1113074, 1122266, 1132245,
        1032223, 1113075, 1122267, 1132246,
    };
    private static readonly Dictionary<int, int> HonorMedals = ExportList.LoadHonor();

    // One gear row: the img path, the beginner doll part it replaces (null =
    // no beginner part), and whether the exporter writes doll frames. A row
    // with art but no beginner is an extra slot (hat, cape, ...). A row with
    // no art is still an item def: its icon shows in the equipment window.
    // noPriceNode: the WZ item has no price node at all (the beginner shoes), so the row says its price is 0 by hand; any other piece
    // with no price node fails the export (a price of 0 in the WZ is fine, a price that was never read is not).
    private readonly record struct GearRow(string gear, string? beginner, bool art, string? group = null, bool noPriceNode = false);

    private static readonly GearRow[] Gears = new[]
    {
        // The classic beginner kit: new characters no longer wear it, but its
        // export stays.
        new GearRow(@"Weapon\01302000.img", BeginnerSword, true),
        new GearRow(@"Coat\01040002.img", BeginnerLongcoat, true),
        new GearRow(@"Pants\01060026.img", BeginnerBoxers, true),
        new GearRow(@"Shoes\01072833.img", BeginnerShoes, true, noPriceNode: true),
        // The starter kit of the Fire/Poison Mage: the 140-level Pensalir
        // Magician set, base stats only.
        new GearRow(@"Weapon\01372207.img", BeginnerSword, true),
        new GearRow(@"Longcoat\01052800.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01072968.img", BeginnerShoes, true),
        new GearRow(@"Cap\01004230.img", null, true),
        new GearRow(@"Glove\01082609.img", null, true),
        new GearRow(@"Cape\01102719.img", null, true),
        new GearRow(@"Coat\01040039.img", BeginnerLongcoat, true),
        new GearRow(@"Weapon\01442004.img", BeginnerSword, true),
        // The Chaos Zakum drops (T-20261220213451): the three magician weapons, the dummy for the weapons not made yet, two visible accessories and four icon-only pieces.
        new GearRow(@"Weapon\01372073.img", BeginnerSword, true),
        new GearRow(@"Weapon\01372204.img", BeginnerSword, true),
        new GearRow(@"Weapon\01382242.img", BeginnerSword, true),
        new GearRow(@"Weapon\01302312.img", BeginnerSword, true),
        new GearRow(@"Cap\01003112.img", null, false),
        new GearRow(@"Cap\01004637.img", null, false),
        new GearRow(@"Accessory\01022231.img", null, true),
        new GearRow(@"Accessory\01012478.img", null, true),
        new GearRow(@"Cape\01102871.img", null, false),
        new GearRow(@"Accessory\01132296.img", null, false),
        new GearRow(@"Ring\01112134.img", null, false),
        new GearRow(@"Ring\01112135.img", null, false),
        new GearRow(@"Ring\01112162.img", null, false),
        // Gollux accessories (T-20261223102909): Cracked, Solid, Reinforced, Superior (set bonuses deferred to T-20261223102910).
        new GearRow(@"Accessory\01032220.img", null, false),
        new GearRow(@"Ring\01113072.img", null, false),
        new GearRow(@"Accessory\01122264.img", null, false),
        new GearRow(@"Accessory\01132243.img", null, false),
        new GearRow(@"Accessory\01032221.img", null, false),
        new GearRow(@"Ring\01113073.img", null, false),
        new GearRow(@"Accessory\01122265.img", null, false),
        new GearRow(@"Accessory\01132244.img", null, false),
        new GearRow(@"Accessory\01032222.img", null, false),
        new GearRow(@"Ring\01113074.img", null, false),
        new GearRow(@"Accessory\01122266.img", null, false),
        new GearRow(@"Accessory\01132245.img", null, false),
        new GearRow(@"Accessory\01032223.img", null, false),
        new GearRow(@"Ring\01113075.img", null, false),
        new GearRow(@"Accessory\01122267.img", null, false),
        new GearRow(@"Accessory\01132246.img", null, false),
        // CRA Magician Set 248 (full worn doll art) and Normal/Chaos Boss Hats (icon-only).
        new GearRow(@"Cap\01003798.img", null, true),
        new GearRow(@"Coat\01042255.img", BeginnerLongcoat, true),
        new GearRow(@"Pants\01062166.img", BeginnerBoxers, true),
        new GearRow(@"Weapon\01372177.img", BeginnerSword, true),
        new GearRow(@"Weapon\01382208.img", BeginnerSword, true),
        // Cygnus Set 26 Dragon Tail Magician gear (full doll art except icon-only shoulder 1152110).
        new GearRow(@"Cap\01003173.img", null, true),
        new GearRow(@"Longcoat\01052315.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01072486.img", BeginnerShoes, true),
        new GearRow(@"Glove\01082296.img", null, true),
        new GearRow(@"Cape\01102276.img", null, true),
        new GearRow(@"Accessory\01152110.img", null, false),
        new GearRow(@"Weapon\01372084.img", BeginnerSword, true),
        new GearRow(@"Weapon\01382104.img", BeginnerSword, true),
        // Princess No Sengoku Treasure Set 473 (no price node in WZ 271) + Lv140 Magician secondaries (icon-only).
        new GearRow(@"Ring\01113155.img", null, false, noPriceNode: true),
        new GearRow(@"Accessory\01132275.img", null, false, noPriceNode: true),
        new GearRow(@"Accessory\01152171.img", null, false, noPriceNode: true),
        new GearRow(@"Weapon\01352236.img", null, false),
        new GearRow(@"Weapon\01352246.img", null, false),
        new GearRow(@"Weapon\01352256.img", null, false),
        // Chaos Pink Bean drops: Boss Accessory Set 462 (pocket/belt/eye) + Set 119 (hat/suit) (CPB-4).
        new GearRow(@"Accessory\01162025.img", null, false),
        new GearRow(@"Accessory\01132272.img", null, false),
        new GearRow(@"Accessory\01022232.img", null, true),
        new GearRow(@"Cap\01003621.img", null, true),
        new GearRow(@"Longcoat\01052526.img", BeginnerLongcoat, true),
        new GearRow(@"Cap\01003715.img", null, false),
        new GearRow(@"Cap\01003716.img", null, false),
        new GearRow(@"Cap\01003717.img", null, false),
        new GearRow(@"Cap\01003718.img", null, false),
        new GearRow(@"Cap\01003719.img", null, false),
        new GearRow(@"Cap\01003720.img", null, false),
        new GearRow(@"Cap\01003721.img", null, false),
        new GearRow(@"Cap\01003722.img", null, false),
        // Transparent fashion occupies the cash slot without drawing a layer.
        new GearRow(@"Cap\01002186.img", null, false),
        new GearRow(@"Accessory\01012057.img", null, false),
        new GearRow(@"Accessory\01022048.img", null, false),
        new GearRow(@"Accessory\01032024.img", null, false),
        new GearRow(@"Glove\01082102.img", null, false),
        new GearRow(@"Shoes\01072153.img", null, false),
        new GearRow(@"Cape\01102039.img", null, false),
        new GearRow(@"Shield\01092067.img", null, false),
        new GearRow(@"Weapon\01702585.img", null, false),
        // The chat rings: they change the speech balloon (info/chatBalloon), not the plate.
        new GearRow(@"Ring\01112200.img", null, false),
        new GearRow(@"Ring\01112205.img", null, false),
        // Cash fashion sold by the cash shop. These are real cash gear from
        // the WZ (info/cash = 1), not the ordinary shop gear below. Cash
        // weapons keep their doll frames under the 30 action group.
        new GearRow(@"Weapon\01701000.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702153.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702172.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702522.img", BeginnerSword, true, "30"),
        // Popular cash sets 1-5 (T-20261223102903): Master Fairy (311), Maid & Butler (319),
        // Timemaster (572), Master Flora (602), Master Crimson (680).
        // 1. Master Fairy Set (311)
        new GearRow(@"Cap\01003955.img", null, true),
        new GearRow(@"Longcoat\01050299.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051366.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01072860.img", BeginnerShoes, true),
        new GearRow(@"Glove\01082555.img", null, true),
        new GearRow(@"Weapon\01702456.img", BeginnerSword, true, "30"),
        // 2. Maid & Butler Set (319)
        new GearRow(@"Cap\01003971.img", null, true),
        new GearRow(@"Cap\01003972.img", null, true),
        new GearRow(@"Longcoat\01050302.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051369.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01072868.img", BeginnerShoes, true),
        new GearRow(@"Cape\01102621.img", null, true),
        new GearRow(@"Weapon\01702464.img", BeginnerSword, true, "30"),
        // 3. Timemaster Set (572)
        new GearRow(@"Cap\01004591.img", null, true),
        new GearRow(@"Cap\01004592.img", null, true),
        new GearRow(@"Longcoat\01050385.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051455.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070071.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071088.img", BeginnerShoes, true),
        new GearRow(@"Cape\01102858.img", null, true),
        new GearRow(@"Weapon\01702624.img", BeginnerSword, true, "30"),
        // 4. Master Flora Set (602)
        new GearRow(@"Cap\01004777.img", null, true),
        new GearRow(@"Longcoat\01050427.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051495.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070080.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071097.img", BeginnerShoes, true),
        new GearRow(@"Cape\01102932.img", null, true),
        new GearRow(@"Weapon\01702689.img", BeginnerSword, true, "30"),
        // 5. Master Crimson Set (680)
        new GearRow(@"Cap\01005037.img", null, true),
        new GearRow(@"Cap\01005038.img", null, true),
        new GearRow(@"Longcoat\01050472.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051539.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070091.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071108.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103053.img", null, true),
        new GearRow(@"Weapon\01702786.img", BeginnerSword, true, "30"),
        // Popular cash sets 6-11 (T-20261223102904): Master Stellar (723), Master Shadow (758),
        // Master Star Messenger (784), Master Maze (815), Master Destiny (845), Master Nightmare (898).
        // 6. Master Stellar Set (723)
        new GearRow(@"Cap\01005209.img", null, true),
        new GearRow(@"Cap\01005210.img", null, true),
        new GearRow(@"Longcoat\01050497.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051565.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070100.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071117.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103126.img", null, true),
        new GearRow(@"Cape\01103127.img", null, true),
        new GearRow(@"Weapon\01702856.img", BeginnerSword, true, "30"),
        // 7. Master Shadow Set (758)
        new GearRow(@"Cap\01005356.img", null, true),
        new GearRow(@"Longcoat\01050520.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051589.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070111.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071127.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103187.img", null, true),
        new GearRow(@"Weapon\01702919.img", BeginnerSword, true, "30"),
        // 8. Master Star Messenger Set (784)
        new GearRow(@"Cap\01005495.img", null, true),
        new GearRow(@"Longcoat\01050542.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051613.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01073425.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103241.img", null, true),
        new GearRow(@"Weapon\01702976.img", BeginnerSword, true, "30"),
        // 9. Master Maze Set (815)
        new GearRow(@"Cap\01005619.img", null, true),
        new GearRow(@"Longcoat\01050566.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051638.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01073484.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103301.img", null, true),
        new GearRow(@"Weapon\01703043.img", BeginnerSword, true, "30"),
        // 10. Master Destiny Set (845)
        new GearRow(@"Cap\01005835.img", null, true),
        new GearRow(@"Longcoat\01050594.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051668.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070120.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071136.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103357.img", null, true),
        new GearRow(@"Weapon\01703115.img", BeginnerSword, true, "30"),
        // 11. Master Nightmare Set (898)
        new GearRow(@"Cap\01006027.img", null, true),
        new GearRow(@"Cap\01006011.img", null, true),
        new GearRow(@"Longcoat\01050640.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051713.img", BeginnerLongcoat, true),
        new GearRow(@"Shoes\01070144.img", BeginnerShoes, true),
        new GearRow(@"Shoes\01071160.img", BeginnerShoes, true),
        new GearRow(@"Cape\01103459.img", null, true),
        new GearRow(@"Weapon\01703217.img", BeginnerSword, true, "30"),
        new GearRow(@"Coat\01040001.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040027.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040045.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040051.img", BeginnerLongcoat, true),
        // Cash shop tops and bottoms batch 1 (T-20261225162826): 89 coats and 69 pants (incl. 1062114/1062116/1062119 with move effects, T-20261225233932) priced from Etc/Commodity.img.
        new GearRow(@"Coat\01040054.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040101.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040114.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040119.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040125.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040127.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040129.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040130.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040131.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040133.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040137.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040138.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040139.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041001.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041104.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041113.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041125.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041127.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041129.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041130.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041137.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041138.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01041142.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042000.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042001.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042002.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042004.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042018.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042023.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042024.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042027.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042031.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042036.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042037.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042046.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042049.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042051.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042066.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042068.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042071.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042072.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042078.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042082.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042085.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042086.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042087.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042095.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042096.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042097.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042098.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042099.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042100.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042101.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042103.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042108.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042110.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042118.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042119.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042122.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042125.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042127.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042129.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042130.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042131.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042145.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042146.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042147.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042149.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042150.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042152.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042155.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042156.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042157.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042158.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042160.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042161.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042164.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042169.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042170.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042172.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042181.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042182.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042188.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042194.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042202.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042203.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042206.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042214.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042232.img", BeginnerLongcoat, true),
        new GearRow(@"Pants\01060001.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060048.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060096.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060108.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060114.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060120.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060121.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060126.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061001.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061005.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061007.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061067.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061103.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061107.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061108.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061111.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061112.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061126.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061138.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061140.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061141.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062003.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062009.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062015.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062018.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062025.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062026.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062029.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062035.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062039.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062040.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062041.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062042.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062046.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062047.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062052.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062053.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062054.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062055.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062059.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062060.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062061.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062063.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062066.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062067.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062070.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062073.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062075.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062076.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062083.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062084.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062085.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062091.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062094.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062096.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062098.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062101.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062104.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062106.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062109.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062110.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062112.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062114.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062116.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062119.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062123.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062130.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062131.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062145.img", BeginnerBoxers, true),
        // Royal-pool items with info/effect move effects (exported in T-20261225233932; listed in cashshop.json in T-20261225233937).
        new GearRow(@"Glove\01082588.img", null, true),
        new GearRow(@"Glove\01082581.img", null, true),
        new GearRow(@"Accessory\01032324.img", null, true),
        // Royal/PSSB Hats (100) and Outfits (100) (T-20261225233933): Hats 35M, Outfits 45M.
        // Royal Hats (100)
        new GearRow(@"Cap\01007211.img", null, true),
        new GearRow(@"Cap\01007210.img", null, true),
        new GearRow(@"Cap\01007177.img", null, true),
        new GearRow(@"Cap\01007170.img", null, true),
        new GearRow(@"Cap\01007169.img", null, true),
        new GearRow(@"Cap\01007107.img", null, true),
        new GearRow(@"Cap\01007043.img", null, true),
        new GearRow(@"Cap\01006981.img", null, true),
        new GearRow(@"Cap\01006980.img", null, true),
        new GearRow(@"Cap\01006979.img", null, true),
        new GearRow(@"Cap\01006955.img", null, true),
        new GearRow(@"Cap\01006921.img", null, true),
        new GearRow(@"Cap\01006917.img", null, true),
        new GearRow(@"Cap\01006903.img", null, true),
        new GearRow(@"Cap\01006892.img", null, true),
        new GearRow(@"Cap\01006865.img", null, true),
        new GearRow(@"Cap\01006859.img", null, true),
        new GearRow(@"Cap\01006850.img", null, true),
        new GearRow(@"Cap\01006849.img", null, true),
        new GearRow(@"Cap\01006832.img", null, true),
        new GearRow(@"Cap\01006831.img", null, true),
        new GearRow(@"Cap\01006829.img", null, true),
        new GearRow(@"Cap\01006736.img", null, true),
        new GearRow(@"Cap\01006718.img", null, true),
        new GearRow(@"Cap\01006717.img", null, true),
        new GearRow(@"Cap\01006716.img", null, true),
        new GearRow(@"Cap\01006715.img", null, true),
        new GearRow(@"Cap\01006714.img", null, true),
        new GearRow(@"Cap\01006662.img", null, true),
        new GearRow(@"Cap\01006661.img", null, true),
        new GearRow(@"Cap\01006647.img", null, true),
        new GearRow(@"Cap\01006609.img", null, true),
        new GearRow(@"Cap\01006608.img", null, true),
        new GearRow(@"Cap\01006594.img", null, true),
        new GearRow(@"Cap\01006593.img", null, true),
        new GearRow(@"Cap\01006592.img", null, true),
        new GearRow(@"Cap\01006591.img", null, true),
        new GearRow(@"Cap\01006568.img", null, true),
        new GearRow(@"Cap\01006561.img", null, true),
        new GearRow(@"Cap\01006560.img", null, true),
        new GearRow(@"Cap\01006477.img", null, true),
        new GearRow(@"Cap\01006471.img", null, true),
        new GearRow(@"Cap\01006448.img", null, true),
        new GearRow(@"Cap\01006438.img", null, true),
        new GearRow(@"Cap\01006437.img", null, true),
        new GearRow(@"Cap\01006436.img", null, true),
        new GearRow(@"Cap\01006435.img", null, true),
        new GearRow(@"Cap\01006434.img", null, true),
        new GearRow(@"Cap\01006431.img", null, true),
        new GearRow(@"Cap\01006411.img", null, true),
        new GearRow(@"Cap\01006403.img", null, true),
        new GearRow(@"Cap\01006402.img", null, true),
        new GearRow(@"Cap\01006398.img", null, true),
        new GearRow(@"Cap\01006390.img", null, true),
        new GearRow(@"Cap\01006299.img", null, true),
        new GearRow(@"Cap\01006298.img", null, true),
        new GearRow(@"Cap\01006297.img", null, true),
        new GearRow(@"Cap\01006294.img", null, true),
        new GearRow(@"Cap\01006293.img", null, true),
        new GearRow(@"Cap\01006292.img", null, true),
        new GearRow(@"Cap\01006290.img", null, true),
        new GearRow(@"Cap\01006281.img", null, true),
        new GearRow(@"Cap\01006280.img", null, true),
        new GearRow(@"Cap\01006257.img", null, true),
        new GearRow(@"Cap\01006256.img", null, true),
        new GearRow(@"Cap\01006248.img", null, true),
        new GearRow(@"Cap\01006247.img", null, true),
        new GearRow(@"Cap\01006246.img", null, true),
        new GearRow(@"Cap\01006199.img", null, true),
        new GearRow(@"Cap\01006198.img", null, true),
        new GearRow(@"Cap\01006158.img", null, true),
        new GearRow(@"Cap\01006146.img", null, true),
        new GearRow(@"Cap\01006145.img", null, true),
        new GearRow(@"Cap\01006135.img", null, true),
        new GearRow(@"Cap\01006117.img", null, true),
        new GearRow(@"Cap\01006116.img", null, true),
        new GearRow(@"Cap\01006113.img", null, true),
        new GearRow(@"Cap\01006112.img", null, true),
        new GearRow(@"Cap\01006108.img", null, true),
        new GearRow(@"Cap\01006099.img", null, true),
        new GearRow(@"Cap\01006098.img", null, true),
        new GearRow(@"Cap\01006066.img", null, true),
        new GearRow(@"Cap\01006065.img", null, true),
        new GearRow(@"Cap\01006051.img", null, true),
        new GearRow(@"Cap\01006010.img", null, true),
        new GearRow(@"Cap\01006005.img", null, true),
        new GearRow(@"Cap\01006004.img", null, true),
        new GearRow(@"Cap\01005986.img", null, true),
        new GearRow(@"Cap\01005979.img", null, true),
        new GearRow(@"Cap\01005968.img", null, true),
        new GearRow(@"Cap\01005967.img", null, true),
        new GearRow(@"Cap\01005923.img", null, true),
        new GearRow(@"Cap\01005904.img", null, true),
        new GearRow(@"Cap\01005879.img", null, true),
        new GearRow(@"Cap\01005876.img", null, true),
        new GearRow(@"Cap\01005794.img", null, true),
        new GearRow(@"Cap\01005782.img", null, true),
        new GearRow(@"Cap\01005729.img", null, true),
        new GearRow(@"Cap\01005586.img", null, true),
        new GearRow(@"Cap\01005585.img", null, true),
        // Royal Outfits (100)
        new GearRow(@"Longcoat\01054735.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054728.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054727.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054696.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054695.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054615.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054614.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054533.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054466.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054332.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054291.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054290.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054276.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054275.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054239.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054238.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054232.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054231.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054207.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054203.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054202.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054200.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054199.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054195.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054194.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054165.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054164.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054131.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054130.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054121.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054120.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054119.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054118.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054090.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054083.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054082.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054031.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054030.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054017.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054016.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054001.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01054000.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053997.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053989.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053988.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053977.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053972.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053971.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053922.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053921.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053918.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053906.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053905.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053887.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053864.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053863.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053852.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053848.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053841.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053840.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053827.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053826.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053747.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053746.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053704.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053618.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053617.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053569.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053568.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053543.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053415.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053414.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053090.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01053089.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01052575.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01052345.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051906.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051904.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051895.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051894.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051889.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051888.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051874.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051864.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051853.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051832.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051827.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051819.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051818.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051816.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051796.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051782.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051763.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051752.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051718.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051702.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051687.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051686.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051662.img", BeginnerLongcoat, true),
        new GearRow(@"Longcoat\01051551.img", BeginnerLongcoat, true),
        // Royal/Master Label Weapons: 99 active (1703339 deferred, cyclic WZ icon); 1702405 priced 35M from OldCommodity, 98 priced 50M.
        new GearRow(@"Weapon\01703904.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703867.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703866.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703835.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703755.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703740.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703676.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703663.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703650.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703649.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703638.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703637.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703594.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703593.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703591.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703567.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703563.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703560.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703548.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703542.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703533.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703526.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703518.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703495.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703485.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703468.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703467.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703466.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703456.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703455.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703448.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703428.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703408.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703405.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703395.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703383.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703373.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703362.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703355.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703354.img", BeginnerSword, true, "30"),
        // 1703339 (Ludus Toy Car) deferred: WZ 271 info/icon and info/iconRaw self-loop via _inlink="info/icon" with no _Canvas/info node.
        // new GearRow(@"Weapon\01703339.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703332.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703325.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703305.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703299.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703269.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703267.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703237.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703223.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703222.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703214.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703206.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703197.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703196.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703195.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703192.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703183.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703181.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703176.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703161.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703158.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703133.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703063.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703062.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703024.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702981.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702917.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702904.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702815.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702744.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702712.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01702405.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703990.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703982.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703955.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703934.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703901.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703898.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703879.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703878.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703853.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703846.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703818.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703806.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703761.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703760.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703754.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703748.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703721.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703714.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703690.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703646.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703626.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703601.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703569.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703536.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703524.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703427.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703334.img", BeginnerSword, true, "30"),
        new GearRow(@"Weapon\01703318.img", BeginnerSword, true, "30"),
        // Royal/Master Label Capes: 99 active (30 real Character/Cape + 69 ItemEff; 1103966 Ignitia Cape deferred, no art in Character/Cape or ItemEff.img); all 50M.
        new GearRow(@"Cape\01104049.img", null, true),
        new GearRow(@"Cape\01104016.img", null, true),
        new GearRow(@"Cape\01103942.img", null, true),
        new GearRow(@"Cape\01103940.img", null, true),
        new GearRow(@"Cape\01103890.img", null, true),
        new GearRow(@"Cape\01103881.img", null, true),
        new GearRow(@"Cape\01103870.img", null, true),
        new GearRow(@"Cape\01103860.img", null, true),
        new GearRow(@"Cape\01103812.img", null, true),
        new GearRow(@"Cape\01103786.img", null, true),
        new GearRow(@"Cape\01103775.img", null, true),
        new GearRow(@"Cape\01103772.img", null, true),
        new GearRow(@"Cape\01103758.img", null, true),
        new GearRow(@"Cape\01103756.img", null, true),
        new GearRow(@"Cape\01103755.img", null, true),
        new GearRow(@"Cape\01103745.img", null, true),
        new GearRow(@"Cape\01103740.img", null, true),
        new GearRow(@"Cape\01103738.img", null, true),
        new GearRow(@"Cape\01103736.img", null, true),
        new GearRow(@"Cape\01103735.img", null, true),
        new GearRow(@"Cape\01103719.img", null, true),
        new GearRow(@"Cape\01103684.img", null, true),
        new GearRow(@"Cape\01103683.img", null, true),
        new GearRow(@"Cape\01103682.img", null, true),
        new GearRow(@"Cape\01103673.img", null, true),
        new GearRow(@"Cape\01103672.img", null, true),
        new GearRow(@"Cape\01103670.img", null, true),
        new GearRow(@"Cape\01103666.img", null, true),
        new GearRow(@"Cape\01103658.img", null, true),
        new GearRow(@"Cape\01103630.img", null, true),
        new GearRow(@"Cape\01103613.img", null, true),
        new GearRow(@"Cape\01103611.img", null, true),
        new GearRow(@"Cape\01103608.img", null, true),
        new GearRow(@"Cape\01103600.img", null, true),
        new GearRow(@"Cape\01103591.img", null, true),
        new GearRow(@"Cape\01103572.img", null, true),
        new GearRow(@"Cape\01103567.img", null, true),
        new GearRow(@"Cape\01103544.img", null, true),
        new GearRow(@"Cape\01103542.img", null, true),
        new GearRow(@"Cape\01103527.img", null, true),
        new GearRow(@"Cape\01103482.img", null, true),
        new GearRow(@"Cape\01103469.img", null, true),
        new GearRow(@"Cape\01103454.img", null, true),
        new GearRow(@"Cape\01103430.img", null, true),
        new GearRow(@"Cape\01103402.img", null, true),
        new GearRow(@"Cape\01103379.img", null, true),
        new GearRow(@"Cape\01103285.img", null, true),
        new GearRow(@"Cape\01103243.img", null, true),
        new GearRow(@"Cape\01103223.img", null, true),
        new GearRow(@"Cape\01103173.img", null, true),
        new GearRow(@"Cape\01103153.img", null, true),
        new GearRow(@"Cape\01103079.img", null, true),
        new GearRow(@"Cape\01102955.img", null, true),
        new GearRow(@"Cape\01104122.img", null, true),
        new GearRow(@"Cape\01104119.img", null, true),
        new GearRow(@"Cape\01104091.img", null, true),
        new GearRow(@"Cape\01104074.img", null, true),
        new GearRow(@"Cape\01104073.img", null, true),
        new GearRow(@"Cape\01104050.img", null, true),
        new GearRow(@"Cape\01104045.img", null, true),
        new GearRow(@"Cape\01104044.img", null, true),
        new GearRow(@"Cape\01104030.img", null, true),
        new GearRow(@"Cape\01104029.img", null, true),
        new GearRow(@"Cape\01104013.img", null, true),
        new GearRow(@"Cape\01104012.img", null, true),
        new GearRow(@"Cape\01104006.img", null, true),
        new GearRow(@"Cape\01103984.img", null, true),
        new GearRow(@"Cape\01103975.img", null, true),
        new GearRow(@"Cape\01103974.img", null, true),
        new GearRow(@"Cape\01103948.img", null, true),
        new GearRow(@"Cape\01103947.img", null, true),
        new GearRow(@"Cape\01103941.img", null, true),
        new GearRow(@"Cape\01103931.img", null, true),
        new GearRow(@"Cape\01103920.img", null, true),
        new GearRow(@"Cape\01103917.img", null, true),
        new GearRow(@"Cape\01103916.img", null, true),
        new GearRow(@"Cape\01103906.img", null, true),
        new GearRow(@"Cape\01103904.img", null, true),
        new GearRow(@"Cape\01103849.img", null, true),
        new GearRow(@"Cape\01103823.img", null, true),
        new GearRow(@"Cape\01103792.img", null, true),
        new GearRow(@"Cape\01103791.img", null, true),
        new GearRow(@"Cape\01103748.img", null, true),
        new GearRow(@"Cape\01103734.img", null, true),
        new GearRow(@"Cape\01103656.img", null, true),
        new GearRow(@"Cape\01103575.img", null, true),
        new GearRow(@"Cape\01103558.img", null, true),
        new GearRow(@"Cape\01103536.img", null, true),
        new GearRow(@"Cape\01103535.img", null, true),
        new GearRow(@"Cape\01103328.img", null, true),
        new GearRow(@"Cape\01102549.img", null, true),
        new GearRow(@"Cape\01104063.img", null, true),
        // 1103966 (Ignitia Cape) deferred: 1x1 placeholder in Character/Cape and missing Effect/ItemEff.img/1103966.
        new GearRow(@"Cape\01103730.img", null, true),
        new GearRow(@"Cape\01103716.img", null, true),
        new GearRow(@"Cape\01103709.img", null, true),
        new GearRow(@"Cape\01103707.img", null, true),
        new GearRow(@"Cape\01103693.img", null, true),
        new GearRow(@"Cape\01103685.img", null, true),
        new GearRow(@"Cape\01103680.img", null, true),
        // Royal/new-release Tops (100) and Bottoms (100) (T-20261225233936): keep existing 89/69 items; WZ price NX*10,000 (cur > old), else 30M.
        new GearRow(@"Coat\01042319.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042264.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042263.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042251.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042482.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042481.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042473.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042457.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042456.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042455.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042454.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042453.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042447.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042440.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042439.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042438.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042422.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042409.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042408.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042407.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042406.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042405.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042404.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042386.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042385.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042382.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042381.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042380.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042379.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042378.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042376.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042364.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042363.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042362.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042360.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042358.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042357.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042356.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042355.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042354.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042351.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042350.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042349.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042348.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042346.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042345.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042344.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042343.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042339.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042338.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042337.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042314.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042294.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042293.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042292.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042290.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042287.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042285.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042278.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042277.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042275.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042272.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042271.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042270.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042269.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042268.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042267.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042266.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042265.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042262.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042261.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042260.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042259.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042249.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042248.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042247.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042242.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042241.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042237.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042236.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042235.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042221.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042220.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042219.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042218.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042216.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042215.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042213.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042212.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042210.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042209.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042208.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042207.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042204.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042200.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042199.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042198.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042193.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042190.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01042185.img", BeginnerLongcoat, true),
        new GearRow(@"Pants\01062306.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062207.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062173.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062163.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01061206.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01060182.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062322.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062321.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062313.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062307.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062295.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062292.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062291.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062290.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062282.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062270.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062269.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062268.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062267.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062266.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062265.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062252.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062251.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062250.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062249.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062248.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062247.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062245.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062239.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062238.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062237.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062236.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062235.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062234.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062233.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062232.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062231.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062230.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062229.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062225.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062223.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062222.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062221.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062220.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062219.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062218.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062217.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062216.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062214.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062213.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062211.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062210.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062209.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062208.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062203.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062189.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062185.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062183.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062182.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062179.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062176.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062175.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062174.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062172.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062171.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062162.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062161.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062159.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062156.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062155.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062154.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062153.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062152.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062147.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062138.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062135.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062134.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062133.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062129.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062126.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062124.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062122.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062121.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062118.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062113.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062111.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062108.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062107.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062105.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062103.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062102.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062100.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062097.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062095.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062093.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062092.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062089.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062088.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062087.img", BeginnerBoxers, true),
        new GearRow(@"Pants\01062086.img", BeginnerBoxers, true),
        // Royal/new-release Shoes (100), Gloves (98 new + 2 already above), Accessories (94 new + 1 already above; 5 pure 1x1 deferred: 1012901/1012900/1022340/1022396/1022395) (T-20261225233937).
        // Pricing: WZ curPriceNx*10,000 > oldPriceNx*10,000 > uniform (Shoes/Gloves 30M, Accessories 35M).
        new GearRow(@"Shoes\01074371.img", null, true),
        new GearRow(@"Shoes\01074344.img", null, true),
        new GearRow(@"Shoes\01074343.img", null, true),
        new GearRow(@"Shoes\01074328.img", null, true),
        new GearRow(@"Shoes\01074221.img", null, true),
        new GearRow(@"Shoes\01074202.img", null, true),
        new GearRow(@"Shoes\01074189.img", null, true),
        new GearRow(@"Shoes\01074175.img", null, true),
        new GearRow(@"Shoes\01074174.img", null, true),
        new GearRow(@"Shoes\01074172.img", null, true),
        new GearRow(@"Shoes\01074133.img", null, true),
        new GearRow(@"Shoes\01074132.img", null, true),
        new GearRow(@"Shoes\01074064.img", null, true),
        new GearRow(@"Shoes\01074063.img", null, true),
        new GearRow(@"Shoes\01074029.img", null, true),
        new GearRow(@"Shoes\01074028.img", null, true),
        new GearRow(@"Shoes\01074015.img", null, true),
        new GearRow(@"Shoes\01074014.img", null, true),
        new GearRow(@"Shoes\01074012.img", null, true),
        new GearRow(@"Shoes\01074011.img", null, true),
        new GearRow(@"Shoes\01073994.img", null, true),
        new GearRow(@"Shoes\01073993.img", null, true),
        new GearRow(@"Shoes\01073986.img", null, true),
        new GearRow(@"Shoes\01073985.img", null, true),
        new GearRow(@"Shoes\01073971.img", null, true),
        new GearRow(@"Shoes\01073967.img", null, true),
        new GearRow(@"Shoes\01073966.img", null, true),
        new GearRow(@"Shoes\01073963.img", null, true),
        new GearRow(@"Shoes\01073962.img", null, true),
        new GearRow(@"Shoes\01073957.img", null, true),
        new GearRow(@"Shoes\01073956.img", null, true),
        new GearRow(@"Shoes\01073944.img", null, true),
        new GearRow(@"Shoes\01073943.img", null, true),
        new GearRow(@"Shoes\01073905.img", null, true),
        new GearRow(@"Shoes\01073902.img", null, true),
        new GearRow(@"Shoes\01073866.img", null, true),
        new GearRow(@"Shoes\01073865.img", null, true),
        new GearRow(@"Shoes\01073859.img", null, true),
        new GearRow(@"Shoes\01073858.img", null, true),
        new GearRow(@"Shoes\01073857.img", null, true),
        new GearRow(@"Shoes\01073856.img", null, true),
        new GearRow(@"Shoes\01073845.img", null, true),
        new GearRow(@"Shoes\01073844.img", null, true),
        new GearRow(@"Shoes\01073826.img", null, true),
        new GearRow(@"Shoes\01073814.img", null, true),
        new GearRow(@"Shoes\01073795.img", null, true),
        new GearRow(@"Shoes\01073782.img", null, true),
        new GearRow(@"Shoes\01073780.img", null, true),
        new GearRow(@"Shoes\01073775.img", null, true),
        new GearRow(@"Shoes\01073774.img", null, true),
        new GearRow(@"Shoes\01073771.img", null, true),
        new GearRow(@"Shoes\01073766.img", null, true),
        new GearRow(@"Shoes\01073758.img", null, true),
        new GearRow(@"Shoes\01073741.img", null, true),
        new GearRow(@"Shoes\01073737.img", null, true),
        new GearRow(@"Shoes\01073714.img", null, true),
        new GearRow(@"Shoes\01073669.img", null, true),
        new GearRow(@"Shoes\01073661.img", null, true),
        new GearRow(@"Shoes\01073660.img", null, true),
        new GearRow(@"Shoes\01073634.img", null, true),
        new GearRow(@"Shoes\01073621.img", null, true),
        new GearRow(@"Shoes\01073606.img", null, true),
        new GearRow(@"Shoes\01073572.img", null, true),
        new GearRow(@"Shoes\01073509.img", null, true),
        new GearRow(@"Shoes\01073464.img", null, true),
        new GearRow(@"Shoes\01073428.img", null, true),
        new GearRow(@"Shoes\01073415.img", null, true),
        new GearRow(@"Shoes\01073339.img", null, true),
        new GearRow(@"Shoes\01073338.img", null, true),
        new GearRow(@"Shoes\01072772.img", null, true),
        new GearRow(@"Shoes\01072508.img", null, true),
        new GearRow(@"Shoes\01071198.img", null, true),
        new GearRow(@"Shoes\01071163.img", null, true),
        new GearRow(@"Shoes\01071154.img", null, true),
        new GearRow(@"Shoes\01071149.img", null, true),
        new GearRow(@"Shoes\01070182.img", null, true),
        new GearRow(@"Shoes\01070143.img", null, true),
        new GearRow(@"Shoes\01070122.img", null, true),
        new GearRow(@"Shoes\01074365.img", null, true),
        new GearRow(@"Shoes\01074242.img", null, true),
        new GearRow(@"Shoes\01074233.img", null, true),
        new GearRow(@"Shoes\01074232.img", null, true),
        new GearRow(@"Shoes\01074218.img", null, true),
        new GearRow(@"Shoes\01074217.img", null, true),
        new GearRow(@"Shoes\01074201.img", null, true),
        new GearRow(@"Shoes\01074173.img", null, true),
        new GearRow(@"Shoes\01074169.img", null, true),
        new GearRow(@"Shoes\01074107.img", null, true),
        new GearRow(@"Shoes\01074077.img", null, true),
        new GearRow(@"Shoes\01073990.img", null, true),
        new GearRow(@"Shoes\01073961.img", null, true),
        new GearRow(@"Shoes\01073954.img", null, true),
        new GearRow(@"Shoes\01073744.img", null, true),
        new GearRow(@"Shoes\01073710.img", null, true),
        new GearRow(@"Shoes\01073709.img", null, true),
        new GearRow(@"Shoes\01073708.img", null, true),
        new GearRow(@"Shoes\01073525.img", null, true),
        new GearRow(@"Shoes\01071253.img", null, true),
        new GearRow(@"Shoes\01071252.img", null, true),
        new GearRow(@"Shoes\01071251.img", null, true),
        new GearRow(@"Glove\01082788.img", null, true),
        new GearRow(@"Glove\01082310.img", null, true),
        new GearRow(@"Glove\01082849.img", null, true),
        new GearRow(@"Glove\01082777.img", null, true),
        new GearRow(@"Glove\01082779.img", null, true),
        new GearRow(@"Glove\01082744.img", null, true),
        new GearRow(@"Glove\01082668.img", null, true),
        new GearRow(@"Glove\01082667.img", null, true),
        new GearRow(@"Glove\01082666.img", null, true),
        new GearRow(@"Glove\01082641.img", null, true),
        new GearRow(@"Glove\01082624.img", null, true),
        new GearRow(@"Glove\01082623.img", null, true),
        new GearRow(@"Glove\01082527.img", null, true),
        new GearRow(@"Glove\01082520.img", null, true),
        new GearRow(@"Glove\01082519.img", null, true),
        new GearRow(@"Glove\01082511.img", null, true),
        new GearRow(@"Glove\01082500.img", null, true),
        new GearRow(@"Glove\01082448.img", null, true),
        new GearRow(@"Glove\01081014.img", null, true),
        new GearRow(@"Glove\01080008.img", null, true),
        new GearRow(@"Glove\01082977.img", null, true),
        new GearRow(@"Glove\01082975.img", null, true),
        new GearRow(@"Glove\01082973.img", null, true),
        new GearRow(@"Glove\01082972.img", null, true),
        new GearRow(@"Glove\01082971.img", null, true),
        new GearRow(@"Glove\01082891.img", null, true),
        new GearRow(@"Glove\01082890.img", null, true),
        new GearRow(@"Glove\01082888.img", null, true),
        new GearRow(@"Glove\01082887.img", null, true),
        new GearRow(@"Glove\01082886.img", null, true),
        new GearRow(@"Glove\01082882.img", null, true),
        new GearRow(@"Glove\01082881.img", null, true),
        new GearRow(@"Glove\01082880.img", null, true),
        new GearRow(@"Glove\01082879.img", null, true),
        new GearRow(@"Glove\01082878.img", null, true),
        new GearRow(@"Glove\01082877.img", null, true),
        new GearRow(@"Glove\01082876.img", null, true),
        new GearRow(@"Glove\01082853.img", null, true),
        new GearRow(@"Glove\01082852.img", null, true),
        new GearRow(@"Glove\01082847.img", null, true),
        new GearRow(@"Glove\01082846.img", null, true),
        new GearRow(@"Glove\01082845.img", null, true),
        new GearRow(@"Glove\01082843.img", null, true),
        new GearRow(@"Glove\01082840.img", null, true),
        new GearRow(@"Glove\01082839.img", null, true),
        new GearRow(@"Glove\01082838.img", null, true),
        new GearRow(@"Glove\01082837.img", null, true),
        new GearRow(@"Glove\01082836.img", null, true),
        new GearRow(@"Glove\01082835.img", null, true),
        new GearRow(@"Glove\01082834.img", null, true),
        new GearRow(@"Glove\01082828.img", null, true),
        new GearRow(@"Glove\01082827.img", null, true),
        new GearRow(@"Glove\01082826.img", null, true),
        new GearRow(@"Glove\01082825.img", null, true),
        new GearRow(@"Glove\01082824.img", null, true),
        new GearRow(@"Glove\01082821.img", null, true),
        new GearRow(@"Glove\01082820.img", null, true),
        new GearRow(@"Glove\01082819.img", null, true),
        new GearRow(@"Glove\01082813.img", null, true),
        new GearRow(@"Glove\01082812.img", null, true),
        new GearRow(@"Glove\01082811.img", null, true),
        new GearRow(@"Glove\01082810.img", null, true),
        new GearRow(@"Glove\01082804.img", null, true),
        new GearRow(@"Glove\01082802.img", null, true),
        new GearRow(@"Glove\01082801.img", null, true),
        new GearRow(@"Glove\01082800.img", null, true),
        new GearRow(@"Glove\01082798.img", null, true),
        new GearRow(@"Glove\01082797.img", null, true),
        new GearRow(@"Glove\01082796.img", null, true),
        new GearRow(@"Glove\01082795.img", null, true),
        new GearRow(@"Glove\01082794.img", null, true),
        new GearRow(@"Glove\01082793.img", null, true),
        new GearRow(@"Glove\01082789.img", null, true),
        new GearRow(@"Glove\01082787.img", null, true),
        new GearRow(@"Glove\01082786.img", null, true),
        new GearRow(@"Glove\01082785.img", null, true),
        new GearRow(@"Glove\01082784.img", null, true),
        new GearRow(@"Glove\01082783.img", null, true),
        new GearRow(@"Glove\01082781.img", null, true),
        new GearRow(@"Glove\01082780.img", null, true),
        new GearRow(@"Glove\01082778.img", null, true),
        new GearRow(@"Glove\01082771.img", null, true),
        new GearRow(@"Glove\01082770.img", null, true),
        new GearRow(@"Glove\01082769.img", null, true),
        new GearRow(@"Glove\01082765.img", null, true),
        new GearRow(@"Glove\01082758.img", null, true),
        new GearRow(@"Glove\01082757.img", null, true),
        new GearRow(@"Glove\01082752.img", null, true),
        new GearRow(@"Glove\01082751.img", null, true),
        new GearRow(@"Glove\01082750.img", null, true),
        new GearRow(@"Glove\01082748.img", null, true),
        new GearRow(@"Glove\01082747.img", null, true),
        new GearRow(@"Glove\01082746.img", null, true),
        new GearRow(@"Glove\01082742.img", null, true),
        new GearRow(@"Glove\01082741.img", null, true),
        new GearRow(@"Glove\01082738.img", null, true),
        new GearRow(@"Glove\01082737.img", null, true),
        new GearRow(@"Glove\01082735.img", null, true),
        new GearRow(@"Accessory\01012913.img", null, true),
        new GearRow(@"Accessory\01012832.img", null, true),
        new GearRow(@"Accessory\01012809.img", null, true),
        new GearRow(@"Accessory\01012808.img", null, true),
        new GearRow(@"Accessory\01012801.img", null, true),
        new GearRow(@"Accessory\01012794.img", null, true),
        new GearRow(@"Accessory\01012684.img", null, true),
        new GearRow(@"Accessory\01022366.img", null, true),
        new GearRow(@"Accessory\01022365.img", null, true),
        new GearRow(@"Accessory\01022194.img", null, true),
        new GearRow(@"Accessory\01022184.img", null, true),
        new GearRow(@"Accessory\01022183.img", null, true),
        new GearRow(@"Accessory\01012938.img", null, true),
        new GearRow(@"Accessory\01012931.img", null, true),
        new GearRow(@"Accessory\01012930.img", null, true),
        new GearRow(@"Accessory\01012929.img", null, true),
        new GearRow(@"Accessory\01012928.img", null, true),
        new GearRow(@"Accessory\01012926.img", null, true),
        new GearRow(@"Accessory\01012920.img", null, true),
        new GearRow(@"Accessory\01012917.img", null, true),
        new GearRow(@"Accessory\01012916.img", null, true),
        new GearRow(@"Accessory\01012915.img", null, true),
        new GearRow(@"Accessory\01012914.img", null, true),
        new GearRow(@"Accessory\01012912.img", null, true),
        new GearRow(@"Accessory\01012910.img", null, true),
        new GearRow(@"Accessory\01012908.img", null, true),
        new GearRow(@"Accessory\01012907.img", null, true),
        new GearRow(@"Accessory\01012906.img", null, true),
        new GearRow(@"Accessory\01012905.img", null, true),
        new GearRow(@"Accessory\01012904.img", null, true),
        new GearRow(@"Accessory\01012903.img", null, true),
        new GearRow(@"Accessory\01022344.img", null, true),
        new GearRow(@"Accessory\01022341.img", null, true),
        new GearRow(@"Accessory\01022325.img", null, true),
        new GearRow(@"Accessory\01022274.img", null, true),
        new GearRow(@"Accessory\01022177.img", null, true),
        new GearRow(@"Accessory\01022173.img", null, true),
        new GearRow(@"Accessory\01022324.img", null, true),
        new GearRow(@"Accessory\01022323.img", null, true),
        new GearRow(@"Accessory\01022322.img", null, true),
        new GearRow(@"Accessory\01022304.img", null, true),
        new GearRow(@"Accessory\01032192.img", null, true),
        new GearRow(@"Accessory\01022394.img", null, true),
        new GearRow(@"Accessory\01022393.img", null, true),
        new GearRow(@"Accessory\01022392.img", null, true),
        new GearRow(@"Accessory\01022391.img", null, true),
        new GearRow(@"Accessory\01022390.img", null, true),
        new GearRow(@"Accessory\01022387.img", null, true),
        new GearRow(@"Accessory\01022385.img", null, true),
        new GearRow(@"Accessory\01022384.img", null, true),
        new GearRow(@"Accessory\01022381.img", null, true),
        new GearRow(@"Accessory\01022380.img", null, true),
        new GearRow(@"Accessory\01022379.img", null, true),
        new GearRow(@"Accessory\01022378.img", null, true),
        new GearRow(@"Accessory\01022377.img", null, true),
        new GearRow(@"Accessory\01022376.img", null, true),
        new GearRow(@"Accessory\01022374.img", null, true),
        new GearRow(@"Accessory\01022373.img", null, true),
        new GearRow(@"Accessory\01022372.img", null, true),
        new GearRow(@"Accessory\01022371.img", null, true),
        new GearRow(@"Accessory\01022367.img", null, true),
        new GearRow(@"Accessory\01022362.img", null, true),
        new GearRow(@"Accessory\01032333.img", null, true),
        new GearRow(@"Accessory\01033000.img", null, true),
        new GearRow(@"Accessory\01032373.img", null, true),
        new GearRow(@"Accessory\01032372.img", null, true),
        new GearRow(@"Accessory\01032370.img", null, true),
        new GearRow(@"Accessory\01032369.img", null, true),
        new GearRow(@"Accessory\01032368.img", null, true),
        new GearRow(@"Accessory\01032367.img", null, true),
        new GearRow(@"Accessory\01032364.img", null, true),
        new GearRow(@"Accessory\01032363.img", null, true),
        new GearRow(@"Accessory\01032362.img", null, true),
        new GearRow(@"Accessory\01032360.img", null, true),
        new GearRow(@"Accessory\01032356.img", null, true),
        new GearRow(@"Accessory\01032355.img", null, true),
        new GearRow(@"Accessory\01032350.img", null, true),
        new GearRow(@"Accessory\01032349.img", null, true),
        new GearRow(@"Accessory\01032347.img", null, true),
        new GearRow(@"Accessory\01032346.img", null, true),
        new GearRow(@"Accessory\01032345.img", null, true),
        new GearRow(@"Accessory\01032344.img", null, true),
        new GearRow(@"Accessory\01032341.img", null, true),
        new GearRow(@"Accessory\01032338.img", null, true),
        new GearRow(@"Accessory\01032335.img", null, true),
        new GearRow(@"Accessory\01032334.img", null, true),
        new GearRow(@"Accessory\01032332.img", null, true),
        new GearRow(@"Accessory\01032329.img", null, true),
        new GearRow(@"Accessory\01032327.img", null, true),
        new GearRow(@"Accessory\01032322.img", null, true),
        new GearRow(@"Accessory\01032321.img", null, true),
        new GearRow(@"Accessory\01032320.img", null, true),
        new GearRow(@"Accessory\01032315.img", null, true),
        new GearRow(@"Accessory\01032264.img", null, true),
        // The gear of the two shops (Sid 11000, Pan 21000).
        new GearRow(@"Weapon\01302007.img", BeginnerSword, true),
        new GearRow(@"Weapon\01302005.img", BeginnerSword, true),
        new GearRow(@"Weapon\01302004.img", BeginnerSword, true),
        new GearRow(@"Weapon\01302015.img", BeginnerSword, true),
        new GearRow(@"Coat\01040015.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040007.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040012.img", BeginnerLongcoat, true),
        new GearRow(@"Coat\01040022.img", BeginnerLongcoat, true),
        // The extended art slots. Hats, gloves, capes, shields, face, eye and
        // earring accessories carry doll art. Pendant, belt, medal, pocket,
        // badge and shoulder have icon-only items in this WZ version; they
        // still get item defs so their boxes can show the icon.
        new GearRow(@"Cap\01000025.img", null, true),
        new GearRow(@"Glove\01082000.img", null, true),
        new GearRow(@"Cape\01103725.img", null, true),
        new GearRow(@"Shield\01092003.img", null, true),
        new GearRow(@"Accessory\01012091.img", null, true),
        new GearRow(@"Accessory\01022271.img", null, true),
        new GearRow(@"Accessory\01032020.img", null, true),
        // Two items exported before the roster was pinned down; their export stays.
        new GearRow(@"Accessory\01032001.img", null, true),
        new GearRow(@"Cape\01102079.img", null, true),
        new GearRow(@"Accessory\01122013.img", null, false),
        new GearRow(@"Accessory\01132017.img", null, false),
        new GearRow(@"Accessory\01140002.img", null, false),
        new GearRow(@"Accessory\01162000.img", null, false),
        new GearRow(@"Accessory\01182000.img", null, false),
        new GearRow(@"Accessory\01152196.img", null, false),
        // The emblem and the heart of T-20261208115319: icon-only, so the two new boxes can show a piece.
        new GearRow(@"Accessory\01190301.img", null, false),
        new GearRow(@"Android\01672079.img", null, false),
        // The rest of the starter pieces of T-20261208115323: the medal, the secondary weapon (a shield, so it has doll art)
        // and the badge. The medal's price node says 0 (a free piece: a price of 0 passes, a missing price node does not).
        new GearRow(@"Accessory\01142100.img", null, false),
        new GearRow(@"Accessory\01142500.img", null, false),
        new GearRow(@"Accessory\01142922.img", null, false),
        new GearRow(@"Shield\01092089.img", null, true),
        new GearRow(@"Accessory\01182306.img", null, false),
        // The Red Beryl Totem Set of T-20261208121122, icon-only: the three totems a new character wears (the totem window).
        new GearRow(@"Totem\01202326.img", null, false),
        new GearRow(@"Totem\01202327.img", null, false),
        new GearRow(@"Totem\01202328.img", null, false),
    };

    // Coupons needed by saves even when not sold: the icon node they link to.
    private static readonly (int Id, int IconId)[] CashCoupons =
    {
        (ItemData.HairCoupon, 5157053),
        (ItemData.HairCouponAlt, 5157053),
        (ItemData.FaceCoupon, 5158018),
        (ItemData.FaceCouponAlt, 5158018),
        (5158006, 5158018), // Confused Look (F) was delisted as a duplicate of 20050.
    };

    // The wearable ids: the export log and the manifest both print them.
    private static IEnumerable<int> GearIds => Gears.Select(g => int.Parse(ImgId(g.gear)));

    private static bool ExportCashCoupons(WzRoot item, WzRoot str, string outDir)
    {
        foreach ((int id, int iconId) in CashCoupons)
        {
            string name = str.Find($@"Cash.img\{id}\name")?.GetValueEx<string>("") ?? "";
            if (name == "")
            {
                Console.WriteLine($"cash coupon {id} has no String name");
                return false;
            }
            // The coupons are picked by the cosmetic they give, not by
            // the String name: the labels are not reliable.
            int expected = id switch
            {
                ItemData.HairCoupon => ItemData.DefaultHair,
                ItemData.HairCouponAlt => ItemData.AltHair,
                ItemData.FaceCoupon => ItemData.DefaultFace,
                ItemData.FaceCouponAlt => ItemData.AltFace,
                5158006 => 21048,
                _ => 0, // a new coupon needs its own expected cosmetic
            };
            int cosmetic = Int(item.Find($"Cash/0515.img/{id:D8}/spec"), "cosmetic");
            if (cosmetic != expected)
            {
                Console.WriteLine($"cash coupon {id} gives cosmetic {cosmetic}, expected {expected}");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"cashitem/{id}.png",
                Desc = CleanDesc(str.Find($@"Cash.img\{id}\desc")?.GetValueEx<string>("") ?? "",
                    id is ItemData.HairCoupon or ItemData.HairCouponAlt ? "hair" : "face"),
                Cash = true,
                Cosmetic = cosmetic,
                IconW = UiPng.Width(item, "Item", $"Cash/0515.img/{iconId.ToString("D8")}/info/icon"),
            };
            if (data.IconW <= 0)
            {
                Console.WriteLine($"cash coupon {id} has no icon width");
                return false;
            }
            if (!UiPng.Save(item, "Item", $"Cash/0515.img/{iconId.ToString("D8")}/info/icon", Path.Combine(outDir, "cashitem", $"{id}.png")))
                return false;
            WriteJson(Path.Combine(outDir, "cashitem", $"{id}.json"), data);
        }
        Console.WriteLine($"cash coupons: {string.Join(" ", CashCoupons.Select(c => c.Id))}");
        return true;
    }

    private static string CleanDesc(string raw, string cosmetic)
    {
        string s = raw.Replace("\\n", "\n");
        s = Regex.Replace(s, "#cosmetic_[^#]+#", cosmetic);
        s = s.Replace("#c", "").Replace("#b", "").Replace("#e", "").Replace("#r", "").Replace("#n", "").Replace("#k", "");
        return s.Replace("#", "");
    }

    // The four ground meso tiers: Item/Special/0900.img, iconRaw frame 0.
    // The client picks the tier from the amount and draws by the WZ origin.
    private static bool ExportMesoIcons(WzRoot item, string outDir)
    {
        foreach (int id in MesoArt.Ids)
        {
            string key = id.ToString("D8");
            if (!UiPng.Save(item, "Item", $"Special/0900.img/{key}/iconRaw/0",
                    Path.Combine(outDir, "item", $"meso_{key}.png")))
                return false;
        }
        Console.WriteLine($"meso icons: {string.Join(" ", MesoArt.Ids)}");
        return true;
    }

    // The potions of lists/potions.json. Heals come from the WZ spec node;
    // icons are the info/icon canvases (_outlink to _Canvas).
    private static bool ExportPotions(WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in PotionIds)
            if (!ExportPotion(item, str, outDir, id)) return false;
        Console.WriteLine($"potions: {string.Join(" ", PotionIds)}");
        return true;
    }

    // The ETC items below (today only Eye of Fire): name and description are
    // the Etc string nodes, the icon the info/icon canvas.
    private static bool ExportEtcItems(WzRoot item, WzRoot str, string outDir, HashSet<int>? onlyIds = null)
    {
        foreach (int id in EtcItemIds)
        {
            if (onlyIds != null && !onlyIds.Contains(id)) continue;
            string key = id.ToString("D8");
            string path = $"Etc/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            if (info == null)
            {
                Console.WriteLine($"etc item {id} has no info");
                return false;
            }
            string name = str.Find($@"Etc.img\Etc\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Etc.img\Etc\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconWidth = UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconWidth <= 0)
            {
                Console.WriteLine($"etc item {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Price = Int(info, "price"),
                Desc = desc,
                IconW = iconWidth,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image))) return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"etc items: {string.Join(" ", EtcItemIds)}");
        return true;
    }

    private static bool ExportPotion(WzRoot item, WzRoot str, string outDir, int id)
    {
        string key = id.ToString("D8"); // 02000000
        var node = item.Find($"Consume/0200.img/{key}");
        if (node == null)
        {
            Console.WriteLine($"potion {id} not found");
            return false;
        }
        var spec = node.Nodes["spec"];
        if (spec == null)
        {
            Console.WriteLine($"potion {id} has no spec");
            return false;
        }
        var pinfo = node.Nodes["info"];
        if (pinfo == null)
        {
            Console.WriteLine($"potion {id} has no info");
            return false;
        }
        string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
        if (name == "")
        {
            Console.WriteLine($"potion {id} has no String name");
            return false;
        }
        long? price = PriceOf(pinfo);
        string icon = $"Consume/0200.img/{key}/info/icon";
        int iconWidth = UiPng.Width(item, "Item", icon);
        var data = new ItemData
        {
            ItemId = id,
            Name = name,
            Image = $"item/{id}.png",
            Hp = Int(spec, "hp"),
            Mp = Int(spec, "mp"),
            HpR = Int(spec, "hpR"),
            MpR = Int(spec, "mpR"),
            Price = price ?? 0, // PriceMissing below stops a missing node
            Desc = id == ItemData.PowerElixir
                ? $"Restores {Int(spec, "hpR")}% HP and {Int(spec, "mpR")}% MP. Recovers up to 999,999 of each per use."
                : (str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "").Replace("\\n", "\n"),
            IconW = iconWidth,
        };
        if (PriceMissing(price, false, false))
        {
            Console.WriteLine($"potion {id} has no price node");
            return false;
        }
        if (data.IconW <= 0)
        {
            Console.WriteLine($"potion {id} has no icon width");
            return false;
        }
        if (data.Hp <= 0 && data.Mp <= 0 && data.HpR <= 0 && data.MpR <= 0)
        {
            Console.WriteLine($"potion {id} restores no HP or MP " +
                $"(take it out of MushTown.Exporter/Export/lists/potions.json)");
            return false;
        }
        string iconOut = Path.Combine(outDir, data.Image);
        if (!UiPng.Save(item, "Item", icon, iconOut)) return false;
        WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        return true;
    }

    // The V point items of lists/vstones.json: the gemstones (Etc/VCore.img coreGemstone) that give V points, 15 item ids in 7 groups (Nodestone 1, Amazing and Skill 2, Experience 3,
    // Mirror World 5, Mitra's 15, Ultimate 54). VPoints is the vPoint of the group that lists the id, OpenCore its openCore (the common node the first use unlocks: Amazing Rope Lift,
    // Mirror World True Arachnid Reflection, Mitra's Solar Crest; the first two nodes are open from the start in this game, only the last two need the gem, see VNode.GemOnly) and
    // GemAnim its animationID (the open animation: ani, ani1, ani2 or ani3); the name, text and icon are the item's own WZ nodes. The tooltip keeps the WZ text as it is.
    // Mapae and Roro (vPoint 0, special nodes) are not in the list.
    private static bool ExportVStones(WzRoot etc, WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in VStoneIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            var gem = etc.Find("VCore.img/coreGemstone")?.Nodes
                .FirstOrDefault(g => g.Nodes["id"]?.Nodes.Any(n => Convert.ToInt32(n.Value) == id) == true);
            if (info == null || gem == null || Int(gem, "vPoint") <= 0)
            {
                Console.WriteLine($"V stone {id} has no info, or is not a coreGemstone with vPoint");
                return false;
            }
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Price = Int(info, "price"),
                VPoints = Int(gem, "vPoint"),
                OpenCore = Int(gem, "openCore", 0),
                GemAnim = Int(gem, "animationID", 0),
                Desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", ""),
                IconW = UiPng.Width(item, "Item", $"{path}/info/icon"),
            };
            if (name == "" || data.IconW <= 0)
            {
                Console.WriteLine($"V stone {id} has no name or no icon width");
                return false;
            }
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"v stones: {string.Join(" ", VStoneIds)}");
        return true;
    }

    // The Medals of Honor of lists/honor.json (T-20261210111044): Item.wz Consume, runOnPickup items. HonorExp is the list's number (the WZ has none); the name, text and icon are the item's own WZ nodes.
    private static bool ExportHonorMedals(WzRoot item, WzRoot str, string outDir)
    {
        foreach (var (id, honor) in HonorMedals)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                HonorExp = honor,
                Desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", ""),
                IconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon"),
            };
            if (name == "" || data.IconW <= 0 || honor <= 0)
            {
                Console.WriteLine($"medal {id} has no name, no icon width or no honor number");
                return false;
            }
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"medals: {string.Join(" ", HonorMedals.Keys)}");
        return true;
    }

    // One def + icon per wearable gear: Slot, bonuses and reqLevel come from
    // the img's info node. v1 ships only all-supported stats: any other inc*
    // fails loud (a half-working item must never sneak in); pose/sfx/tuc
    // sit unused by design (ItemData documents the rules).
    // ReadEquips checks every row before the doll bake (a bad pairing must
    // not bake wrong art); WriteEquips writes the defs after it (a failed
    // bake must not leave a def whose art is missing).
    private sealed record EquipExport(string Gear, ItemData Data, string Icon, List<(string Path, Wz_Png Png)> EffectImages);

    private static int IntOrStr(Wz_Node parent, string name, int fallback = 0)
    {
        var n = parent.Nodes[name];
        if (n?.Value == null) return fallback;
        if (n.Value is string s) return int.TryParse(s, out int v) ? v : fallback;
        return n.GetValueEx(fallback);
    }

    private static (MoveEffectDef Def, List<(string Path, Wz_Png Png)> Images)? ReadMoveEffect(WzRoot baseRoot, WzRoot effectRoot, Wz_Node effInfo, int itemId)
    {
        string path = Str(effInfo, "path");
        if (string.IsNullOrWhiteSpace(path))
        {
            Console.WriteLine($"equip {itemId} info/effect has no path");
            return null;
        }
        const string prefix = "Effect/";
        string relPath = path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path[prefix.Length..] : path;
        var rootNode = effectRoot.Find(relPath.Replace('/', '\\'));
        if (rootNode == null)
        {
            Console.WriteLine($"equip {itemId} info/effect path not found: {path}");
            return null;
        }
        string effKey = relPath.Split('/', '\\').Last(s => s.Length > 0);
        var def = new MoveEffectDef
        {
            Path = path,
            GenOnMove = IntOrStr(effInfo, "genOnMove") != 0,
            Follow = IntOrStr(effInfo, "follow") != 0,
            Left = IntOrStr(effInfo, "left"),
            Top = IntOrStr(effInfo, "top"),
            Right = IntOrStr(effInfo, "right"),
            Bottom = IntOrStr(effInfo, "bottom"),
            Dx = IntOrStr(effInfo, "dx"),
            Dy = IntOrStr(effInfo, "dy"),
            Delay = IntOrStr(effInfo, "delay", 1200),
            Interval = IntOrStr(effInfo, "interval", 100),
            Z = IntOrStr(effInfo, "z", -1),
        };
        var images = new List<(string, Wz_Png)>();
        var groupNodes = rootNode.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)).ToList();
        foreach (var gNode in groupNodes)
        {
            var resolvedGroup = WzNodeUtil.ResolveUol(gNode);
            if (resolvedGroup == null) continue;
            var group = new MoveEffectGroup();
            var frameNodes = resolvedGroup.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)).ToList();
            foreach (var fNode in frameNodes)
            {
                var resolved = WzNodeUtil.ResolveUol(fNode);
                if (resolved == null)
                {
                    Console.WriteLine($"equip {itemId} effect {path}/{gNode.Text}/{fNode.Text}: dangling uol");
                    return null;
                }
                var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, resolved);
                if (png == null)
                {
                    Console.WriteLine($"equip {itemId} effect {path}/{gNode.Text}/{fNode.Text}: missing canvas");
                    return null;
                }
                string img = $"chara/eff/{effKey}/{gNode.Text}_{fNode.Text}.png";
                images.Add((img, png));
                group.Frames.Add(new MoveEffectFrame
                {
                    Image = img,
                    Ox = origin?.X ?? 0,
                    Oy = origin?.Y ?? 0,
                    Delay = Math.Max(1, IntOrStr(resolved, "delay", 100)),
                    A0 = Math.Clamp(IntOrStr(resolved, "a0", 255), 0, 255),
                    A1 = Math.Clamp(IntOrStr(resolved, "a1", 255), 0, 255),
                });
            }
            if (group.Frames.Count > 0) def.Groups.Add(group);
        }
        if (def.Groups.Count == 0)
        {
            Console.WriteLine($"equip {itemId} effect {path} has no frames");
            return null;
        }
        return (def, images);
    }

    private static bool ExportGolluxItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var onlyEquips = new HashSet<int>(GolluxItemIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null || !WriteEquips(equips, chara, outDir, saved)) return false;
        return ExportEtcItems(item, str, outDir, new HashSet<int> { ItemData.GolluxCoin });
    }

    // Exports CRA Set 248 magician gear (with doll art), boss hats, consume pieces (2434584..2434587),
    // and ETC drops (4021031 Twisted Time, 4310064/4310065 Yggdrasil Runes).
    private static bool ExportCraItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var onlyEquips = new HashSet<int>(CraEquipIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null) return false;
        foreach (GearRow row in Gears)
        {
            if (!row.art || !onlyEquips.Contains(int.Parse(ImgId(row.gear)))) continue;
            foreach (string action in Net.Actions)
                if (!ExportCharacter(baseRoot, chara, outDir, action, gear: row.gear, gearBeginner: row.beginner, gearGroup: row.group, effectRoot: effect))
                    return false;
        }
        if (!WriteEquips(equips, chara, outDir, saved)) return false;
        if (!ExportCraPieces(item, str, outDir)) return false;
        return ExportEtcItems(item, str, outDir, new HashSet<int> { 4021031, 4310064, 4310065 });
    }

    private static bool ExportCraPieces(WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in CraData.PieceIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"CRA piece {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"CRA pieces: {string.Join(" ", CraData.PieceIds)}");
        return true;
    }

    // Exports Cygnus Set 26 Dragon Tail Magician gear + Pieces (2434589 Darkness, 2434588 Ruin).
    private static bool ExportCygnusItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var onlyEquips = new HashSet<int>(CygnusEquipIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null) return false;
        foreach (GearRow row in Gears)
        {
            if (!row.art || !onlyEquips.Contains(int.Parse(ImgId(row.gear)))) continue;
            foreach (string action in Net.Actions)
                if (!ExportCharacter(baseRoot, chara, outDir, action, gear: row.gear, gearBeginner: row.beginner, gearGroup: row.group, effectRoot: effect))
                    return false;
        }
        if (!WriteEquips(equips, chara, outDir, saved)) return false;
        return ExportCygnusPieces(item, str, outDir);
    }

    private static bool ExportCygnusPieces(WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in CygnusData.PieceIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"Cygnus piece {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"Cygnus pieces: {string.Join(" ", CygnusData.PieceIds)}");
        foreach (int id in CygnusData.DropEtcIds)
        {
            string key = id.ToString("D8");
            string path = $"Etc/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Etc.img\Etc\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Etc.img\Etc\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"Cygnus etc {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"Cygnus etc: {string.Join(" ", CygnusData.DropEtcIds)}");
        return true;
    }

    // Exports Princess No Sengoku Treasure Set 473 gear, Lv140 Magician secondaries, drops, and Captivating Fragment 2630594 (PNO-5).
    private static bool ExportPrincessNoItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var onlyEquips = new HashSet<int>(PrincessNoData.EquipIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null) return false;
        if (!WriteEquips(equips, chara, outDir, saved)) return false;
        return ExportPrincessNoConsumables(item, str, outDir);
    }

    private static bool ExportPrincessNoConsumables(WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in PrincessNoData.DropConsumeIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"Princess No consume {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"Princess No consume: {string.Join(" ", PrincessNoData.DropConsumeIds)}");
        foreach (int id in PrincessNoData.DropEtcIds)
        {
            string key = id.ToString("D8");
            string path = $"Etc/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Etc.img\Etc\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Etc.img\Etc\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"Princess No etc {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"Princess No etc: {string.Join(" ", PrincessNoData.DropEtcIds)}");
        return true;
    }

    // Exports Chaos Pink Bean drops (1162025 pocket, 1132272 belt, 1022232 eye, 1003621 hat, 1052526 suit) and Soul Shard 2431661 (CPB-4).
    private static bool ExportPinkBeanItems(WzRoot baseRoot, WzRoot str, string outDir, HashSet<string> saved)
    {
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var effect = WzRoot.LoadCategory(ExporterPaths.DataDir, "Effect");
        var onlyEquips = new HashSet<int>(PinkBeanData.EquipIds);
        var equips = ReadEquips(chara, str, baseRoot, effect, onlyEquips);
        if (equips == null) return false;
        foreach (GearRow row in Gears)
        {
            if (!row.art || !onlyEquips.Contains(int.Parse(ImgId(row.gear)))) continue;
            foreach (string action in Net.Actions)
                if (!ExportCharacter(baseRoot, chara, outDir, action, gear: row.gear, gearBeginner: row.beginner, gearGroup: row.group, effectRoot: effect))
                    return false;
        }
        if (!WriteEquips(equips, chara, outDir, saved)) return false;
        return ExportPinkBeanConsumables(item, str, outDir);
    }

    private static bool ExportPinkBeanConsumables(WzRoot item, WzRoot str, string outDir)
    {
        foreach (int id in PinkBeanData.DropConsumeIds)
        {
            string key = id.ToString("D8");
            string path = $"Consume/{key[..4]}.img/{key}";
            var info = item.Find($"{path}/info");
            string name = str.Find($@"Consume.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Consume.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = info == null ? 0 : UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"Pink Bean consume {id} has no name or no icon width");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Desc = desc,
                IconW = iconW,
            };
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"Pink Bean consume: {string.Join(" ", PinkBeanData.DropConsumeIds)}");
        return true;
    }

    private static List<EquipExport>? ReadEquips(WzRoot chara, WzRoot str, WzRoot baseRoot, WzRoot effectRoot, HashSet<int>? onlyIds = null)
    {
        var defs = new List<EquipExport>();
        foreach (GearRow row in Gears)
        {
            int id = int.Parse(ImgId(row.gear));
            if (onlyIds != null && !onlyIds.Contains(id)) continue;
            var info = chara.Find($@"{row.gear}\info");
            if (info == null)
            {
                Console.WriteLine($"equip {id} has no info");
                return null;
            }
            foreach (Wz_Node c in info.Nodes)
            {
                // Demo icon rows only need the icon; their combat stats are
                // not part of the v1 gear model.
                if (c.Text.StartsWith("inc") && c.Text is not ("incPAD" or "incPDD" or "incSTR" or "incDEX" or "incMHP" or "incMMP" or "incINT" or "incLUK" or "incMAD" or "incMDD" or "incACC" or "incEVA" or "incSpeed" or "incJump" or "incARC" or "incAUT" or "incMHPr" or "incMMPr" or "incCraft") &&
                    !ItemData.DemoSlotGear.Contains(id))
                {
                    Console.WriteLine($"equip {id} has unsupported stat {c.Text}");
                    return null;
                }
            }
            string cat = NameShelf(row.gear.Split('\\')[0]); // Coat/Weapon/Ring: the Eqp.img shelf matches the Character folder
            string name = str.Find($@"Eqp.img\Eqp\{cat}\{id}\name")?.GetValueEx<string>("") ?? "";
            if (name == "")
            {
                Console.WriteLine($"equip {id} has no String name");
                return null;
            }
            // These transparent items share the hat or face islot in WZ.
            string slot = id switch
            {
                1022048 => "Ay",
                1082102 => "Gv",
                ItemData.TransparentShoes => "So",
                1102039 => "Sr",
                _ => EquipSlots.SlotOf(id, Str(info, "islot")),
            };
            if (slot == "")
            {
                Console.WriteLine($"equip {id} has no slot");
                return null;
            }
            if (ItemCategory.Of(id, slot) == null)
            {
                Console.WriteLine($"equip {id} has no tooltip category (slot {slot}): add it to ItemCategory");
                return null;
            }
            // Cash gear often ships only iconRaw; the ordinary gear has icon.
            string icon = info.Nodes["icon"] != null ? "info/icon" : "info/iconRaw";
            int tag = Int(info, "nameTag");
            long? price = PriceOf(info);
            if (!EquipSlots.KnownSlots.Contains(slot))
            {
                Console.WriteLine($"equip {id} has slot {slot}, which the doll does not know");
                return null;
            }
            if (row.art)
            {
                if (row.beginner != null &&
                    (!ItemData.BeginnerImgs.TryGetValue(slot, out string? part) || part != ImgId(row.beginner)))
                {
                    Console.WriteLine($"equip {id} pairs {ImgId(row.beginner)} with slot {slot}, " +
                        $"which replaces {ItemData.BeginnerImgs.GetValueOrDefault(slot, "nothing")}");
                    return null;
                }
            }
            else if (slot == "Ri" && tag != 0 && !NameTagNodes.Contains(tag)) // 0 = no plate (a chat ring); else the boot loads the plate by this node
            {
                Console.WriteLine($"equip {id} is a ring with no exported name tag ({tag})");
                return null;
            }
            bool dummy = id == ItemData.UnimplementedWeapon; // its art, stats and job are the WZ sword's; its name and text say it is not made
            var data = new ItemData
            {
                ItemId = id,
                Name = dummy ? "未实现" : name,
                Image = $"item/{id}.png",
                Desc = dummy ? "未实现" : CleanDesc(str.Find($@"Eqp.img\Eqp\{cat}\{id}\desc")?.GetValueEx<string>("") ?? "", ""),
                Slot = slot,
                Atk = Int(info, "incPAD"),
                Attack = Int(info, "attack", 1),
                AttackSpeed = Int(info, "attackSpeed"),
                Def = Int(info, "incPDD"),
                Str = Int(info, "incSTR"),
                Dex = Int(info, "incDEX"),
                Int = Int(info, "incINT"),
                Luk = Int(info, "incLUK"),
                Mad = Int(info, "incMAD"),
                Mdd = Int(info, "incMDD"),
                Acc = Int(info, "incACC"),
                Eva = Int(info, "incEVA"),
                Speed = Int(info, "incSpeed"),
                Jump = Int(info, "incJump"),
                ReqJob = Int(info, "reqJob"),
                ReqStr = Int(info, "reqSTR"),
                ReqDex = Int(info, "reqDEX"),
                ReqInt = Int(info, "reqINT"),
                ReqLuk = Int(info, "reqLUK"),
                SetId = SetIds.Contains(Int(info, "setItemID")) ? Int(info, "setItemID") : 0, // only the supported sets (ExportSet.cs)
                Category = ItemCategory.Of(id, slot) ?? "",
                MaxHp = Int(info, "incMHP"),
                MaxMp = Int(info, "incMMP"),
                MaxHpPct = Int(info, "incMHPr"),
                MaxMpPct = Int(info, "incMMPr"),
                BossPct = Int(info, "bdR"),
                IedPct = Int(info, "imdR"),
                Arc = Int(info, "incARC"),
                Aut = Int(info, "incAUT"),
                Price = price ?? 0, // PriceMissing below stops a missing node
                NoPotential = Int(info, "noPotential") != 0,
                FixedPotential = Int(info, "fixedPotential") != 0,
                ReqLevel = Int(info, "reqLevel"),
                NameTag = tag,
                MedalTag = Int(info, "medalTag"),
                ChatBalloon = Int(info, "chatBalloon"),
                HasArt = row.art,
                Cash = Int(info, "cash") != 0,
                IconW = UiPng.Width(chara, "Character", $@"{row.gear}\{icon}"),
            };
            if (PriceMissing(price, data.Cash, row.noPriceNode)) // every piece but cash gear says its price (0 = free)
            {
                Console.WriteLine($"equip {id} has no price node");
                return null;
            }
            if (data.IconW <= 0)
            {
                Console.WriteLine($"equip {id} has no icon width");
                return null;
            }
            if (data.ChatBalloon != 0 && !Export.BalloonStyles.Contains(data.ChatBalloon))
            {
                Console.WriteLine($"equip {id} wants balloon style {data.ChatBalloon}, which the chat export does not write");
                return null;
            }
            List<(string Path, Wz_Png Png)> effectImages = new();
            if (info.Nodes["effect"] is { } effInfo)
            {
                var eff = ReadMoveEffect(baseRoot, effectRoot, effInfo, id);
                if (eff == null) return null;
                data.MoveEffect = eff.Value.Def;
                effectImages = eff.Value.Images;
            }
            defs.Add(new EquipExport(row.gear, data, icon, effectImages));
        }
        return defs;
    }

    // The six Arcane Symbols (T-20261114000523): Character.wz/ArcaneForce, not Item.wz. Arc is info/incARC at level 1 (the
    // growth is ArcaneSymbol's formula); the name and text are the Eqp ones. They are USE-bag items until the ARC window
    // (T-20261114000522) equips them.
    private static bool ExportSymbols(WzRoot chara, WzRoot str, string outDir)
    {
        foreach (int id in ArcaneSymbol.ItemIds)
        {
            string key = id.ToString("D8"); // 01712001
            string path = $"ArcaneForce/{key}.img";
            var info = chara.Find($"{path}/info");
            if (info == null)
            {
                Console.WriteLine($"symbol {id} has no info");
                return false;
            }
            string name = str.Find($@"Eqp.img\Eqp\ArcaneForce\{id}\name")?.GetValueEx<string>("") ?? "";
            if (name == "")
            {
                Console.WriteLine($"symbol {id} has no String name");
                return false;
            }
            var data = new ItemData
            {
                ItemId = id,
                Name = name,
                Image = $"item/{id}.png",
                Price = Int(info, "price"),
                ReqLevel = Int(info, "reqLevel"),
                Arc = Int(info, "incARC"),
                Desc = CleanDesc(str.Find($@"Eqp.img\Eqp\ArcaneForce\{id}\desc")?.GetValueEx<string>("") ?? "", "").Replace("\\r", ""),
                IconW = UiPng.Width(chara, "Character", $"{path}/info/icon"),
            };
            if (data.Arc <= 0 || data.Price <= 0 || data.IconW <= 0)
            {
                Console.WriteLine($"symbol {id} has bad numbers (arc {data.Arc}, price {data.Price}, icon {data.IconW})");
                return false;
            }
            if (!UiPng.Save(chara, "Character", $"{path}/info/icon", Path.Combine(outDir, data.Image)))
                return false;
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), data);
        }
        Console.WriteLine($"symbols: {string.Join(" ", ArcaneSymbol.ItemIds)}");
        return true;
    }

    private static bool WriteEquips(List<EquipExport> defs, WzRoot chara, string outDir, HashSet<string> saved)
    {
        foreach (var entry in defs)
        {
            if (!UiPng.Save(chara, "Character", $@"{entry.Gear}\{entry.Icon}", Path.Combine(outDir, entry.Data.Image)))
                return false;
            foreach (var (path, png) in entry.EffectImages)
                SaveOnce(png, Path.Combine(outDir, path), saved);
            WriteJson(Path.Combine(outDir, "item", $"{entry.Data.ItemId}.json"), entry.Data);
        }
        Console.WriteLine($"equips: {string.Join(" ", GearIds)}");
        return true;
    }
}
