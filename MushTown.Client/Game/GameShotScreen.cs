using Microsoft.Xna.Framework;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// The --screen poses of a shot: the demo save and what each screen shows (InitializeMenu calls this for every shot). The skill poses are in GameShot.cs.
public partial class MushTownGame
{
    // Every shot rides on the demo save: the HUD, the name plate and the panels read it. Poses the screen that --screen names.
    private void InitializeShotScreen(string? shotScreen)
    {
        _store = DemoStore(_shot.Skin ?? 0);
        _saveSlot = 0;
        _save = _store.Saves[0];
        // What each --screen poses (the options and the shots Program.cs already describes are not repeated):
        //   stat poses the character info window, stat2 its second page; stat200 poses a character fresh from the
        //     create page (level 200); --job picks its class (default 210), stat/stat2/skill take --job too, so the
        //     demo plays that class (look at a mage's attack speed, or a job's skill pages).
        //   --job on a game pose shot (--hit, --skill, --hurt; no --screen) poses a fresh level 200 character of that class, in the
        //     starter kit, like stat200 (the demo is level 7: a Fire/Poison cast on a level 200 mob would do 1 damage).
        //     --skill with a WZ skill (Energy Bolt) follows --facing, lets --aiticks gather the mobs first and --weak
        //     marks them first (the cast is the last thing the shot does). A ball skill judges when its ball arrives:
        //     --flyms <ms> then runs the world that long after the cast. The cast effect starts at once; the ball
        //     appears at the body action's attack frame (Energy Bolt: 390 ms), then flies, explodes and shows numbers
        //     one server tick later. --recast <ms> (with --flyms) then casts again at the same mobs (never a crit, so
        //     the two casts look different) and runs the world that long: the second numbers start at the heads
        //     while the first are still up.
        //     --standoff <px> moves the caster away from the first mob (default 250): out of
        //     reach, the ball has no target. The big blue shape in front of the caster is the cast effect (WZ effect,
        //     16 frames x 60 ms = 960 ms), not a second ball.
        //   --teleport <dir> --at <x>[,<y>] (no --screen) poses a level 200 Fire/Poison character (--job 210) standing at feet x <x>,
        //     on the ground nearest below feet height <y> (default: the map's spawn height), the key of <dir> held, and casts
        //     Teleport that way through the real cast path (CastTeleport: the keys, the landing rules, the MP, the effect); the
        //     shot is the landing, with the effect posed at its fourth frame. --teleportpre stops before the cast. The camera stays
        //     where the pre shot has it, so the two shots show the move. --hold <ms> keeps the key held after the cast and lets the
        //     mover run that long (the character walks on, as with a real key held): it shows a wall stopping the walk. --teleportpre --hold walks
        //     with the key held and does not cast.
        //     --teleportfrom <rope|swing> starts the cast from a rope or ladder (the one at --at) or in the middle of a weapon swing.
        //   --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] (no --screen) poses a level 200 Fire/Poison character (--job 210) and
        //     plays Mana Wave through the Client's own check (UpdateManaWave) and the air state: boost = Up and Jump together on the
        //     ground, air = a jump, then Up and Jump together in the air, float = a boost, then Jump pressed again and held (the
        //     slow fall), release / timeout = the slow fall ended by letting Jump go / by the 5 s limit (the end effect shows).
        //     The shot is <ms> after the move starts; the feet height and speed are printed. See Program.cs.
        //   death poses the tombstone and ghost; --flyms gives the death age, --peer shows a remote death instead.
        //   etc poses the ETC bag with one Eye of Fire.
        //   fashionworn poses a world character wearing cash fashion. settings, settingsrates and settingseffects pose the settings pages.
        //   shop (with --talk) poses the shop.
        //   skill poses the skill window; skillscroll poses the beginner page scrolled to its end (needs --skilltab 0).
        //   minimap / minimapbig pose the small and the large layout; minimapnpc / minimapfilter add the NPC list
        //     or the filter. --hover on an NPC dot of the minimap shows that NPC's tip.
        //   worldmap poses the world map window: worldmapsearch with the search window, worldmapask the confirm box,
        //     worldmapcombo the open area list, worldmapworld the open world list, worldmapmaps the open map list,
        //     worldmaproot the Arcane River root page after Arcane River is picked in the first list.
        //     On worldmapsearch, a filename containing "rage" searches Rage; any other name searches "a".
        //   keyskills is the key window with Energy Bolt, Meditation, Flame Orb, Poison Breath, Explosion and Elemental Adaptation on the keys 2 to 7 and the four V skills on 8, 9, 0 and minus (the strip shows them too; Meditation is a passive that an old save may keep on a key):
        //     park --hover on a key of the keyboard or a cell of the strip to see the skill tooltip.
        //   keys poses the key window: quickedit has the Quick Slots button clicked and the Q cell picked, quickeditswap
        //     has W pressed on the Q cell (two cells swap keys), quickeditnocap has Backspace, CapsLock, right Shift,
        //     numpad 0 and the Windows key pressed on the first five cells (keys with no cap art: the cell draws the key name).
        //   menu poses the big MENU window; guide the GUIDE content window, guidecard the small GUIDE card.
        //   macro poses the skill window with the macro list (row 1 holds three skills, row 3 two); macrohold holds
        //     an active skill in the hand (--hover points at a macro slot); macromove picks a skill up from a macro
        //     slot (its slot draws blank; --hover); macrobind binds the macros to the 1 key and the G key of the key
        //     window and to the first quick slot.
        //   party poses the party window, partysearch the party search window, partyask the party invite popup.
        //   boss poses the Boss UI with the first implemented boss picked and the level to enter it, bosslevel the
        //     same under its entry level, bossin inside the boss lobby, bossout after the return path (back on the
        //     map it entered from), bossenter inside the boss lobby with the Boss Entry window open (bossentermember: as a party member sees it).
        //   cashshop poses Utility / Convenience, cashshopfashion Fashion / Weapons, cashshopfashionoutfits
        //     Fashion / Outfits, cashshopreset and cashshopempty the search results, cashshopcart the preview cart,
        //     cashshopladder the standing on the top of the ladder, cashshopbeauty Beauty / Hair Styles,
        //     cashshopbeautygear Beauty + Fashion combined, cashshopface Beauty / Faces, cashshopfacegear
        //     Beauty / Faces + Fashion combined, cashshopcheckout and cashshopbuyall the checkout and buy-all steps,
        //     cashshopnotice the cash shop notice box ("The cart is full.").
        //     On cashshopfashion, filenames starting tops- / bottoms- / hats- / outfits- / weapons- / cape- / shoes- / gloves- / accessories- open Tops / Bottoms / Hats / Outfits / Weapons / Cape / Shoes / Gloves / Accessories (ending -last scrolls to and preview the last item); a plain game shot starting clothing-worn buys and wears 1042232 and 1062145 over the starter kit; royal-worn-1 / royal-worn-1x1 buy and wear representative royal hat + outfit pairs; royal-wp-eff / royal-wp-collab / royal-wp-1x1 buy and wear representative royal weapons; royal-cape-eff / royal-cape-front / royal-cape-3402 / royal-cape-3670 / royal-cape-real buy and wear representative royal capes; royal-tb-new / royal-tb-wide / royal-tb-collab buy and wear representative new tops + bottoms; royal-sga-eff / royal-sga-af buy and wear representative royal shoes + gloves + accessories.
        //     Plain game shots starting trans-weapon-off / trans-weapon-on pose starter weapon + shield without/with 1702585; set<1..11>-<m|f> buys and wears that Master/Maid cash set (combine with --action swingO1 for attacks); movefx-stand / movefx-walk buy and wear 1062114 (movefx-walk-1032324 wears 1032324) and tick standing/walking particles.
        //     On cashshopbeauty / cashshopfacegear, filenames starting tones-<n>- open Skin Tones previewing skin n (ending -scroll scrolls to its row).
        //   vmatrix the V Matrix window with a demo character (4955 V points; every fourth node at level 0, the next at its max, then level 7, then level 1); --hover <x,y> on a cell shows its tip;
        //     the V page banner of the skill window is --screen skill --skilltab 5.
        //   vmatrixup the upgrade box on the first boost node with its preview at the most 4955 V points reach (0 > 60 Rank, 80 V points); vmatrixfx the burst after the Enhance click, --flyms <ms> picks the time
        //     (0..1000: the 10 frames come 60 ms apart, the result box at 1000); vmatrixresult the result box after the same Enhance; vmatrixreset the question of the top Reset button (a node at its max, so Reset works);
        //     vmatrixshort the "Not enough V Points." notice (0 V points, Enhance clicked on a 0 > 1 Rank preview).
        //   vstoneinv the USE tab with every gemstone (3 each); --hover <x,y> on a cell shows the item tip. vstone the Use Nodestones box of a Nodestone (37 in the bag, 4875 V points, quantity 1);
        //     vstonemax the box of an Ultimate Nodestone at 9900 V points (the cap leaves room for 1, so up and MAX are disabled; --hover 600,355 shows the MAX tip); vstoneresult the result box after using 37 Nodestones.
        //     vstoneunlock the box of 3 Mirror World Nodestones (4875 V points; the node is locked, so the first unlocks it and the other two give 5 each: V Points Obtained 10); vstonefx the gem animation after
        //     the Confirm of that box, --flyms <ms> picks the time (0..1500: 25 frames, 60 ms apart, the result box at 1500); vstoneunlocked the result box of that use (page 1, "Node unlocked!");
        //     vstoneunlockedpts its second page (the V points of the other two).
        //   vmatrixlocked the V Matrix window with a fresh character (4955 V points): True Arachnid Reflection and Solar Crest (the GemOnly nodes) stay locked, --hover <x,y> on one shows its locked tip;
        //     vmatrixopened the same with True Arachnid Reflection opened by its gem and its upgrade box up (it is raised like any common node).
        //   vmatrixtip the V Matrix window with the DoT Punisher node (the real V skill, 400021001) at level 15; --hover 488,190 on the node shows its
        //     tip: the skill tooltip at the node's level. Every other node (no V skill with an effect) keeps the WZ description. vmatrixtip0 is the same with the node at level 0: the tip has no
        //     current level and no effect rows, only the name, the icon, the master level, the description and the Next Rank row.
        //   --clevel N also rides --screen stat / stat2 / stat200 (C6): every common node stands at that level, so the stat panel carries the node passives; --hover on a stat row
        //     lists them as their own "V Matrix" source (e.g. --screen stat --job 210 --clevel 30 --hover 570,396: the INT row shows "V Matrix 66" beside Skill/Equipment).
        //   vtransform is the Convert box (V points -> Nodestones) on the V Matrix window with V Points 1000 and quantity 7; vtransformshort leaves the V Matrix Convert button grayed (1 V Point).
        //   job / job2 pose the job screen (--job picks the class; job2 the second card page); setup poses the
        //     name confirm box (--job picks the class).
        //   loading poses the loading screen between the character screen and the world: a WorldSelect background set
        //     full-bleed and the progress bar at 53%. A world named in the file name picks that set (loading_2512_1_f8 ->
        //     2512_1); a trailing _f<n> picks which animation frame of a multi-frame set (f8 -> frame 8; a still ignores it).
        //     A shot never runs the loader, so nothing plays: the frame is frozen. No world name -> the first set (default).
        _screen = shotScreen switch
        {
            null => Screen.Game,
            "saves" => Screen.Saves,
            "server" => Screen.Server,
            "chars" or "chars2" or "delete" => Screen.Chars,
            "job" or "job2" => Screen.Job,
            "setup" => Screen.Setup,
            "loading" => Screen.Loading,
            "inv" or "invtrace" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "equipcompare" or "enhance" or "enhancebagfull" or "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject" or "decorations" or "arc" or "arcask" or "arcfx" or "hyper" or "hyperlv" or "hyperpop" or "hyperpopdrag" or "hyperup" or "hyperreset" or "hyperhover" or "hyperhovermax" or "inner" or "innerlegendary" or "innerreset" or "innerresetlock" or "innerresetpoor" or "innerwords" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "etc" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "settingsrates" or "settingseffects" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "boss" or "bosslevel" or "bossin" or "bossout" or "bossenter" or "bossentermember" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice" or "vmatrix" or "vmatrixup" or "vmatrixfx" or "vmatrixresult" or "vmatrixreset" or "vmatrixshort" or "vstoneinv" or "vstone" or "vstonemax" or "vstoneresult" or "vstoneunlock" or "vstonefx" or "vstoneunlocked" or "vstoneunlockedpts" or "vmatrixlocked" or "vmatrixopened" or "vmatrixtip" or "vmatrixtip0" or "vtransform" or "vtransformshort" => Screen.Game,
            _ => Screen.Saves,
        };
        _slot = _screen == Screen.Job || _screen == Screen.Setup ? 1 : 0; // job/setup target the empty slot
        if (shotScreen == "loading") // a posed loading screen: a WorldSelect set full-bleed and a mid-load bar (a shot never runs the loader)
        {
            _loading.Pose(_shot.Path!);
        }
        if (shotScreen == "chars2") _slot = PageSlots; // empty slot: no start/delete on the empty-page shot
        if (shotScreen == "use") // the coupon tooltip shot: one damage skin coupon in the USE tab
            Inventory.Add(_save!.Slots[_slot]!, "use", _items.Values.First(d => d.DamageSkin == 1426).ItemId, 1);
        if (shotScreen is "inv" or "invtrace" or "use" or "dropqty" or "dropqtymax" or "cashuserename" or "dec" or "etc" or "hud" or "vstoneinv") _showInv = true;
        string cashDemo = Path.GetFileNameWithoutExtension(_shot.Path) ?? "";
        if (shotScreen == "etc") // the ETC bag with one Eye of Fire
        {
            _invTab = 2;
            Inventory.Add(_save!.Slots[_slot]!, "etc", ItemData.EyeOfFire, 1);
            if (cashDemo.StartsWith("etc-crystal", StringComparison.Ordinal)) AddShotCrystals(_save!.Slots[_slot]!);
        }
        if (shotScreen == "inv" && cashDemo.StartsWith("inv-zakum", StringComparison.Ordinal)) // the Chaos Zakum drops: face, eye and belt worn; the unimplemented weapon, a Hat, a Staff and a face in the bag
        {
            var chara = _save!.Slots[_slot]!;
            foreach (int id in new[] { 1012478, 1022231, 1132296 })
            {
                Inventory.AddPiece(chara, chara.NewPlainPiece(id));
                Progression.WearPiece(chara, chara.GearBag!.Single(piece => piece?.ItemId == id)!.Uid, _items);
            }
            foreach (int id in new[] { ItemData.UnimplementedWeapon, 1003112, 1382242, 1012478 })
                Inventory.AddPiece(chara, chara.NewPlainPiece(id));
        }
        if (shotScreen is "use" or "vstoneinv") _invTab = 1;
        if (shotScreen == "vstoneinv") // every gemstone of the game in the USE tab, a few of each
            foreach (var gem in _items.Values.Where(d => d.VPoints != 0).OrderBy(d => d.ItemId))
                Inventory.Add(_save!.Slots[_slot]!, "use", gem.ItemId, 3);
        bool gearPickupHeld = cashDemo.StartsWith("pet-gear-pickup-held", StringComparison.Ordinal);
        bool gearPickupCell = cashDemo.StartsWith("pet-gear-pickup-cell", StringComparison.Ordinal);
        bool gearPickupFull = cashDemo.StartsWith("pet-gear-pickup-bagfull", StringComparison.Ordinal);
        if (shotScreen == "equipui" && cashDemo is "pet-slots" or "pet-slots-full" or "pet-slots-bagfull")
        {
            var chara = _save!.Slots[_slot]!;
            foreach (int id in new[] { 5002197, 5002561, 5002665 })
            {
                Inventory.Add(chara, "cash", id, 1);
                PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
            }
            Inventory.Add(chara, "cash", 5002197, 1);
            if (cashDemo == "pet-slots-bagfull") Inventory.Add(chara, "cash", 1802771, Inventory.Capacity - 1);
            _showInv = true;
            _invTab = 4;
            _shot.EquipPage = "pet";
            if (cashDemo == "pet-slots-full") _petNotice = PetSlotsFullText;
        }
        if (shotScreen == "stat200" && cashDemo.StartsWith("pet-stat", StringComparison.Ordinal))
        {
            // The same three pets and their own pieces as the pet-look shots, on the character's stat window (T-20261212142948): the set total
            // is 8 + 8 + 8 (three sets of one pet each) and the pieces add 10 + 10 + 10 to ATT and Magic ATT.
            var chara = _save!.Slots[_slot]!;
            int[] pets = { 5002197, 5002561, 5002665 };
            int[] gear = { 1802771, 1802969, 1803035 };
            for (int i = 0; i < pets.Length; i++)
            {
                Inventory.Add(chara, "cash", pets[i], 1);
                PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
                Inventory.Add(chara, "cash", gear[i], 1);
                if (!PetEquipment.WearGear(chara, i, chara.CashPieces!.Last().Uid, _items))
                    throw new InvalidDataException("pet-stat shot needs the exported compatibility");
            }
        }
        if (shotScreen == "equipui" && cashDemo.StartsWith("pet-gear", StringComparison.Ordinal))
        {
            // Three pets, each wearing its own piece (the export lists the pets each piece fits); pet-gear-empty leaves the middle
            // pet bare so the hover can show the arrow over an empty box. One spare piece sits in the CASH bag. The pickup poses
            // take the second pet's piece off its box after the page switch and park the cursor where the held icon shows.
            var chara = _save!.Slots[_slot]!;
            int[] pets = { 5002197, 5002561, 5002665 };
            int[] gear = { 1802771, 1802969, 1803035 };
            for (int i = 0; i < pets.Length; i++)
            {
                Inventory.Add(chara, "cash", pets[i], 1);
                PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
                if (cashDemo.StartsWith("pet-gear-empty", StringComparison.Ordinal) && i == 1) continue;
                Inventory.Add(chara, "cash", gear[i], 1);
                if (!PetEquipment.WearGear(chara, i, chara.CashPieces!.Last().Uid, _items))
                    throw new InvalidDataException("pet-gear shot needs the exported compatibility");
            }
            Inventory.Add(chara, "cash", 1802653, 1);
            if (gearPickupFull || cashDemo.StartsWith("pet-gear-bagfull", StringComparison.Ordinal))
                Inventory.Add(chara, "cash", 1802653, Inventory.Capacity - Inventory.Used(chara, "cash"));
            _showInv = true;
            _invTab = 4;
            _shot.EquipPage = "pet";
        }
        if (shotScreen == "equipui" && cashDemo.StartsWith("pet-labels", StringComparison.Ordinal))
        {
            // The Pet page labels and the two PET SKILL icons. pet-labels-empty is the bare page (all 12 labels);
            // pet-labels-mixed has one pet wearing its gear with both icons and a registered HP potion, with the other two pet
            // cells empty and the MP box empty; pet-labels-skills has one pet with both icons. The CASH bag is open for the
            // DEMO DATA mark.
            var chara = _save!.Slots[_slot]!;
            bool empty = cashDemo.StartsWith("pet-labels-empty", StringComparison.Ordinal);
            bool skills = cashDemo.StartsWith("pet-labels-skills", StringComparison.Ordinal);
            if (!empty)
            {
                Inventory.Add(chara, "cash", 5002197, 1);
                PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
                if (PetEquipment.At(chara, 0) == null) throw new InvalidDataException("pet-labels shot needs an equipped pet");
                if (!skills)
                {
                    if (!Inventory.Add(chara, "cash", 1802771, 1) || !PetEquipment.WearGear(chara, 0, chara.CashPieces!.Last().Uid, _items))
                        throw new InvalidDataException("pet-labels shot needs the exported pet equipment");
                    if (!_items.TryGetValue(ItemData.RedPotion, out var red) || !PetPotion.Register(chara, true, red))
                        throw new InvalidDataException("pet-labels shot needs the exported Red Potion");
                    Inventory.Add(chara, "use", ItemData.RedPotion, 10);
                }
            }
            _showInv = true;
            _invTab = 4;
            _shot.EquipPage = "pet";
        }
        if (shotScreen == "equipui" && cashDemo.StartsWith("pet-potion", StringComparison.Ordinal))
        {
            // Three pets and the two auto-potion boxes: HP holds a Red Potion and MP a Blue Potion. pet-potion-same puts one
            // Power Elixir (it restores both pools) in the two boxes; pet-potion-empty registers then removes every bottle and
            // runs the normal tick, so the empty registrations clear and both boxes go back to empty. pet-potion-picked carries
            // the HP potion in the hand. The thresholds sit mid-track so the numbers read.
            var chara = _save!.Slots[_slot]!;
            foreach (int pet in new[] { 5002197, 5002561, 5002665 })
            {
                Inventory.Add(chara, "cash", pet, 1);
                PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
            }
            bool same = cashDemo.StartsWith("pet-potion-same", StringComparison.Ordinal) || cashDemo.StartsWith("pet-potion-empty", StringComparison.Ordinal);
            int hpId = same ? ItemData.PowerElixir : ItemData.RedPotion;
            int mpId = same ? ItemData.PowerElixir : ItemData.BluePotion;
            if (!_items.ContainsKey(hpId) || !_items.ContainsKey(mpId)) throw new InvalidDataException("pet-potion shot needs the exported potions");
            if (!PetPotion.Register(chara, true, _items[hpId]) || !PetPotion.Register(chara, false, _items[mpId]))
                throw new InvalidDataException("pet-potion shot needs a potion that restores its pool");
            bool empty = cashDemo.StartsWith("pet-potion-empty", StringComparison.Ordinal);
            bool picked = cashDemo.StartsWith("pet-potion-picked", StringComparison.Ordinal);
            if (empty) Inventory.Remove(chara, "use", hpId, Inventory.Count(chara, "use", hpId)); // no bottle left to drink
            else
            {
                Inventory.Add(chara, "use", hpId, 10);
                if (mpId != hpId) Inventory.Add(chara, "use", mpId, 10);
            }
            chara.PetHpThreshold = 40;
            chara.PetMpThreshold = 30;
            if (empty) PetPotionTick(); // the normal tick clears an empty registration
            if (picked)
            {
                PickPetPotion(true);
                _shot.Hover ??= (640, 620);
            }
            _showInv = true;
            _invTab = 1;
            _shot.EquipPage = "pet";
        }
        if (shotScreen == "equipui" && cashDemo.StartsWith("pet-pickup", StringComparison.Ordinal))
        {
            // The Pet page and the CASH bag together: a pet dropped from the bag takes the box it lands on, and a double click
            // sends a pet back with the equipment it wears, the pair taking a cell each. pet-pickup-empty leaves the page bare,
            // pet-pickup-cancel is the page after such a take-off, pet-pickup-bagfull the refusal notice, pet-pickup-wide the wide bag.
            var chara = _save!.Slots[_slot]!;
            int[] pets = { 5002197, 5002561, 5002665 };
            int[] gear = { 1802771, 1802969, 1803035 };
            bool empty = cashDemo.StartsWith("pet-pickup-empty", StringComparison.Ordinal);
            bool cancel = cashDemo.StartsWith("pet-pickup-cancel", StringComparison.Ordinal);
            bool wide = cashDemo.StartsWith("pet-pickup-wide", StringComparison.Ordinal);
            bool scroll = cashDemo.StartsWith("pet-pickup-scroll", StringComparison.Ordinal);
            if (!scroll) Inventory.Add(chara, "cash", 5400000, 3); // an ordinary CASH stack: its count still shows beside the pieces
            if (scroll) // the small bag scrolled to the rows that hold the pets: they show no count, the stack among them does
            {
                Inventory.Add(chara, "cash", pets[0], 32); // the rows the scan skips
                Inventory.Add(chara, "cash", pets[1], 4);
                Inventory.Add(chara, "cash", 5400000, 3); // cell 36: the ordinary stack that keeps its count on the same screen
                foreach (int id in new[] { gear[0], pets[2], gear[1], pets[0], gear[2] }) Inventory.Add(chara, "cash", id, 1);
                Inventory.Add(chara, "cash", pets[1], 21); // the rows under the scan: the bag is long enough to scroll this far
                if (Inventory.SlotId(chara, "cash", 36) != 5400000 || Inventory.Used(chara, "cash") != 63)
                    throw new InvalidDataException("pet-pickup-scroll shot needs the stack at cell 36 and 63 cells");
                _invScroll[4] = 8; // the first row of the scan: rows 8 to 15 are cells 32 to 63
            }
            else if (wide) // an individual pet and piece show no count whatever the bag form
            {
                foreach (int id in new[] { gear[0], pets[0], pets[1], gear[1], pets[2], gear[2] }) Inventory.Add(chara, "cash", id, 1);
            }
            else
            {
                for (int i = 0; i < pets.Length; i++)
                {
                    Inventory.Add(chara, "cash", pets[i], 1);
                    if (!empty) PetEquipment.Wear(chara, chara.CashPieces!.Last().Uid);
                }
                if (!empty)
                {
                    Inventory.Add(chara, "cash", gear[2], 1);
                    if (!PetEquipment.WearGear(chara, 2, chara.CashPieces!.Last().Uid, _items))
                        throw new InvalidDataException("pet-pickup shot needs the exported compatibility");
                }
                // The pet and the piece it wore, a cell each.
                if (cancel && !PetEquipment.TakeOff(chara, 2)) throw new InvalidDataException("pet-pickup shot needs two free CASH cells");
                Inventory.Add(chara, "cash", 5002197, 1); // one more pet, waiting in the grid
                if (cashDemo.StartsWith("pet-pickup-bagfull", StringComparison.Ordinal)
                    && !Inventory.Add(chara, "cash", 1802653, Inventory.Capacity - Inventory.Used(chara, "cash")))
                    throw new InvalidDataException("pet-pickup-bagfull shot needs a filler that fills the bag");
            }
            _showInv = true;
            _invTab = 4;
            _shot.EquipPage = "pet";
            if (wide)
            {
                _invWide = true;
                _invPlaced = true;
                _invPos = new Point(_invLay.Get("xExpanded", 283), _invLay.Get("yExpanded", 111));
            }
        }
        if (shotScreen is "inv" or "shop" && cashDemo.StartsWith("cashpets-", StringComparison.Ordinal))
        {
            const int pet = 5002197, petEquip = 1802771;
            // The normal exporter supplies these exact definitions and their WZ icons.
            if (!_items.ContainsKey(pet) || !_items.ContainsKey(petEquip))
                throw new InvalidDataException("cash pet demo needs panel cashshop export");
            var chara = _save!.Slots[_slot]!;
            Inventory.Add(chara, "cash", pet, cashDemo == "cashpets-scroll" ? 40 : 3);
            Inventory.Add(chara, "cash", petEquip, cashDemo == "cashpets-scroll" ? 8 : 3);
            if (shotScreen == "inv")
            {
                _invTab = 4;
                if (cashDemo == "cashpets-scroll") _invScroll[4] = 4;
                if (cashDemo == "cashpets-held") _hand.Click(chara, "cash", pet, _items, 0, 0, 0, 1);
            }
        }
        if (shotScreen is "inv" or "dec" && cashDemo == "shop-pet-bag")
        {
            // The mixed cart Dusk + 1701000 bought by the cash shop's own rule (T-20261212200505): the pet lands in CASH, the weapon in DEC.
            var rows = new[] { 5002197, 1701000 }.Select(id => _cashShop.Items.Single(i => i.Id == id))
                .Select(i => Shared.CashShop.Row(i, _items[i.Id])).ToList();
            if (Shared.CashShop.BuyAll(_save!.Slots[_slot]!, rows) != Shared.CashShop.BuyResult.Ok)
                throw new InvalidDataException("shop-pet-bag could not buy its cart");
            _invTab = 4;
        }
        if (shotScreen == null && cashDemo.StartsWith("trans-weapon-", StringComparison.Ordinal))
        {
            // Starter weapon + visible shield without/with Universal Transparent Weapon 1702585 (T-20261223102903).
            var chara = _save!.Slots[_slot]!;
            chara.Gear!.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot == "Si");
            chara.Gear.Add(chara.NewPlainPiece(ItemData.DemoShield));
            if (cashDemo.StartsWith("trans-weapon-on", StringComparison.Ordinal))
            {
                chara.Mesos = 200_000_000;
                if (!Shared.CashShop.Buy(chara, ItemData.TransparentWeapon, 100_000_000L, _items[ItemData.TransparentWeapon], 1, decorative: true)
                    || !Progression.WearCash(chara, ItemData.TransparentWeapon, _items))
                    throw new InvalidDataException("trans-weapon-on could not buy and wear 1702585");
            }
        }
        if (shotScreen == null && cashDemo.StartsWith("set", StringComparison.Ordinal) && cashDemo.Length >= 6)
        {
            int[]? setIds = cashDemo switch
            {
                _ when cashDemo.StartsWith("set10-m", StringComparison.Ordinal) => new[] { 1005835, 1050594, 1070120, 1103357, 1703115 },
                _ when cashDemo.StartsWith("set10-f", StringComparison.Ordinal) => new[] { 1005835, 1051668, 1071136, 1103357, 1703115 },
                _ when cashDemo.StartsWith("set11-m", StringComparison.Ordinal) => new[] { 1006027, 1050640, 1070144, 1103459, 1703217 },
                _ when cashDemo.StartsWith("set11-f", StringComparison.Ordinal) => new[] { 1006011, 1051713, 1071160, 1103459, 1703217 },
                _ when cashDemo.StartsWith("set1-m", StringComparison.Ordinal) => new[] { 1003955, 1050299, 1072860, 1082555, 1702456 },
                _ when cashDemo.StartsWith("set1-f", StringComparison.Ordinal) => new[] { 1003955, 1051366, 1072860, 1082555, 1702456 },
                _ when cashDemo.StartsWith("set2-m", StringComparison.Ordinal) => new[] { 1003971, 1050302, 1072868, 1102621, 1702464 },
                _ when cashDemo.StartsWith("set2-f", StringComparison.Ordinal) => new[] { 1003972, 1051369, 1072868, 1102621, 1702464 },
                _ when cashDemo.StartsWith("set3-m", StringComparison.Ordinal) => new[] { 1004591, 1050385, 1070071, 1102858, 1702624 },
                _ when cashDemo.StartsWith("set3-f", StringComparison.Ordinal) => new[] { 1004592, 1051455, 1071088, 1102858, 1702624 },
                _ when cashDemo.StartsWith("set4-m", StringComparison.Ordinal) => new[] { 1004777, 1050427, 1070080, 1102932, 1702689 },
                _ when cashDemo.StartsWith("set4-f", StringComparison.Ordinal) => new[] { 1004777, 1051495, 1071097, 1102932, 1702689 },
                _ when cashDemo.StartsWith("set5-m", StringComparison.Ordinal) => new[] { 1005037, 1050472, 1070091, 1103053, 1702786 },
                _ when cashDemo.StartsWith("set5-f", StringComparison.Ordinal) => new[] { 1005038, 1051539, 1071108, 1103053, 1702786 },
                _ when cashDemo.StartsWith("set6-m", StringComparison.Ordinal) => new[] { 1005209, 1050497, 1070100, 1103126, 1702856 },
                _ when cashDemo.StartsWith("set6-f", StringComparison.Ordinal) => new[] { 1005210, 1051565, 1071117, 1103127, 1702856 },
                _ when cashDemo.StartsWith("set7-m", StringComparison.Ordinal) => new[] { 1005356, 1050520, 1070111, 1103187, 1702919 },
                _ when cashDemo.StartsWith("set7-f", StringComparison.Ordinal) => new[] { 1005356, 1051589, 1071127, 1103187, 1702919 },
                _ when cashDemo.StartsWith("set8-m", StringComparison.Ordinal) => new[] { 1005495, 1050542, 1073425, 1103241, 1702976 },
                _ when cashDemo.StartsWith("set8-f", StringComparison.Ordinal) => new[] { 1005495, 1051613, 1073425, 1103241, 1702976 },
                _ when cashDemo.StartsWith("set9-m", StringComparison.Ordinal) => new[] { 1005619, 1050566, 1073484, 1103301, 1703043 },
                _ when cashDemo.StartsWith("set9-f", StringComparison.Ordinal) => new[] { 1005619, 1051638, 1073484, 1103301, 1703043 },
                _ => null,
            };
            if (setIds != null)
            {
                var chara = _save!.Slots[_slot]!;
                chara.Mesos = 500_000_000;
                foreach (int id in setIds)
                {
                    var item = _cashShop.Items.First(x => x.Id == id);
                    if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                        || !Progression.WearCash(chara, id, _items))
                        throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
                }
            }
        }
        if (shotScreen == null && cashDemo.StartsWith("movefx-", StringComparison.Ordinal))
        {
            // Move-effect shot (T-20261225233932 / T-20261225233937): default wears 1062114; movefx-*-1032324 wears 1032324.
            int id = cashDemo.Contains("1032324", StringComparison.Ordinal) ? 1032324 : 1062114;
            long price = _cashShop.Items.First(x => x.Id == id).Price;
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 100_000_000;
            if (!Shared.CashShop.Buy(chara, id, price, _items[id], 1, decorative: true)
                || !Progression.WearCash(chara, id, _items))
                throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
        }
        if (shotScreen == null && cashDemo.StartsWith("royal-sga-", StringComparison.Ordinal))
        {
            // Representative Shoes/Gloves/Accessories (T-20261225233937): ItemEff accessories vs Af-trap glasses + Master Eternity gloves.
            int[] ids = cashDemo.StartsWith("royal-sga-af", StringComparison.Ordinal)
                ? [1074371, 1082849, 1022366, 1032324]
                : [1074344, 1082752, 1012910, 1022380, 1032327];
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 300_000_000;
            foreach (int id in ids)
            {
                var item = _cashShop.Items.First(x => x.Id == id);
                if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                    || !Progression.WearCash(chara, id, _items))
                    throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
            }
        }
        if (shotScreen == null && cashDemo.StartsWith("royal-tb-", StringComparison.Ordinal))
        {
            // Representative new Tops + Bottoms (T-20261225233936): modern high-ID, wide denim, and collabo/offsale priced.
            var (topId, botId) = cashDemo switch
            {
                _ when cashDemo.StartsWith("royal-tb-collab", StringComparison.Ordinal) => (1042422, 1062282),
                _ when cashDemo.StartsWith("royal-tb-wide", StringComparison.Ordinal) => (1042482, 1062307),
                _ => (1042481, 1062322),
            };
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 200_000_000;
            foreach (int id in new[] { topId, botId })
            {
                var item = _cashShop.Items.First(x => x.Id == id);
                if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                    || !Progression.WearCash(chara, id, _items))
                    throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
            }
        }
        if (shotScreen == null && cashDemo.StartsWith("royal-cape-", StringComparison.Ordinal))
        {
            // Representative royal capes (T-20261225233935): rear ItemEff, front ItemEff (z=1), pos=1 samples, and real Character/Cape.
            int id = cashDemo switch
            {
                _ when cashDemo.StartsWith("royal-cape-front", StringComparison.Ordinal) => 1104049,
                _ when cashDemo.StartsWith("royal-cape-3402", StringComparison.Ordinal) => 1103402,
                _ when cashDemo.StartsWith("royal-cape-3670", StringComparison.Ordinal) => 1103670,
                _ when cashDemo.StartsWith("royal-cape-real", StringComparison.Ordinal) => 1103940,
                _ => 1104016,
            };
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 200_000_000;
            var item = _cashShop.Items.First(x => x.Id == id);
            if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                || !Progression.WearCash(chara, id, _items))
                throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
        }
        if (shotScreen == null && cashDemo.StartsWith("royal-wp-", StringComparison.Ordinal))
        {
            // Representative royal weapons (T-20261225233934): frame-effect, collabo, and 1x1 ItemEff whip.
            int id = cashDemo switch
            {
                _ when cashDemo.StartsWith("royal-wp-collab", StringComparison.Ordinal) => 1703548,
                _ when cashDemo.StartsWith("royal-wp-1x1", StringComparison.Ordinal) => 1703646,
                _ => 1703904,
            };
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 200_000_000;
            var item = _cashShop.Items.First(x => x.Id == id);
            if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                || !Progression.WearCash(chara, id, _items))
                throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
        }
        if (shotScreen == null && cashDemo.StartsWith("royal-worn-", StringComparison.Ordinal))
        {
            // Royal hat + outfit pairs (T-20261225233933): regular + 1x1 ItemEff hat verification.
            int[] ids = cashDemo.StartsWith("royal-worn-1x1", StringComparison.Ordinal)
                ? new[] { 1006736, 1054727 }
                : new[] { 1007211, 1054735 };
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 200_000_000;
            foreach (int id in ids)
            {
                var item = _cashShop.Items.First(x => x.Id == id);
                if (!Shared.CashShop.Buy(chara, id, item.Price, _items[id], 1, decorative: true)
                    || !Progression.WearCash(chara, id, _items))
                    throw new InvalidDataException($"{cashDemo} could not buy and wear {id}");
            }
        }
        if (shotScreen == null && cashDemo.StartsWith("clothing-worn", StringComparison.Ordinal))
        {
            // Bat Costume Sweater and Funky Xylophone Leggings bought and worn over the starter kit (T-20261225162826).
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 50_000_000;
            foreach (var (id, price) in new[] { (1042232, 32_000_000L), (1062145, 18_000_000L) })
                if (!Shared.CashShop.Buy(chara, id, price, _items[id], 1, decorative: true)
                    || !Progression.WearCash(chara, id, _items))
                    throw new InvalidDataException($"clothing-worn could not buy and wear {id}");
        }
        if (shotScreen == null && cashDemo.StartsWith("looks-worn", StringComparison.Ordinal))
        {
            // Ciel Hair and Phantom Face bought and worn by the cash shop's and the DEC bag's own rules (T-20261223102901).
            var chara = _save!.Slots[_slot]!;
            chara.Mesos = 66_000_000;
            chara.Gear!.RemoveAll(piece => piece.ItemId == ItemData.StarterHat); // the hair shows whole
            if (!Shared.CashShop.BuyHair(chara, 5157014, 33_000_000) || !Progression.WearCash(chara, 5157014, _items)
                || !Shared.CashShop.BuyFace(chara, 5158025, 33_000_000) || !Progression.WearCash(chara, 5158025, _items))
                throw new InvalidDataException("looks-worn could not buy and wear its looks");
        }
        if (shotScreen == "dec") _invTab = 5; // the DEC bag only: no equipment window
        if (shotScreen == "cashuserename") PoseCashUse(5400000);
        if (shotScreen is "dropqty" or "dropqtymax") PoseDropQuantity(shotScreen == "dropqtymax");
        if (shotScreen == "invscroll") { _showInv = true; _invTab = 1; FillInvScrollShot(); }
        if (shotScreen == "stat200" || (shotScreen == null && _shot.Job != 0)) // a character fresh from the create page: its level, vitals and stats ride on the demo character
        {
            var fresh = new SaveStore().CreateChara(0, 0, "hero", _shot.Job != 0 ? _shot.Job : StatTables.FirePoisonMage);
            var demo = _save!.Slots[0]!;
            (demo.Job, demo.Level, demo.Exp, demo.Hp, demo.Mp) = (fresh.Job, fresh.Level, fresh.Exp, fresh.Hp, fresh.Mp);
            (demo.Str, demo.Dex, demo.Int, demo.Luk) = (fresh.Str, fresh.Dex, fresh.Int, fresh.Luk);
            demo.Arcane = fresh.Arcane; // the starter Arcane Symbol too: its ARC and main stat ride on the panel (T-20261114000926)
            if (_shot.ExpPct >= 0) demo.Exp = Progression.ExpNext(demo.Level) * _shot.ExpPct / 100;
        }
        if (shotScreen is "stat" or "stat2" or "stat200" or "equipui" or "equipsetpart" or "equipcompare" or "enhance" or "enhancebagfull" or "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject" or "decorations" or "hud" || (shotScreen == null && _shot.Job != 0))
            DressDemoForShot(shotScreen is "equipui" or "decorations");
        if (_shot.Totems >= 0) _save!.Slots[_slot]!.Gear!.RemoveAll(piece => EquipSlots.IsTotem(piece.ItemId) && piece.SlotBox > _shot.Totems);
        if (shotScreen == "equipsetpart") // three of the six set pieces worn: hat, overall, wand
            _save!.Slots[_slot]!.Gear!.RemoveAll(piece => piece.ItemId is ItemData.StarterGloves or ItemData.StarterShoes or ItemData.StarterCape);
        if (shotScreen == "fashionworn")
        {
            DressDemoForShot();
            var chara = _save!.Slots[_slot]!;
            foreach (int id in new[] { 1702522, 1040001 })
            {
                Inventory.Add(chara, "dec", id, 1);
                Progression.WearCash(chara, id, _items);
            }
        }
        if (shotScreen is "stat" or "stat2" or "stat200" or "hud") _showStat = true;
        if (shotScreen == "stat2") _statPage = 1;
        if (shotScreen is "equipui" or "equipsetpart" or "decorations" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask")
        {
            var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
            if (shotScreen == "decorations") equip.ShowOutfits();
            if (_shot.ArcWin) { ArcaneLoadout.Gain(_save!.Slots[_slot]!, ArcaneSymbol.ItemIds[0]); ShowWindow(HotkeyAction.Arcane); }
            if (_shot.EquipPage == "pet")
            {
                equip.ShowPet();
                // The wide bag reaches x 1083: the window moves right so it covers none of the six pieces.
                if (cashDemo.StartsWith("pet-pickup-wide", StringComparison.Ordinal)) equip.Pos = new Point(990, 162);
                if (cashDemo is "pet-slots-bagfull" || cashDemo.StartsWith("pet-gear-bagfull", StringComparison.Ordinal)
                    || gearPickupFull
                    || cashDemo.StartsWith("pet-pickup-bagfull", StringComparison.Ordinal)) equip.PosePetBagFull();
                if (gearPickupHeld || gearPickupCell || gearPickupFull)
                {
                    PickPetGear(1);
                    if (gearPickupCell)
                    {
                        InvPlaceFirst();
                        var rc = InvCell(7);
                        _shot.Hover ??= (_invPos.X + _invLay.Get("gridX", 28) + rc.X + 6,
                                         _invPos.Y + _invLay.Get("gridY", 101) + rc.Y + 6);
                    }
                    else _shot.Hover ??= (640, 620);
                }
                if (Path.GetFileNameWithoutExtension(_shot.Path) == "pet-thresholds")
                {
                    _save!.Slots[_slot]!.PetHpThreshold = 100;
                    _save.Slots[_slot]!.PetMpThreshold = 37;
                }
            }
            if (_shot.EquipPage == "android") equip.ShowAndroid();
            if (_shot.TotemWin) equip.ToggleTotem();
            if (shotScreen == "equipui" && (_shot.Stars >= 0 || _shot.Flame || _shot.FlamePct || _shot.FlameRoll >= 0 || _shot.FlameTiers || _shot.Potential != PotentialGrade.None)) // the worn pieces carry the staged numbers the tooltip shows (hover one)
                foreach (var worn in _save!.Slots[_slot]!.Gear!)
                    worn.Enhance = new EquipEnhance
                    {
                        Stars = Math.Max(0, _shot.Stars),
                        // A flame only sits on a flameable part: no lines on a cash ring or another no-flame slot.
                        Flame = (_shot.Flame || _shot.FlamePct || _shot.FlameRoll >= 0 || _shot.FlameTiers) && Flame.CanFlame(_items[worn.ItemId]) ? StagedFlameOf(_items[worn.ItemId]) : new List<EnhanceLine>(),
                        Grade = _shot.Potential,
                        Potential = _shot.Potential == PotentialGrade.None ? new List<EnhanceLine>()
                            : worn.ItemId == ItemData.StarterHat ? HatPotential() : StagedPotential(_shot.Potential),
                    };
            if (shotScreen is "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask")
            {
                if (shotScreen != "damageskinsempty")
                {
                    var chara = _save!.Slots[_slot]!;
                    chara.DamageSkin = shotScreen == "damageskinsdeleted" ? 1332 : 1354;
                    chara.DamageSkins = new List<int> { 1332, 1354, 1426, 1606 };
                    if (shotScreen == "damageskinsdeleted") Progression.DeleteDamageSkin(chara, 0);
                }
                equip.ShowDamageSkins();
                if (shotScreen == "damageskinsselect") equip.SelectDamageSkinForShot(2);
                if (shotScreen == "damageskinsask") equip.AskDeleteDamageSkinForShot(2);
            }
            ShowWindow(HotkeyAction.Equip);
            if (cashDemo == "pet-slots-full") RaisePanel(0);
            if (shotScreen == "equipui" && cashDemo == "worn-bagfull") PoseWornBagFull();
        }
        if (shotScreen == "equipcompare") // the bag and the equipment window at once, two bag gloves (plain, strong); the worn gloves are the opposite of the hovered pair (see Program.cs: --twin)
        {
            var chara = _save!.Slots[_slot]!;
            var strong = StageTwinGloves()[1];
            if (_shot.Potential != PotentialGrade.None) // --potential <grade>: the strong gloves and the bag ring (no set, its slot is empty: no second frame) carry six lines of that grade (the ring's frame sets its own height)
            {
                var ring = chara.GearBag!.First(p => p?.ItemId == ItemData.IslandRing)!;
                ring.Enhance ??= new EquipEnhance();
                foreach (var piece in new[] { strong, ring })
                    (piece.Enhance!.Grade, piece.Enhance.Potential) = (_shot.Potential, StagedPotential(_shot.Potential).Concat(StagedPotential(_shot.Potential)).ToList());
            }
            if (_shot.Twin == 0) PoseEnhance(chara.Gear!.First(p => p.ItemId == ItemData.StarterGloves));
            _showInv = true;
            ShowWindow(HotkeyAction.Equip);
        }
        if (shotScreen == "enhance") // the enhancement window: --tab picks the page, --stars picks the star count (default 17) on the first worn piece
        {
            if (_shot.Mesos >= 0) _save!.Slots[_slot]!.Mesos = _shot.Mesos; // --mesos: the purse the page's price lines and its live button read
            var enh = (EnhanceWindow)WindowFor(HotkeyAction.EnhanceEquip)!;
            int uid = _shot.Twin >= 0 ? PoseTwinGloves() : PoseEnhance(EquipSlots.WornPieces(_save!.Slots[_slot]!, _items).FirstOrDefault(w => !_shot.Weapon || _items[w.Piece.ItemId].Slot == "Wp").Piece);
            enh.ShowPage(_shot.Tab ?? EnhancePage.Star);
            ShowWindow(HotkeyAction.EnhanceEquip);
            if (uid != 0) enh.SelectPiece(uid);
            if (_shot.Fx is "fullwait" or "fullsuccess" or "fulldestroy") // --fx full*: the full-screen show of a 20+ star attempt, at the --flyms moment of its phase
                enh.ShowFullForShot(_shot.Fx == "fulldestroy" ? EnhanceFullData.Destroy : EnhanceFullData.Success, _shot.Fx == "fullwait" ? EnhanceFullPhase.Wait : EnhanceFullPhase.Result, _shot.Flyms);
            else if (_shot.Fx is "potchoice" or "potchoiceflip" or "potchoicerank") // --fx potchoice*: the Bright Cube keep/replace screen, at the --flyms moment (none: the settled cards)
                enh.ShowChoiceForShot(PotentialGrade.Unique, _shot.Fx switch
                {
                    "potchoiceflip" => _shot.Flyms > 0 ? _shot.Flyms : 540,
                    "potchoicerank" => _shot.Flyms > 0 ? _shot.Flyms : 1380,
                    _ => -1,
                });
            else if (_shot.Fx is "flamechoice" or "flamekeepold" or "flamekeepnew") // --fx flame choice: the Black flame's keep/replace screen, or the window after a pick of the old / the new lines
                enh.ShowFlameChoiceForShot(_shot.Fx == "flamechoice" && _shot.Flyms > 0 ? _shot.Flyms : -1, _shot.Fx == "flamechoice" ? null : _shot.Fx == "flamekeepold");
            else if (_shot.Fx is "potshow" or "potrankup") // --fx pot*: the show of a Potential reset on the Potential page, at the --flyms moment
                enh.ShowPotentialForShot(_shot.Fx == "potrankup", _shot.Flyms);
            else if (_shot.Fx is "flameeternal" or "flameblack") // --fx flame*: the show of a Flame reroll with that flame on the Flame page, at the --flyms moment
                enh.ShowFlameForShot(_shot.Fx == "flameblack" ? RebirthFlame.Black : RebirthFlame.Eternal, _shot.Flyms);
            else if (_shot.Fx != null) enh.ShowPlayForShot(_shot.Fx, _shot.Flyms); // --fx: the result show of an attempt on that piece, at the --flyms moment
        }
        if (shotScreen == "invtrace") // a destroyed piece's trace in the equip bag, its tooltip open (the WZ has no trace art: the item icon, tinted pale blue)
        {
            var chara = _save!.Slots[_slot]!;
            var trace = chara.NewPlainPiece(ItemData.StarterGloves);
            trace.TraceOf = trace.ItemId;
            trace.Enhance = new EquipEnhance { Stars = 19, Grade = PotentialGrade.Epic, Flame = StagedFlame(), Potential = StagedPotential(PotentialGrade.Epic) };
            Inventory.AddPiece(chara, trace);
            int cell = chara.GearBag!.IndexOf(trace);
            InvPlaceFirst();
            var rc = InvCell(cell);
            _shot.Hover = (_invPos.X + _invLay.Get("gridX", 28) + rc.X + 6,
                           _invPos.Y + _invLay.Get("gridY", 101) + rc.Y + 6);
        }
        if (shotScreen == "enhancebagfull") // a 19-star worn piece with the equip bag full: the Enhance button is disabled (a break needs a free cell)
        {
            var chara = _save!.Slots[_slot]!;
            while (Inventory.Used(chara, "equip") < Inventory.Capacity) Inventory.Add(chara, "equip", ItemData.StarterGloves, 1, _items, _rng);
            var worn = chara.Gear!.FirstOrDefault(p => p.ItemId == ItemData.StarterGloves) ?? chara.Gear!.FirstOrDefault();
            if (worn != null) worn.Enhance = new EquipEnhance { Stars = 19 };
            var enh = (EnhanceWindow)WindowFor(HotkeyAction.EnhanceEquip)!;
            enh.ShowPage(EnhancePage.Star);
            ShowWindow(HotkeyAction.EnhanceEquip);
            if (worn != null) enh.SelectPiece(worn.Uid);
        }
        if (shotScreen is "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject") // the Trace Restoration page: a 22-star glove trace and a same-id recipient (reject: 25-star recipient, above the table)
        {
            var chara = _save!.Slots[_slot]!;
            var enh = (EnhanceWindow)WindowFor(HotkeyAction.EnhanceEquip)!;
            var trace = chara.NewPlainPiece(ItemData.StarterGloves);
            trace.TraceOf = trace.ItemId;
            trace.Enhance = new EquipEnhance { Stars = 22, Grade = PotentialGrade.Unique, Flame = StagedFlame(), Potential = StagedPotential(PotentialGrade.Unique) };
            Inventory.AddPiece(chara, trace);
            enh.ShowPage(EnhancePage.Trace);
            ShowWindow(HotkeyAction.EnhanceEquip);
            if (shotScreen != "tracetransferempty")
            {
                var rec = chara.NewPlainPiece(ItemData.StarterGloves);
                rec.Enhance = new EquipEnhance { Stars = shotScreen == "tracetransferreject" ? 25 : 12 };
                Inventory.AddPiece(chara, rec);
                enh.SelectTrace(trace.Uid);
                enh.SelectRecipient(rec.Uid);
            }
            if (shotScreen == "tracetransferdone") enh.RunTransferForShot();
            else if (_shot.Fx == "transfer") enh.ShowTransferForShot(_shot.Flyms); // --fx transfer: the show of the transfer over the pair, at the --flyms moment
        }
        if (_shot.PassiveLv) _save!.Slots[_slot]!.AbilityLines = new List<AbilityLine> { new() { Kind = AbilityKind.PassiveLevel, Value = 1, Grade = PotentialGrade.Legendary } }; // --passivelv: Passive Skills +Level, read by the skill window
        if (shotScreen is "skill" or "skillscroll") { _showSkill = true; _skillTab = _shot.SkillTab; PoseVLevel(); }
        if (shotScreen == "skillscroll") _skillScroll = int.MaxValue; // the beginner list at its end (the build clamps it)
        if (shotScreen is "quest" or "questask" or "questforfeit" or "questpick") _showQuest = true;
        if (shotScreen is "settings" or "settingsrates" or "settingseffects")
        {
            _showSettings = true;
            if (shotScreen == "settingsrates") SelectSettingsPage(SettingsPage.WorldRates);
            if (shotScreen == "settingseffects") SelectSettingsPage(SettingsPage.Effects);
        }
        if (shotScreen is "arc" or "arcask" or "arcfx") PoseArcShot(shotScreen); // the Arcane Equipment window (arcask: its ENHANCE question open; arcfx: its upgrade show at --flyms)
        if (shotScreen is "hyper" or "hyperlv" or "hyperpop" or "hyperpopdrag" or "hyperup" or "hyperreset" or "hyperhover" or "hyperhovermax") PoseHyperShot(shotScreen); // the Hyper Stats window (hyperpop: a level up popup with a target; hyperpopdrag: that popup moved; hyperup: the target applied; hyperreset: its reset question)
        if (shotScreen is "inner" or "innerlegendary") PoseInnerShot(shotScreen); // the Inner Ability page (innerlegendary: a Legendary total)
        else if (shotScreen is "innerreset" or "innerresetlock" or "innerresetpoor") PoseInnerResetShot(shotScreen); // the reroll window (lock: a line locked; poor: not enough Honor EXP)
        else if (shotScreen == "innerwords") PoseInnerWordsShot(); // both windows, with new words
        if (shotScreen == "minimap") ShowWindow(HotkeyAction.Minimap);
        if (shotScreen is "minimapbig" or "minimapnpc" or "minimapfilter" && WindowFor(HotkeyAction.Minimap) is MinimapWindow mini)
        {
            if (shotScreen == "minimapbig") mini.SetBig();
            if (shotScreen == "minimapnpc") mini.SetNpcList();
            if (shotScreen == "minimapfilter") mini.SetFilter();
        }
        if (shotScreen is "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot") ShowWindow(HotkeyAction.WorldMap);
        // A filename with "rage" searches Rage (the Vanishing Journey branch maps); otherwise "a".
        if (shotScreen == "worldmapsearch") _worldMapWindow.OpenSearch(
            (Path.GetFileNameWithoutExtension(_shot.Path ?? "") ?? "").Contains("rage", StringComparison.OrdinalIgnoreCase) ? "Rage" : "a");
        if (shotScreen == "worldmapask") _worldMapWindow.OpenConfirm();
        if (shotScreen == "worldmapcombo") _worldMapWindow.PoseCombo(1);
        if (shotScreen == "worldmapworld") _worldMapWindow.PoseCombo(0);
        if (shotScreen == "worldmapmaps") _worldMapWindow.PoseCombo(2);
        if (shotScreen == "worldmaproot") _worldMapWindow.PoseWorld(1);
        if (shotScreen == "keys") KeyWindow?.Open();
        if (shotScreen == "keyskills") // the key window with six skills on keys 2 to 7 (the same keys sit on the strip): --hover on a key or a strip cell shows the skill tooltip
        {
            var chara = _save!.Slots[_slot]!;
            KeyBindings.Ensure(chara);
            var table = chara.KeyPresets![chara.ActivePreset];
            table["D2"] = $"Skill:{WzSkillData.EnergyBolt}";
            table["D3"] = $"Skill:{WzSkillData.Meditation}"; // a passive (an old save may keep it on a key)
            table["D4"] = $"Skill:{WzSkillData.FlameOrb}";
            table["D5"] = $"Skill:{WzSkillData.PoisonBreath}";
            table["D6"] = $"Skill:{WzSkillData.Explosion}";
            table["D7"] = $"Skill:{WzSkillData.ElementalAdaptation}";
            table["D8"] = $"Skill:{WzSkillData.DotPunisher}"; // the four V skills on 8, 9, 0 and the minus key
            table["D9"] = $"Skill:{WzSkillData.PoisonNova}";
            table["D0"] = $"Skill:{WzSkillData.ElementalFury}";
            table["OemMinus"] = $"Skill:{WzSkillData.PoisonChain}";
            KeyWindow?.Open();
        }
        if (shotScreen is "quickedit" or "quickeditswap" or "quickeditnocap") // the strip key editing: the Q cell picked; the swap shot has pressed W on it; the nocap shot has pressed five keys without cap art on cells 0..4
        {
            KeyWindow!.Open();
            if (shotScreen == "quickeditnocap")
            {
                string[] noCap = { "Back", "CapsLock", "RightShift", "NumPad0", "LeftWindows" };
                for (int cell = 0; cell < noCap.Length; cell++) KeyWindow.PoseQuickEdit(cell, noCap[cell]);
            }
            else KeyWindow.PoseQuickEdit(0, shotScreen == "quickeditswap" ? "W" : null);
        }
        if (shotScreen == "menu") ShowWindow(HotkeyAction.Menu);
        if (shotScreen == "guide") ShowWindow(HotkeyAction.Guide);
        if (shotScreen == "guidecard") ShowWindow(HotkeyAction.GuideCard);
        if (shotScreen == "vmatrix")
        {
            // the demo matrix: a few nodes at level 0 (the locked cells), some in the middle and some at the max
            var chara = _save!.Slots[_slot]!;
            chara.VPoints = 4955;
            for (int i = 0; i < VMatrix.Nodes.Count; i++)
            {
                var node = VMatrix.Nodes[i];
                int level = i % 4 == 0 ? 0 : i % 4 == 1 ? node.MaxLevel : i % 4 == 2 ? 7 : 1;
                if (level != VMatrixData.FreeLevel(node)) chara.NodeLevels[node.Id] = level;
            }
            PoseVLevel(); // --blevel: every boost node at one level (their tip)
            ShowWindow(HotkeyAction.VMatrix);
        }
        if (shotScreen is "vmatrixup" or "vmatrixfx" or "vmatrixresult" or "vmatrixreset" or "vmatrixshort")
        {
            var chara = _save!.Slots[_slot]!;
            var boost = VMatrix.Nodes.First(n => n.Kind == NodeKind.Boost);
            chara.VPoints = shotScreen == "vmatrixshort" ? 0 : 4955;
            ShowWindow(HotkeyAction.VMatrix);
            var matrix = (VMatrixWindow)WindowFor(HotkeyAction.VMatrix)!;
            if (shotScreen == "vmatrixup") matrix.ShowUpgradeForShot(boost, VMatrix.MaxAffordable(chara, boost));
            if (shotScreen == "vmatrixfx") matrix.ShowEnhancedForShot(boost, VMatrix.MaxAffordable(chara, boost), VMatrixWindow.Stage.Effect, _shot.Flyms / 1000f);
            if (shotScreen == "vmatrixresult") matrix.ShowEnhancedForShot(boost, VMatrix.MaxAffordable(chara, boost), VMatrixWindow.Stage.Result, 0);
            if (shotScreen == "vmatrixreset")
            {
                chara.NodeLevels[boost.Id] = boost.MaxLevel;
                matrix.AskReset();
            }
            if (shotScreen == "vmatrixshort")
            {
                matrix.ShowUpgradeForShot(boost, 1);
                matrix.Enhance();
            }
        }
        if (shotScreen is "vstone" or "vstonemax" or "vstoneresult")
        {
            var chara = _save!.Slots[_slot]!;
            int stone = shotScreen == "vstonemax" ? 2830630 : ItemData.Nodestone;
            Inventory.Remove(chara, "use", ItemData.Nodestone, Inventory.Count(chara, "use", ItemData.Nodestone));
            Inventory.Add(chara, "use", stone, shotScreen == "vstonemax" ? 20 : 37);
            chara.VPoints = shotScreen == "vstonemax" ? 9900 : 4875;
            ((VStoneWindow)WindowFor(HotkeyAction.VStone)!).PoseForShot(stone, shotScreen == "vstone" ? 1 : shotScreen == "vstonemax" ? 1 : 37,
                shotScreen == "vstoneresult" ? VStoneWindow.Stage.Result : VStoneWindow.Stage.Quantity);
        }
        if (shotScreen is "vstoneunlock" or "vstonefx" or "vstoneunlocked" or "vstoneunlockedpts") // Mirror World Nodestone x3 at 4875 V points: the node is locked, so 1 unlocks it and 2 give 5 each
        {
            var chara = _save!.Slots[_slot]!;
            const int mirrorWorld = 2438411;
            Inventory.Add(chara, "use", mirrorWorld, 5);
            chara.VPoints = 4875;
            var stage = shotScreen switch { "vstoneunlock" => VStoneWindow.Stage.Quantity, "vstonefx" => VStoneWindow.Stage.Effect, _ => VStoneWindow.Stage.Result };
            ((VStoneWindow)WindowFor(HotkeyAction.VStone)!).PoseForShot(mirrorWorld, 3, stage, _shot.Flyms / 1000f, shotScreen == "vstoneunlockedpts");
        }
        if (shotScreen is "vmatrixtip" or "vmatrixtip0")
        {
            var chara = _save!.Slots[_slot]!;
            chara.VPoints = 4955;
            chara.NodeLevels[VMatrix.Nodes.First(n => n.Skills.Contains(WzSkillData.DotPunisher)).Id] = shotScreen == "vmatrixtip" ? 15 : 0;
            ShowWindow(HotkeyAction.VMatrix);
        }
        if (shotScreen is "vmatrixlocked" or "vmatrixopened") // the two GemOnly nodes are locked until their gem opens them: vmatrixopened has True Arachnid Reflection opened and its upgrade box up
        {
            var chara = _save!.Slots[_slot]!;
            chara.VPoints = 4955;
            ShowWindow(HotkeyAction.VMatrix);
            if (shotScreen == "vmatrixopened")
            {
                var node = VMatrix.Nodes.First(n => n.GemOnly);
                chara.OpenedNodes.Add(node.Id);
                ((VMatrixWindow)WindowFor(HotkeyAction.VMatrix)!).ShowUpgradeForShot(node, VMatrix.MaxAffordable(chara, node));
            }
        }
        if (shotScreen is "vtransform" or "vtransformshort") // the Convert box (V points -> Nodestones): vtransform opens it on the V Matrix window with V Points 1000 and quantity 7; vtransformshort leaves the V Matrix Convert button grayed (1 V Point, under one Nodestone)
        {
            var chara = _save!.Slots[_slot]!;
            chara.VPoints = shotScreen == "vtransformshort" ? 1 : 1000;
            ShowWindow(HotkeyAction.VMatrix);
            if (shotScreen == "vtransform")
            {
                ShowWindow(HotkeyAction.VPointTransform);
                ((VPointTransformWindow)WindowFor(HotkeyAction.VPointTransform)!).PoseForShot(7);
            }
        }
        if (shotScreen is "macro" or "macrohold" or "macrobind" or "macromove")
        {
            // The demo macros: row 1 holds three skills, row 3 holds two; macrobind puts row 1 on D1 and row 3 on G.
            var chara = _save!.Slots[_slot]!;
            MacroBook.Ensure(chara);
            chara.Macros![0] = new List<int> { WzSkillData.FlameOrb, WzSkillData.ElementalAdaptation, WzSkillData.PoisonBreath };
            chara.Macros[2] = new List<int> { WzSkillData.EnergyBolt, WzSkillData.Explosion, 0 };
            if (shotScreen == "macrobind")
            {
                KeyBindings.Ensure(chara);
                KeyBindings.ApplyMacros(chara.KeyPresets![chara.ActivePreset], new() { [0] = "D1", [2] = "G" });
                KeyWindow?.Open();
            }
            else
            {
                _showSkill = true;
                _skillTab = _shot.SkillTab;
                ShowWindow(HotkeyAction.MacroList);
                if (shotScreen == "macromove") PickMacroSlot(0, 1); // the Elemental Adaptation slot comes up: its slot draws blank
                if (shotScreen == "macrohold") Hold(new BindTarget(BindKind.Skill, WzSkillData.EnergyBolt)); // the hand holds an active skill over the slots
            }
        }
        if (shotScreen is "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice")
        {
            bool petPreview = shotScreen == "cashshop" && cashDemo.StartsWith("shop-pet-", StringComparison.Ordinal);
            if (shotScreen == "cashshop" && (cashDemo is "pets-store" or "pet-equip-store" || petPreview))
                _cashShopWindow.PosePets(cashDemo == "pet-equip-store" || cashDemo.StartsWith("shop-pet-gear-", StringComparison.Ordinal));
            if (shotScreen == "cashshopfashion")
            {
                if (cashDemo.StartsWith("weapons-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(0);
                else if (cashDemo.StartsWith("hats-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(1);
                else if (cashDemo.StartsWith("outfits-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(2);
                else if (cashDemo.StartsWith("tops-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(3);
                else if (cashDemo.StartsWith("bottoms-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(4);
                else if (cashDemo.StartsWith("cape-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(5);
                else if (cashDemo.StartsWith("shoes-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(6);
                else if (cashDemo.StartsWith("gloves-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(7);
                else if (cashDemo.StartsWith("accessories-", StringComparison.Ordinal)) _cashShopWindow.PoseFashionTab(8);
                else _cashShopWindow.PoseFashion();
            }
            if (shotScreen == "cashshopbeauty") _cashShopWindow.PoseBeauty();
            if (shotScreen == "cashshopface") _cashShopWindow.PoseFace();
            if (shotScreen == "cashshopfashionoutfits") _cashShopWindow.PoseFashionOutfits();
            if (shotScreen is "cashshopreset" or "cashshopempty")
                _cashShopWindow.PoseSearch(shotScreen == "cashshopreset" ? "reset" : "zzz");
            ShowWindow(HotkeyAction.CashShop);
            if (petPreview) _cashShopWindow.PosePetShot(cashDemo);
            if (shotScreen == "cashshopfashion" && (cashDemo.StartsWith("tops-last", StringComparison.Ordinal) || cashDemo.StartsWith("bottoms-last", StringComparison.Ordinal) || cashDemo.StartsWith("hats-last", StringComparison.Ordinal) || cashDemo.StartsWith("outfits-last", StringComparison.Ordinal) || cashDemo.StartsWith("weapons-last", StringComparison.Ordinal) || cashDemo.StartsWith("cape-last", StringComparison.Ordinal) || cashDemo.StartsWith("shoes-last", StringComparison.Ordinal) || cashDemo.StartsWith("gloves-last", StringComparison.Ordinal) || cashDemo.StartsWith("accessories-last", StringComparison.Ordinal)))
                _cashShopWindow.PoseFashionBottom();
            if (shotScreen is "cashshopbeauty" or "cashshopface" && cashDemo.StartsWith("looks-bottom", StringComparison.Ordinal))
                _cashShopWindow.PoseBeautyBottom();
            if (shotScreen == "cashshopbeautygear") _cashShopWindow.PoseBeautyGear();
            if (shotScreen == "cashshopfacegear") _cashShopWindow.PoseFaceGear();
            if (shotScreen is "cashshopbeauty" or "cashshopfacegear" && cashDemo.StartsWith("tones-", StringComparison.Ordinal))
                _cashShopWindow.PoseSkin(int.TryParse(cashDemo.Split('-')[1], out int tone) && tone is >= 0 and < CharaSlot.SkinCount ? tone : null,
                    cashDemo.EndsWith("-scroll", StringComparison.Ordinal));
            if (shotScreen == "cashshopcart")
            {
                _cashShopWindow.PoseCart();
                if (cashDemo is "cart-remove" or "cart-revert") _cashShopWindow.RemoveAll();
                if (cashDemo == "cart-revert") _cashShopWindow.ClearPreview();
            }
            if (shotScreen == "cashshopladder") _cashShopWindow.PoseLadder();
            if (shotScreen == "cashshopcheckout")
            {
                if (cashDemo is "pets-checkout" or "pet-equip-checkout") _cashShopWindow.PosePetCheckout(cashDemo == "pet-equip-checkout");
                else _cashShopWindow.PoseCheckout();
            }
            if (shotScreen == "cashshopbuyall") _cashShopWindow.PoseBuyAll();
            if (shotScreen == "cashshopnotice") _cashShopWindow.PoseNotice();
        }
        if (shotScreen is "party" or "partysearch" or "partyask")
        {
            // the demo party: the shot shows the member rows and the HP panel
            PartyMembers = new[] { new PartyMember(1, "Sugar", 42, 100), new PartyMember(2, "hero", 7, 62) };
            PartyPlayers = new[] { new PartyMember(3, "Sugar", 42), new PartyMember(4, "hero", 7) };
            PartyAsk = new PartyAskEvent(1, "Sugar");
            if (shotScreen == "party")
            {
                // one live peer, so the shot also shows the bar over a head
                // (left of the party window, so the whole bar is visible)
                ApplyRemote(new RemoteEvent(false, 2, _mapSession.Id, _mover.X - 150, _mover.Y, Net.ActStand, 0, true));
                PartyHpVisible = true;
                ShowWindow(HotkeyAction.PartyHp);
            }
            ShowWindow(HotkeyAction.Party);
            if (shotScreen == "partysearch") ShowWindow(HotkeyAction.PartySearch);
            if (shotScreen == "partyask") ShowWindow(HotkeyAction.PartyAsk);
        }
        if (shotScreen is "boss" or "bosslevel" or "bossin" or "bossout")
        {
            // boss = the first implemented family (or gollux-prefixed filename on Gollux) with the level to enter it; bosslevel = one level under it;
            // bossin = inside the lobby; bossout = entered and left through the return path. The implemented difficulties are the one source.
            var wanted = Path.GetFileNameWithoutExtension(_shot.Path ?? "").StartsWith("gollux", StringComparison.OrdinalIgnoreCase)
                ? BossParty.Family(16)
                : MushTownGame.ImplementedFamilies(BossParty).FirstOrDefault();
            var open = wanted ?? MushTownGame.ImplementedFamilies(BossParty).FirstOrDefault();
            if (open != null)
            {
                var difficulty = MushTownGame.DefaultDifficulty(open)!;
                if (shotScreen == "boss") Chara!.Level = Math.Max(Chara.Level, difficulty.LevelMin);
                if (shotScreen == "bosslevel") Chara!.Level = difficulty.LevelMin - 1; // one under: still open, whatever the demo level is
                if (shotScreen is "bossin" or "bossout")
                {
                    Chara!.Level = difficulty.LevelMin;
                    EnterBossLobby(open);
                    if (shotScreen == "bossout") LeaveBoss();
                    _loadBeat = 0; // shots skip Update: the black beat would never end
                }
            }
            ShowWindow(HotkeyAction.Bosses);
            if (open != null) _bossWindow.PoseForShot(open.Id);
        }
        if (shotScreen is "bossenter" or "bossentermember")
        {
            // bossenter = lobby with Boss Entry window open (gollux-prefixed filename uses Gollux); bossentermember = member view (ENTER greyed).
            var wanted = Path.GetFileNameWithoutExtension(_shot.Path ?? "").StartsWith("gollux", StringComparison.OrdinalIgnoreCase)
                ? BossParty.Family(16)
                : MushTownGame.ImplementedFamilies(BossParty).FirstOrDefault();
            var open = wanted ?? MushTownGame.ImplementedFamilies(BossParty).FirstOrDefault();
            if (open != null)
            {
                EnterBossLobby(open);
                _loadBeat = 0; // shots skip Update: the black beat would never end
                ShowWindow(HotkeyAction.BossEnter);
                if (shotScreen == "bossentermember") _bossEnterWindow.PoseMemberForShot();
            }
        }
        if (shotScreen == "chars2") _page = 1; // empty page: the demo fills page 1 only
        if (shotScreen == "job2") { _jobPage = 1; _jobPick = 14; } // second card page: proves paging draws other classes
        if (_screen != Screen.Game) ZeroCamera(); // menu shots draw in screen pixels
        if (shotScreen == "server") _hosts = new List<FoundHost> { new("192.168.1.4", Net.Port, "ACCEYURIKO") };
        if (_screen == Screen.Setup) { _name = "newhero"; _focus = "name"; }
        if (shotScreen != null) GameLog("MushTown saves menu shot");
    }

    // --vlevel: the DoT Punisher node of the shot's character stands at that level (0 hides the skill on the V page); --clevel: every common node does; --blevel: every boost node does; no option, no change.
    private void PoseVLevel()
    {
        if (_shot.VLevel >= 0) Chara!.NodeLevels[VMatrix.Nodes.First(n => n.Skills.Contains(WzSkillData.DotPunisher)).Id] = _shot.VLevel;
        if (_shot.CLevel >= 0)
            foreach (var node in VMatrix.Nodes.Where(n => n.Kind == NodeKind.Common)) Chara!.NodeLevels[node.Id] = _shot.CLevel;
        if (_shot.BLevel >= 0)
            foreach (var node in VMatrix.Nodes.Where(n => n.Kind == NodeKind.Boost)) Chara!.NodeLevels[node.Id] = _shot.BLevel;
    }

    // --screen enhance: the first worn piece of the demo carries the numbers the three pages show (17 stars, a four-line
    // flame, an Epic potential; --stars overrides the star count). They are staged for the picture only: the tickets named
    // in HudEnhance.cs own the real rolls, and the window reads whatever the piece's record holds. Returns the piece's Uid.
    private int PoseEnhance(EquipPiece? piece)
    {
        if (piece == null) return 0;
        piece.Enhance = new EquipEnhance
        {
            Stars = _shot.Stars >= 0 ? _shot.Stars : 17,
            Grade = PotentialGrade.Epic,
            Flame = StagedFlameOf(_items[piece.ItemId]),
            Potential = new List<EnhanceLine>
            {
                new(StatKey.INT, StatValueType.PERCENT, 6, 2), // line 1 at the piece's Epic grade
                new(StatKey.INT, StatValueType.PERCENT, 3, 1), // lines 2 and 3 one grade lower (Rare), as the roll gives them
                new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 1),
            },
        };
        return piece.Uid;
    }

    // The four staged flame lines of the shots (--screen enhance, --flame): values the 140 tables produce, one single
    // (INT 24 at T3), one double (STR, DEX 16 at T4), Max HP (840 at T2) and Magic ATT (3 at T3).
    private static List<EnhanceLine> StagedFlame() => new()
    {
        new(StatKey.INT, StatValueType.FLAT, 24, 3),
        new(StatKey.STR, StatValueType.FLAT, 16, 4, StatKey.DEX),
        new(StatKey.MAX_HP, StatValueType.FLAT, 840, 2),
        new(StatKey.MATT, StatValueType.FLAT, 3, 3),
    };

    // The flame lines a shot puts on a piece: a real roll of the --flameroll seed, the percent set (--flamepct) or the point set (the default).
    private List<EnhanceLine> StagedFlameOf(ItemData item) =>
        _shot.FlameRoll >= 0 ? Flame.RollFlame(item, new Random(_shot.FlameRoll)) : _shot.FlameTiers ? StagedTierFlame() : _shot.FlamePct ? StagedPctFlame(item) : StagedFlame();

    // The staged lines of --flametiers: one line of each tier T4..T7, the values of the 140 tables, in an order that sorting by name changes (it gives INT, Magic ATT, Max HP, STR + DEX).
    private static List<EnhanceLine> StagedTierFlame() => new()
    {
        new(StatKey.STR, StatValueType.FLAT, 20, 5, StatKey.DEX),
        new(StatKey.MAX_HP, StatValueType.FLAT, 2520, 6),
        new(StatKey.MATT, StatValueType.FLAT, 7, 7),
        new(StatKey.INT, StatValueType.FLAT, 32, 4),
    };

    // The staged percent flame lines (--flamepct): what a percent roll would give, with the values of the tier tables of the report (All Stats T x 1%, Boss Damage T x 2%, Damage T x 1%, Speed and Jump T x 1, Max MP as Max HP).
    // A weapon has Boss Damage and Damage, any other piece Speed and Jump.
    private static List<EnhanceLine> StagedPctFlame(ItemData item) => new()
    {
        new(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 6, 6),
        item.Slot == "Wp" ? new(StatKey.BOSS_PCT, StatValueType.FLAT, 10, 5) : new(StatKey.SPEED, StatValueType.PERCENT, 4, 4),
        item.Slot == "Wp" ? new(StatKey.DAMAGE_PCT, StatValueType.FLAT, 5, 5) : new(StatKey.JUMP, StatValueType.PERCENT, 3, 3),
        new(StatKey.MAX_MP, StatValueType.FLAT, 840, 2),
    };

    // The three staged potential lines of the equipui shot (--potential): the 140 table's Epic/Rare values; line 1 is at the piece's grade, lines 2 and 3 one grade lower
    // (Rare stays Rare), like a real roll, so the tooltip's squares show the grades (a Unique piece: a yellow square and two purple).
    private static List<EnhanceLine> StagedPotential(PotentialGrade grade)
    {
        int low = Math.Max(1, (int)grade - 1);
        return new()
        {
            new(StatKey.INT, StatValueType.PERCENT, 6, (int)grade),
            new(StatKey.MATT, StatValueType.PERCENT, 3, low),
            new(StatKey.MAX_HP, StatValueType.PERCENT, 3, low),
        };
    }

    // The hat's staged lines instead (--potential legendary): a cooldown line and two Ignore Defense lines, all Legendary (the
    // only grade that rolls them).
    private static List<EnhanceLine> HatPotential() => new()
    {
        new(StatKey.CDR_SECONDS, StatValueType.FLAT, 2, 4),
        new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 35, 4),
        new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 40, 4),
    };

    // --twin: two gloves of one kind in the bag, the numbers on the second only; returns the Uid of the one the window shows.
    // Two stacks of the weekly crystal: one killed alone, one by six players (their own prices, so their own cells).
    private void AddShotCrystals(CharaSlot chara)
    {
        foreach (long price in new[] { 81_000_000L, 13_500_000L })
            Inventory.TakeIn(chara, "etc", ItemData.WeeklyPowerCrystal, 10, null, price: price);
    }

    private int PoseTwinGloves() => StageTwinGloves()[_shot.Twin].Uid;

    // Two gloves of one kind in the bag (plain, strong); the staged numbers sit on the strong one only.
    private List<EquipPiece> StageTwinGloves()
    {
        var chara = _save!.Slots[_slot]!;
        Inventory.AddPiece(chara, chara.NewPlainPiece(ItemData.StarterGloves));
        Inventory.AddPiece(chara, chara.NewPlainPiece(ItemData.StarterGloves));
        var gloves = chara.GearBag!.Where(p => p?.ItemId == ItemData.StarterGloves).Select(p => p!).TakeLast(2).ToList();
        PoseEnhance(gloves[1]);
        return gloves;
    }
}
