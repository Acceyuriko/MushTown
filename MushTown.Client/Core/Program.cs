using System.Globalization;
using MushTown.Client;
using MushTown.Shared;

// UI numbers use English formatting: thousands separators stay ','. The HUD
// comma comes from Widgets.cs's GetSmall, not from the digit art.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// [--perf] [--host | --join <ip>] [--shot <file.png | file.jpg> [--skin <0..42>] [--map <id>] [--mapms <ms>] [--spine <id>] [--spinepage <key>] [--anim <name>] [--ms <ms>] [--noflip] [--bossmob <id>] [--bossat <x,y>] [--bosshp <1..100>] [--bosshide <slot,...>] [--bossmark <1..10>] [--bossdmg <n>] [--bossfx <effect>[:<anim>]] [--bosswarn <attack7|attack8>:<x,...>] [--bossfade <0..100>] [--bosscastfx <skillId>] [--eyefade <0..100>] [--eyethrow] [--bossarms] [--bossregen] [--armslam <1..8,...>] [--armclap <1..3,...>] [--armgrab <hold|hold_stand|hold_fail>:<1|2|3|5|6|7>] [--bossstatues] [--bosspetrified] [--bossflame] [--bossflame2] [--bosswall] [--travel <id> [--bosspreload <n>]] [--action <name>] [--frame <n 0-based>] [--facing left|right] [--screen saves|server|chars|chars2|job|job2|setup|loading|delete|inv|invtrace|use|dropqty|dropqtymax|cashuserename|invscroll|stat|stat2|stat200|death|equipui|equipsetpart|equipcompare|enhance|enhancebagfull|tracetransfer|tracetransferempty|tracetransferdone|tracetransferreject|decorations|arc|arcask|arcfx|hyper|hyperlv|hyperpop|hyperpopdrag|hyperup|hyperreset|hyperhover|hyperhovermax|inner|innerlegendary|innerreset|innerresetlock|innerresetpoor|innerwords|damageskins|damageskinsempty|damageskinsselect|damageskinsdeleted|damageskinsask|dec|etc|hud|fashionworn|skill|skillscroll|quest|questask|questforfeit|questpick|talk|settings|settingsrates|settingseffects|shop|shopscroll|shopnotice|minimap|minimapbig|minimapnpc|minimapfilter|worldmap|worldmapsearch|worldmapask|worldmapcombo|worldmapworld|worldmapmaps|worldmaproot|keys|keyskills|quickedit|quickeditswap|quickeditnocap|menu|guide|guidecard|macro|macrohold|macrobind|macromove|party|partysearch|partyask|boss|bosslevel|bossin|bossout|bossenter|bossentermember|cashshop|cashshopfashion|cashshopfashionoutfits|cashshopreset|cashshopempty|cashshopcart|cashshopladder|cashshopbeauty|cashshopbeautygear|cashshopface|cashshopfacegear|cashshopcheckout|cashshopbuyall|cashshopnotice|vmatrix|vmatrixup|vmatrixfx|vmatrixresult|vmatrixreset|vmatrixshort|vstoneinv|vstone|vstonemax|vstoneresult|vstoneunlock|vstonefx|vstoneunlocked|vstoneunlockedpts|vmatrixlocked|vmatrixopened|vmatrixtip|vmatrixtip0|vtransform|vtransformshort] [--skilltab <0|1|2|3|4|5>] [--tab <star|flame|potential|trace>] [--stars <0..30>] [--mesos <n>] [--fx <success|fail|destroy|protected|fullwait|fullsuccess|fulldestroy|potchoice|potchoiceflip|potchoicerank|potshow|potrankup|flameeternal|flameblack|flamechoice|flamekeepold|flamekeepnew|transfer>] [--flame] [--flamepct] [--flameroll <seed>] [--flametiers] [--weapon] [--potential <rare|epic|unique|legendary>] [--twin <plain|strong>] [--vlevel <0..30>] [--blevel <0..60>] [--clevel <0..30>] [--talk <npc>] [--job <id>] [--hit | --skill <id> [--weak] [--ignite] [--meteor] [--sturdy] [--ifrit] [--down] [--step <cast|fly|recast|hop|die|revive|lift|land|slay>:<n>]... [--flyms <ms> [--recast <ms>] [--hop <map>]] [--blocks <1..11>] [--standoff <px> [--comein <ms>]] [--mp <n>] [--hp <n>] [--move] [--peer] [--nofx] [--peerfx] [--lock <swing|rope> [--at <x>,<y>]] | --drop | --mark <1|2|3> | --drain <0..5> | --hurt [--hurtblink | --hurtmiss] | --hurtpre | --teleport <left|right|up|down> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>] [--teleportpre] [--teleportfrom <rope|swing>] | --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] | --rope --at <x>[,<y>] [--flyms <ms>] [--peer]] [--dmg <n>] [--dmgskin <id>] [--crit] [--show] [--wear] [--wear-only <slots>] [--totemwin] [--arcwin] [--equippage <pet|android>] [--totems <0..3>] [--aiticks <n>] [--worldhurts] [--deaths <0..5>] [--bosskill] [--bosscharge <ms>] [--bossbody <slam|safe|rocks|dive>:<ms>] [--revive] [--hover <x,y> [--press]] [--exp <0..100>] [--timers <0..239>] [--cdskip <1..100> (only with --screen keyskills --timers <1..239>)] [--cdr <1..30> (only with --screen keyskills --timers <1..239>)] [--passivelv] [--aim <1..5>] [--ownfx <0..100>] [--otherfx <0..100>] [--noshake] [--status <stun|slow|reverse|poison|blind>] [--minionhit <8800113..8800116>] [--mobpower] [--potioncd <1..10>]]
// --host runs a server plus this client; --join connects to a host. Net and
// --shot never mix (a screenshot has no peers). No argument means menus.
// --perf draws a live performance overlay over the game (FPS, frame/Update/Draw/Pump ms, AssetLoader backlog). It is
// for the live game only and never appears in a --shot; without it the overlay costs nothing.
// --sure-enhance (a test switch for acceptance, any build, this machine only: it is not saved and not sent to peers) makes every Star Force attempt of the enhancement window a success: it still
// costs the same and adds 1 star, never fails or destroys, and stops at the star cap. The window shows a small "TEST: always success" line on the Star Force page. It also works with --shot.
// --enhance-start-stars <0..30> (the same kind of test switch, together with --sure-enhance or alone): a piece with no stars that is put into the enhancement window gets that many stars
// (it really has them from then on, like a piece enhanced that far: stats, save and doll follow). A piece that already has stars is never changed. 0 = off. A number outside 0..30, or none, prints the usage. Use it with level 140 pieces only (a lower level piece has a lower star cap and would get more stars than it can have).
// The window shows "TEST: start at N stars" on the Star Force page.
// --final-ratio <x> (a test knob for boss tuning, any mode: menus, --host, --join and --shot): every hit's final damage is multiplied by x.
// Default 1: without it nothing changes. It is a launch argument, not a saved setting. In net play the host's value rules: the host's server
// judges the damage, and a joiner's value is ignored (the rates frame has no such field on purpose: it is not a world rate).
// --shot is headless: no window is ever shown, so no window takes the focus and no black window flashes (the shot is drawn
// into a render target and saved from there; MushTownGame.RunHidden). --show opens the window instead (full screen, shown
// until the shot is saved). A shot loads each texture when it is first drawn (TextureCache), not all of them at start-up, and
// SDL_DIRECTINPUT_ENABLED=0 saves about 0.4 s per shot (it only skips the game controller search). scripts/shot-batch.py runs a list of shots, several at a time, with that variable set;
// scripts/shot-suite.txt is the full list and scripts/shot-compare.py compares two runs byte for byte. The notes of each pose live in the comment blocks below and beside the pose block in GameShotScreen.cs.
// A shot proves only the posed picture (layout, chosen art, layer order, text). It does not prove the load manifest (a shot
// loads textures on first read; live play reads the upfront lists — see HudFiles), sound (shots are silent), real time passing
// (poses stage ages and alphas by hand), real input (the hover is parked, never typed or clicked) or real networking (shots
// never mix with --host/--join). Those five need a live hand test or the matching logic test (T-20261221233534 A1).
// Adding or removing a --shot option touches these files: Program.cs (the parse, the checks and the usage), ShotOptions.cs (the record the parse fills), GameShotScreen.cs (the screen
// table and the pose block; GameShot.cs holds the skill poses) and, for a screen, MushTownGame.cs (the gameShot list).
// --skin <0..42> picks the shot demo's skin (0 is the default).
// --map <id> picks the map. --frame <n> counts from 0; when it is not 0 it also
// overrides the frozen Spine frame, and the create-character page uses it to pose the
// idle frame of the little character. --skilltab <0..5> picks the skill window
// page (0 the beginner page, 1..5 the pages I..V; default 1): the job pages hold
// the skills of the --job class, a job with no skills has empty pages.
// --mapms <ms> poses the map's Spine backgrounds and objects at that animation time (0 = first frame).
// --spine <id> previews that Boss Spine rig alone on a plain background (setup pose, or the --anim frame; no map or HUD; 8800102 is exported).
// --spinepage <key> (with --spine or --bossmob) uses that phaseAtlas page instead of the main page (8800102: main, 3 or 4; only the page changes).
// --anim <action|animation> (with --spine) plays a WZ action through the rig's action map (e.g. stand, attack4, die1) or a skeleton animation name (e.g. 01_stand) at --ms.
//   With --bossmob it is the staged MobArt action (a WZ action name, e.g. stand, attack4, die1, or hit1 to prove the fallback).
// --ms <ms> (with --spine/--bossmob and --anim, or with --bossfx or --bosswarn) is the exact animation time; the same action and time give the same pose. Default 0.
// --ownfx <0..100> / --otherfx <0..100> (game shot) draw my skill effects / the other players' at that opacity; --noshake switches the screen shake off. A shot takes these from the command line, never from data/settings.json (default 100, 100, on).
//   --peerfx (with --skill) puts another player (id 2, plate "peer") 300 px beside the caster, who casts the same skill at the same moment (the cast as a peer's message brings it): his effects are "the other players'".
// --screen settingseffects poses the settings window on its Effects page.
// --noflip (with --spine and --anim) is a preview switch for acceptance: it ignores the animation's flipX and flipY timelines and draws the setup flips (default: use the timelines).
// --bossmob <id> (game shot; alias --bosspose) stages one Spine mob (8800102) in the map before the player; --bossat <x,y> is its feet. A Gage boss (8800102) always shows the MobGage top bar (full at 100%, with a gap in the fill below); an arm (8800103) shows no top bar.
//   --at <x[,y]> places the player's feet there instead (on the ground nearest below y), --job poses the player's class.
//   --bosshp <1..100> stages its HP percent (default 100: full top bar, no head-top green bar); --bosshide <slot[,slot...]> hides slots (e.g. L_arm,L_arm_b,R_arm);
//   --bossmark <1..10> sets Poison Chain layers over its head; --bossdmg <n> makes one real ApplyHit (a damage number; it never kills).
//   --bossfx <effect>[:<anim>] starts one WZ spine_effect sub rig of the staged mob (8800102: body_attack, puple, blue, red);
//   --ms advances it and the mob. It is a preview switch only: no WZ trigger mapping is implied.
//   A spine_effect also starts from a WZ event of the main skeleton when an event and a sub rig animation have the same name
//   (8800102 bust_1..4 -> body_attack). The mapping is inferred: WZ has no explicit field. --bossdmg starts HitBlendEffect
//   (alpha, rgb, loopCount and delay are from WZ; the on/off timing inside each loop is inferred).
//   --bossfade <0..100> stages the body's spawn-fade opacity percent (default solid; the live body fades in over 1 s from its spawn frame).
//   --bosscastfx <skillId> spawns that skill's cast effect at the staged boss's feet, mid-effect (the front-layer proof: the Zakum body draws over DrawFx).
// --eyefade <0..100> (game shot, with --map whose altar exists) stages the eaten Eye's ground shadow (the 1 s ground fade) at that opacity percent.
// --eyethrow (game shot, with --map whose altar exists) stages the Eye mid-throw at the altar (half-way through the 400 ms drop throw; the fade starts only on landing).
// --bosswarn <attack7|attack8>:<x,...> (with --bossmob 8800102; T-20261222220533): the body's stage 3 attack picture on the ground at each x, on the body's ground height, played to --ms
//   (attack7 = the green box, 3240 ms; attack8 = the falling rock, 2400 ms: yellow circle from 0, rock from 960, burst from 1560). The body itself: --anim attack7 (jumps up, gone from 1733 ms),
//   attackAfter7 (lands), attack9 (digs down, gone from 1367 ms), skillAfter7 (comes out). Stage 3 look: --spinepage 4 --bosshide L_arm,L_arm_b,R_arm.
// --armslam <arm,...> / --armclap <row,...> (with --bossarms; T-20261222220524): the chosen arms (Arm N = mob 8800102+N) play their slam (skill1, ground circles at 0..1.63 s, then the hands
//   come down) / the arms of those rows (1 upper = Arm 5, 2 middle = Arm 6, 3 lower = Arm 7) play their clap (skill3: warning line 0..2.5 s, the hands at 2.07 s, the laser from 2.1 s). --ms is the time
//   in the action (both start together). The side platforms only stand with --bossflame. From --ms 1630 on, a player (--at) in a slamming arm's circle is hit (100% of the max HP, T-20261222220526),
//   and from --ms 2100 on one in a clapping arm's row (T-20261222220528; with --bossflame --at can put him on a side platform, and with --at in the fire on the floor he is burnt once from full HP, 40%):
//   --manawave boost --hold <ms> puts him up in the air first, --job 210 --clevel 30 --skill 400021060 casts Ethereal Form first; the console prints his place and HP.
// --armgrab <hold|hold_stand|hold_fail>:<arm> (with --bossarms; T-20261224152013): a grab arm (Arm 1, 2, 3, 5, 6 or 7; 4 and 8 cannot grab) plays that part of the grab at --ms. In hold_stand, and in
//   hold from 500 ms (the catch) on, the player stands in its hand (his middle on the Hand bone), drawn in the layer order, so the arms cover him (user 2026-12-24); hold_fail comes back empty. Picture only (the fight's rules: BossFight.TickGrabs).
// --status <stun|slow|reverse|poison|blind> (T-20261222220531, reverse T-20261222220539, poison and blind T-20261224201227; plain game shots, with --map): the status goes on the character through the real entry (ApplyPlayerStatus): the Stun mushrooms turn on his head, or the Slow
//   spider web hangs over him, or the Reverse picture (--ms does not matter: the first frame). With --peer another player 150 px to his left has the other one (with reverse: the same one), as his State says it.
// --potioncd <1..10> (with --map 280030000): the potion cooldown has that many seconds left, so the potions on the quick slots, in the bag (--screen use) and in the pet
//   auto-potion boxes (--screen equipui with a pet-potion name: all three at once) show the countdown.
// --minionhit <8800113..8800116> (with --map; T-20261224201227): that summon's hit on the character (damage, status, hit picture), --ms after it; --peer: on another
//   player 150 px to his left, as his State says it. --mobpower (with --bossstatues): the Boogies' power-up on the statues, --ms after it (effect and icons).
//   With --status blind and --minionhit 8800116, --ms also brings the cloth down and the screen is black but round the character.
// --bossarms (with --bossmob 8800102) stages the fight's eight arms (8800103..8800110) at the staged body's own origin (the rigs carry each arm's place), solid; --bossregen (with --bossarms) stages them mid-regeneration (the regen opening, 0.3 s into its 2 s shaping); --bossstatues stages the body's ten statues (8800111..8800115, twice each); --bosspetrified stages one petrified regen mob (8800130) beside the body. --bossflame/--bossflame2 stages the fight's Fury's Flame (8800117, or its revive stage 8800120) on its fixedPos ground (the side platforms stand with 8800117 only); --bosswall stages the Stone Wall (8800118) at the body's ground spot.
// --drop may ride --bossmob (the layer shot: PoseBossMob poses the bag drop at the player's feet too).
//   The shot log prints its action, animation name/time, page, HP, body size and whether the finished die1 was removed from the map.
// --bosspreload <n> (with --travel <bossMap>) advances n preload steps and keeps the black progress bar for screenshot checks.
// --hover <x,y> parks the mouse at that point (1366x768 game coordinates, which are also the pixels of the saved picture); every tooltip is drawn from it.
// --press (needs --hover) holds the mouse button down on that point: the button there draws its pressed art (the art buttons have normal, hover and pressed states).
// --screen settings poses the Sound page. --screen settingsrates poses World Rates with default rates.
// The picture is always GameWidth x GameHeight (1366x768), whatever the screen is: one file pixel is one game pixel. The extension of the file picks the format:
// .png is lossless (for pixel evidence), .jpg and .jpeg are jpeg (small, for acceptance pictures; MonoGame fixes its quality at 90); any other extension is refused.
// --hit plants the player mid-swing next to the first mob (game shots only).
// --dmg <n> poses one floating damage number with value n (game shots only);
// --dmgskin <id> draws that number, or the --hit number, with the given damage
// skin (0 = basic). --crit forces the posed number's critical art (and a
// --hit/--skill shot's build to 100% crit rate, so the real chain crits).
// --skill <id> poses that Fire/Poison skill: a damage skill freezes mid-effect with judged hit sparks, Elemental Adaptation
// (the buff) casts for real (the shield, its timer), a skill with no effect yet (SkillTraits.NoEffectYet; no skill is one now) casts for real and shows its notice in the chat. So does a skill that needs Ifrit (Elemental Fury) when the shot has no --step cast:2121005, any other id is refused. --skill rides with --screen skill for window shots
// (buff timers, cooldowns); --skilltab picks the window tab.
// --down (with --skill 400001036) presses Down with the Erda Shower key: the real fountain cast (Erda Fountain), not a direct server call.
// The notes of each skill pose (which --flyms shows what, what --recast and --hop do for it) are in that skill's file header: MushTown.Shared/Skills/FirePoison/<Skill>.cs.
// --hover <x,y> at the buff bar (the icons stand at the top right) shows the tooltip of the buff there.
// --step <kind>:<n> (with --skill, repeatable) lists the steps of the skill pose in the order they run: cast:<id> casts that skill (cast:<the --skill id> is the main cast, with its --flyms run; without it in the list the main cast runs
// first), fly:<ms> runs the world that long, recast:<ms> casts again and runs that long (needs --flyms), hop:<map> changes map in the local world (needs --flyms and --skill 2121005; a fly step then runs on there), die:<ms> the character dies and the world runs that long (Ifrit is hidden), revive:<ms> the character revives (the real Revive) and the world runs that long (Ifrit comes back), lift:<px> puts the character that many px up in the air (the world does not run: a fly step follows; Ifrit flies up after him), land:<ms> puts him back on his ground and the world runs that long, slay:<ms> kills every mob of the map at once (no drops, no respawn) and the world runs that long (a pose that needs a kill: Poison Chain's crystal).
// The old --ifrit, --recast and --hop stay for one more version (they cannot be mixed with --step); each one is turned into steps: --ifrit (with another --skill) is cast:2121005 fly:2000 cast:<the --skill id>, Ifrit is up and
// attacking for 2 s, then the --skill cast follows with its own --flyms: Ifrit and the mobs keep moving after it (Flame Sweep once stopped them). --recast <ms> is recast:<ms>. --hop <map> is hop:<map> fly:<--recast ms, at least 100>:
// the world changes map after the run and --recast then runs ms more there. --blocks <1..11> (with --skill 2111011) blocks that many
// statuses after the cast (the details are in Ifrit.cs and ElementalAdaptation.cs).
// --totemwin (only with --screen equipui) opens the totem window (T-20261211092222): the game starts with it closed, the VALUABLE button on the Equipment page opens it; the default shots show it closed. Hover the button at 640,587 for its hover art.
// --totems <0..3> (only with --screen stat, stat2 or equipui) keeps only that many of the three worn totems (boxes 1 up; the default is all three): the stat window's Attack, Magic Attack, Arcane Power and Sacred Power change with them (T-20261208121126). On --screen equipui the totem window is closed by default, so to see the totems leave in the small window give --totemwin too (--totems 2 --totemwin shows two cells filled).
// --exp <0..100> (only with --screen stat200) gives the fresh level 200 character that share of the EXP its level needs: the EXP bar fills that far and its tip (--hover on the bar) shows it.
// --timers <0..239> (any game shot, needs --job) stages the countdowns of the key window, the quick slots and the skill window: 0 stages nothing; with a number
// above 0 the shield is cast and spent for real (10 blocks) and its cooldown is aged until that many seconds are left. Its resistances are always on, cast or not (--screen stat2 with --job 210: the status resistance row shows
// the share of the status duration it cuts).
// --passivelv (only with --screen skill and --job) gives the demo character an Inner Ability line of Passive Skills +Level (+1 level for the 4th job passives): --skilltab 3 shows Infinity, Arcane Aim and Buff Mastery at level 31 of 30 (Buff Mastery 11 of 10).
// --cdskip <1..100> (only with --screen keyskills and --timers above 0) gives the demo character an Inner Ability line of Cooldown Skip with that percent (the lines are shown through the new character's page): with 100 the ten blocks of Elemental Adaptation start no cooldown, so its icon in the key window, the quick slots and the skill window is not grey (without it: grey with the time left).
// --arcwin (only with --screen equipui) opens the Arcane Equipment window beside the equipment window, so the SYMBOL button shows its pressed art (T-20261211110132).
// A plain game shot with a filename that starts looks-worn takes the hat off, buys Ciel Hair and Phantom Face and wears them; with --action jump --frame 0..3 it shows each of the hair's four jump frames.
// --screen cashshopcart with cart-remove.jpg or cart-revert.jpg applies Remove All, then Revert for the second shot.
// --screen cashshopbeauty or cashshopfacegear with a filename starting tones- opens Skin Tones. Use tones-0- through tones-42- to preview one (ending -scroll scrolls to its row).
// --screen cashshopbeauty or cashshopface with a filename that starts looks-bottom shows the Beauty list scrolled to its last row, with its last look on the preview.
// --screen cashshop with filename pets-store or pet-equip-store shows that Utility category; --screen cashshopcheckout with filename pets-checkout or pet-equip-checkout shows its purchase.
// --screen cashshop with filename shop-pet-<step> opens Utility / Pets and makes the pet preview steps by the real double click (T-20261212200505):
// shop-pet-preview previews Dusk (5002197) alone; every other step previews the Fashion weapon 1701000 first and Dusk second (shop-pet-mix stops
// there); -swap then previews 5002561 in Dusk's place, -off double clicks Dusk again, -single buys Dusk alone, -buyall opens the CHECK OUT
// of the cart, -bought buys the cart, -removeall presses Remove All, -poor leaves 1,000 mesos and buys the cart (the not-enough notice), -full
// fills the CASH bag with pet equipment and buys the cart (the full-bag notice). --screen inv / dec with filename shop-pet-bag buy the same
// cart by the shop's rule before the shot and show the CASH tab / the DEC bag (DEMO DATA).
// --screen cashshop with filename shop-pet-gear-<step> opens Utility / Pet Equip and previews pet equipment by the real double click (T-20261213205906):
// -nopet double clicks the generic Luna Crystal Key 1802653 with no pet in preview (the "Preview a pet first." notice), -generic previews Dusk (5002197)
// and then 1802653 (the key is drawn on Dusk), -specific previews Mazurka (5002561) and then its own 1802969, -wrong previews Dusk and then 1802969 (the
// "does not fit" notice, nothing changes).
// --screen equipui with filename worn-bagfull fills the EQUIP bag to 128 of 128 (DEMO DATA), shows the notice a worn piece dropped on a bag cell gets (the piece stays worn, the hand is empty) (T-20261213205906).
// --screen equipui with filename pet-slots shows three equipped pets and one in CASH; pet-slots-full shows the three-pet limit notice; pet-slots-bagfull shows the full-bag notice.
// --screen equipui with a filename that starts pet-gear shows the same three pets, each wearing the piece the export lists for it, with one spare piece in CASH: pet-gear-worn
// shows the tip of the last pet's piece, pet-gear-pet-hover the tip of a pet, pet-gear-empty the middle pet with an empty box (the arrow over it), pet-gear-bagfull the CASH
// bag at 128 of 128 and the full-bag notice, pet-gear-page-all the three pets and their three pieces with the mouse away. pet-gear-pickup-held carries the second pet's
// piece off its box with the cursor at 640,620 (over the bottom Jump key hint; --hover overrides it), pet-gear-pickup-cell carries it with the cursor on CASH cell 7, and
// pet-gear-pickup-bagfull has it in hand with the CASH bag at 128 of 128 and the full-bag notice. The rest of the name is free (pet-gear-worn-3 is the
// same pose); every pet-gear shot carries the DEMO DATA mark.
// --screen equipui with a filename that starts pet-labels shows the Pet page's empty-slot labels: pet-labels-empty has no pet (all 12 labels show),
// pet-labels-mixed has one pet wearing its gear with both PET SKILL icons and a registered HP potion (the other two pet cells and the MP box are empty),
// pet-labels-skills has one pet with both icons. The CASH bag is open for the DEMO DATA mark; every pet-labels shot carries it.
// --screen equipui with a filename that starts pet-potion shows three pets and the two auto-potion boxes with the USE bag open: pet-potion-hpmp holds a Red Potion in HP and a
// Blue Potion in MP (hover the HP box for its tip), pet-potion-same one Power Elixir in both boxes (hover the MP box), pet-potion-empty the same with none left in the bag (the
// shot removes every bottle, so the empty registrations clear and both boxes return empty; adding bottles again does not register it), pet-potion-picked carries the HP potion
// off its box (the cursor at 640,620; --hover overrides it). The rest of the name is free (pet-potion-hpmp-2 is the same pose); every pet-potion shot carries the DEMO DATA mark.
// --screen equipui with a filename that starts pet-pickup shows the Pet page and the CASH bag: pet-pickup-empty the page with no pet (the bag holds four pets and an
// ordinary CASH stack of 3: the stack keeps its count, the pets show none), pet-pickup-filled three pets with the last one wearing its piece, pet-pickup-cancel the page
// after the shot itself took that pet back with PetEquipment.TakeOff (not a double click: the pet and its piece sit in a cell each), pet-pickup-bagfull the same with a
// full CASH bag and the notice, pet-pickup-wide the wide bag with the window moved right so every piece shows, pet-pickup-scroll the small bag scrolled to the rows that
// hold the pets (the pets and their pieces show no count, the ordinary stack of 3 among them does). Every pet-pickup shot carries the DEMO DATA mark.
// --equippage <pet|android> (only with --screen equipui) opens that page of the equipment window. The shot named pet-thresholds shows HP 100%, MP 37%; the normal Pet shot shows both at 0. --screen decorations is the Outfits page.
// A world shot (no --screen) whose filename starts pet- wears three pets through the real Pet page and shows them in the world (T-20261212142742,
// T-20261214104049): pet-follow-three them standing beside the demo, pet-follow-walk him walking with them after him, pet-follow-async the player
// turned while one pet is already in its turn and another stands (each drew its own wait, T-20261221002830), pet-follow-turn the player
// turned round and the pets on the back-of-the-head frame of their turn, pet-on-rope (--map 1010000: the default map has no rope) him on the rope
// with the three pets piled on his back. The pets crossing to him after his feet moved (T-20261212142949, T-20261214230020) wear one pet and
// --map 1010000 (or 1000000 for pet-back): pet-jump the pet in the air on its diagonal way from the 155 floor to the 95 floor, pet-drop it
// falling off the -85 floor toward him (--map 1010000), pet-try it jumping toward the 95 floor 120 px above the 215 floor (out of the
// 75.1 px jump) and falling back to try again, pet-back (--map 1000000) it walking after a Teleport across the town floor; pet-follow-teleport
// (--map 1010000) it going onto the rope's back with its teleport burst on the middle frame, pet-follow-recall (--map 1000000) it recalled
// beside the player 710 px away (over the 400 px rule) with the same burst. The exact name pet-pickup poses the three pets with three drops resting on the demo's
// ground and the bag open for the DEMO DATA mark (T-20261215142552); the automatic pickup is proved by the frame-step tests, not by this picture.
// A world shot whose filename starts pet-peer- shows the pets of ANOTHER player on our screen (T-20261212142743; --shot never touches the net, so his list goes through the real
// frame instead): the demo wears the pets through the Pet page, his list is encoded as the frame the server relays and read back by the reader NetClient uses, the pets leave the
// demo, and the demo becomes peer 2 (150 px to the left of us, plate "peer") whose State goes through ApplyRemote and whose list goes through ApplyPetState, so every pet in the picture
// came from the net path and runs the follow rules of the screen that looks. pet-peer-stand the three pets (Dusk, Mazurka, Florian) standing beside him, pet-peer-walk him walking
// 20 frames with them after him, pet-peer-look (-generic) the same three wearing their own pieces (the Luna Crystal Key), pet-peer-rope (--map 1010000) him on the rope with the pets
// on his back, pet-peer-recall (--map 1000000) him 450 px away in one State: one pet (Dusk) is put beside him with its teleport burst on the middle frame (the 400 px rule, T-20261212142743).
// The place of a pet on another player's screen can differ from the owner's own screen: only the list of pets and what they wear is sent, not where they stand.
// --screen stat200 with a filename that starts pet-stat wears the same three pets with their own pieces: the stat window shows their set total (three sets of one
// pet each: 8 + 8 + 8) and the pieces (10 + 10 + 10) in ATT and Magic ATT; any other stat200 name shows the character without pets (T-20261212142948).
// The panel numbers are scaled up by the character's attack percent: the raw increase is 54 (8 x 3 + 10 x 3). That 1, 2 and 3 different pets of one set give 8, 18 and 36
// is proved by PetStatsTests, not by this picture.
// A world shot whose filename starts pet-setbuff- wears pets through the real Pet page and shows the top right Buff bar's pet set icons (T-20261216115107): -1, -2 and -3 wear
// that many different pets of the Lil Glowy Butterfly set (5002197..9: the icon is the set skill of that count, the tip says Attack Power / Magic ATT +8, +18, +36), -mix two of that
// set and one Lil Time pet (two icons), -sets one pet of each set (three icons). Park --hover on an icon (the rightmost stands at 1340,20, the next 32 px left) to see its tip.
// A world shot whose filename starts pet-pickup-fly (with --drop and a map that has a mob, e.g. --map 20000) shows pets taking drops (T-20261216115107): the demo's three pets stand
// by the drops of his own kill; the shot runs the real pet pickup scan once, steps the taken drops 100 ms into their 200 ms flight and draws them on their way to their own pet.
// A Z pickup keeps flying to the player: that is proved by the test PetPickupFly_AZPickupStillFliesToThePlayer, not by a picture.
// A world shot whose filename starts pet-look- shows the three pets (Dusk, Mazurka, Florian: one of each set) wearing pet equipment through the real Pet
// page path (T-20261212142948): each one wears the piece of its own set (1802771, 1802969, 1803035), and pet-look-generic- ... the Luna Crystal Key
// (1802653) on all three. The generic piece and the set's own piece have byte-for-byte the same pictures and origins in the WZ, so a generic picture that equals the
// own-piece picture is correct; the generic path is proved by the test EighteenGearArtGroups_LineUpFrameForFrameWithTheirPets. The pose is the last part of the name: pet-look-stand / pet-look-generic-stand them standing (stand0), -walk him walking
// with them after him (move), -turn the back-of-the-head frame of their turn (stand1), -rope (--map 1010000) the pets on his back (hang).
// The rest of the name is free; the poses are made by the real pet Update, not by the picture.
// --cdr <1..30> (only with --screen keyskills and --timers above 0) makes the demo character wear a hat with a Cooldown -N sec potential line (T-20261211095050): Elemental Adaptation starts its 240 s cooldown N s shorter, so with --timers 239 the icons show 239 without the hat and 240 - N with it.
// A WZ skill (Fire/Poison, ids 20xxxxx) follows --facing: left poses the caster
// right of the first mob, facing left. It stands 250 px from the first mob (the other poses 50), so a ball has room to fly. With --job (a game pose shot, no --screen) the demo is a fresh
// level 200 character of that class, so the numbers are real ones. --aiticks runs BEFORE the
// WZ cast (the mobs gather around the caster), the cast is the last thing the shot does.
// --weak (with --skill) casts once first with a 100% Elemental Weakness chance and shows the second cast: the same
// rolls, with the mark on the mobs (+20 damage %). A shown cast never rolls the mark itself.
// --flyms <ms> (with --skill, a WZ skill that throws a ball) lets the world run that long after the cast, in 16 ms
// steps like the game: 0 (the default) shows the cast the moment it is thrown; a value before the body action's
// attack frame (Energy Bolt: 390 ms) shows only the cast effect; from that frame it shows the ball at the caster,
// the flight time (Projectile.FlightMs) shows the explosion, and the numbers come one server tick (100 ms) later.
// The big blue shape in front of the caster in these shots is the cast effect (the WZ effect node), not a second ball.
// --recast <ms> (with --flyms) then casts the same skill again at the same mobs (another seed, never a crit, so the two
// casts look different) and runs the world that long again: the numbers of the second cast start at the heads of the
// mobs while those of the first are still up, drawn over them.
// --mp <n> (with --skill, a WZ skill) sets the character's MP before the cast, so the shot can show what a cast or a blast pays (the full MP shows nothing: it refills).
// --nofx (with --skill) leaves the skill effects out of the picture: the body pose of a buff shows alone (its cast effect covers the character),
// and so do the mist zones and Flame Haze's bursts, so a stunned or bound mob stays visible under them.
// --lock <swing|rope> (with --skill, a buff) presses the key in the middle of a swing, or hanging on the rope or ladder at --at <x>,<y> (needs --map with a rope): a swing drops the cast (every buff), a rope does not; --move then holds a direction key on the rope.
// --move (with --skill, a buff) has the character walk right when the key is pressed: the walk covers the cast pose of a buff that does not lock. --peer (with --skill, a buff) lets another player (id 2) cast it: the shot is the screen of the character beside him (150 px left), and the caster is drawn from the RemoteEvent his State decodes to (the see-through flag and the pose ride it).
// --hp <n> (with --skill, a buff) sets the character's HP before the cast: Ethereal Form with the HP not above its cost (1000) is refused and the chat log says so. --step recast:<ms> (with --flyms) with a buff presses its key again and runs that long (Mana Overload: the second press turns it off, the third finds the cooldown and says so).
// --standoff <px> (with --skill, a WZ skill) sets how far from the first mob the caster stands (default 250): a big
// number puts the caster out of reach, so the ball has no target and flies the whole range, and the orbs of an orb skill (DoT Punisher, Megiddo Flame) come up with no mob in range and stand where they are.
// --comein <ms> (with --standoff, a number above 250, and a --flyms longer than it) moves every mob of the map, ms after the cast, so that the first stands under the middle of the orbs that wait (an orb skill: DoT Punisher, Megiddo Flame):
// the orbs that stood and waited go to the mob that has come into their range.
// --ignite (with --skill, a fire skill, and --job 210) gives the demo Ignite's chance 100% for the cast, so the fire wall starts at the first mob it hits (with the real
// chance, 50%, the fixed seed decides); --flyms <ms> then runs the world: the wall stands up after one tick and its DoT hits come every 1.5 s.
// --meteor (with --skill, another skill than Meteor Shower, and --job 210) gives the demo Meteor Shower's passive chance 100% for the cast: every mob the skill hits takes one meteor (WZ hit/0..5, a random
// fall) that lands on its feet; --flyms <ms> runs the world: the fall starts at the cast and the passive's one hit comes 840..1020 ms later (--flyms 1100 shows the landing and its number).
// --sturdy (with --skill) is for a pose that runs long (Poison Chain's 20 s of poison): the mobs have 1000 times their HP, so the ones the cast poisons live to the end, and the cast has no Ignite and no Meteor Shower chance, so no wall and no meteor
// hides the marks and the bursts. The numbers of the hits stay the real ones.
// --drop swings until the first kill and shows its drops (game shots only).
// A game shot named drop-z puts a bag drop (the real DropToGround) and a monster drop at the hero's feet, so the picture shows both in front of him.
// Game shots named zakum-drop-up / zakum-drop-fall (with --map 280030000) stand the side platforms with a drop on two of them and one on the floor; -fall then takes the platforms away (the real handler), so the drops have fallen.
// --mark <1|2|3> (with --job) stands a demo character beside the first mob facing it and puts that many Empirical Knowledge stacks
// on that mob, so the mob/0..2 mark art plays over its head (one picture per stack count).
// --drain <0..5> (with --job) stages that many Elemental Drain layers, so the buff-bar icon (with its count) and the stat
// panel's damage-range and final-damage rows show that many layers.
// --aim <1..5> (with --job) puts that many Arcane Aim stacks on the demo, so the buff bar shows its icon with the gold count.
// --teleport <left|right|up|down> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>] [--teleportpre] [--teleportfrom <rope|swing>] poses a Fire/Poison character (--job 210) that casts Teleport for real (the stands, times and map examples are in Teleport.cs).
// --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] poses a Fire/Poison character (--job 210) that plays Mana Wave for real (the details are in ManaWave.cs).
// --blink <ground|float> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>] poses a Fire/Poison character (--job 210) that casts Blink for real: ground shows the random landing (the console prints it), float jumps, casts in the air and shows the hover (--hold keeps a direction key that long, then its release ends the hover; --peer with float shows it as another player's cast; the details are in Blink.cs).
// --rope --at <x>[,<y>] [--flyms <ms>] [--peer] poses a Fire/Poison character (--job 210, --clevel 1 for a node level) that casts Rope Lift for real: the hook flies, then it rises to the nearest platform above within 700 px and lands there (the details and map examples are in RopeLift.cs); a stand with no platform above shows the notice. --peer lets another player (id 2) cast it: the shot is the screen of the character beside him (the hook and chain come from the cast message, the feet from his States).
// --hurt makes the demo take one hit from a mob behind it and shows the knock
// arc in the normal-colour flash step. --hurtblink is the same arc in the
// purple flash step. --hurtpre is the same stage before the hit. --hurtmiss makes the
// touch dodge (the roll is forced to 0), so the shot shows the word Miss and no damage. The other --hurt
// shots force the roll to 1: they always take the hit.
// --hurt with --skill <buff> casts the buff first, and a mob touches the character --flyms ms later.
// --wear puts the demo's whole EQUIP bag on; --wear-only <slots> keeps only
// the demo items whose slot is in a comma-separated list (game shots and screens).
// --aiticks <n> runs n 100ms AI steps at the posed feet (moves show, touches
// don't: the demo must not die mid-pose; a normal mob's orb hazard flies at its
// speed). Game shots only.
// --worldhurts (with --aiticks): the AI steps apply the world's Hurts (the dodge
// roll is forced to 1), so a mob's attack lands on the demo: purple flash, the
// damage number and the HP drop show. Default off keeps the touches out of poses.
// --at <x[,y]> with --aiticks moves the posed feet there first (ground nearest
// below y; default the map spawn), so the stage can stand clear of other mobs.
// A shot of a boss battle map (--map 280030000) shows its timer and death count boxes: the time starts at 20 minutes and runs with the
// world (--aiticks 6530 gives 9:07), and --deaths <0..5> sets the death count (default 5). --bosskill summons the boss body and it dies:
// the timer then shows the 5 minutes before the room sends everyone out. The body's drops fall (--job 210: the Magician weapons too). --bosscharge <ms> (T-20261222220536) runs the real stage 2: the body arrives, all eight arms
// are slain and ms pass from the start of the first Area Explosion charge (the body charges, ten statues step out, two arms grow back with half HP, the side platforms stand until
// 18000, the explosion at 19980 with its 99% and stun, the next charge at 35000 with ten more statues; the console prints what stands; --at <x>[,<y>] moves the player there once
// the charge has started, and the flying statues follow him). --bossbody <slam|safe|rocks|dive>:<ms> (T-20261222220534) runs the real stage 3 (the body at 20% HP, the arms let go)
// and stops ms after: slam, the first ground-slam box shows (the player steps just outside it; the hit is at 2220); safe, the same but he steps into it; rocks, the first rock shows (he steps under it; the
// hit is at 1530); dive, the first dive starts (the body comes out where --at x is, default -400, at 1700; at about 3000 he steps 250 px right of it and casts Flame Orb).
// --screen death on such a map counts the death
// and shows the boss room popup (--deaths 1 shows the one for no count left); add --revive to press its OK (the real Revive).
// --travel <id> travels to that map first (the world map travel), so a shot
// can show where the world map sent the player.
// --screen quest accepts custom 90001 with 2/5 kills (window + helper show);
// questask shows the Start teleport question, questforfeit the Forfeit ask,
// questpick selects 90001 and shows its detail panel.
// --screen talk needs --talk <npc> and opens that NPC's menu. Talk shots are
// game shots only. --screen shopscroll also needs --talk: it opens the shop
// scrolled to its last row with the six bag tabs.
// shopelixir-before.jpg and shopelixir-after.jpg (with --screen shop --talk <keeper>) buy one elixir and show the USE bag.
// Both start with low HP/MP. The after shot drinks it through the same path as the quick slot.
// --screen shopnotice also needs --talk: it opens the shop with the "Not enough mesos" notice.
// A shop shot whose file name contains "equiptwin" (e.g. shop-equiptwin.jpg, with --screen shop --talk <keeper>) puts two gloves of
// one kind in the bag (the second with the staged 17 stars) and opens the Equip tab: one sell row per piece, the second selected.
// With "buyback" in the name too (shop-equiptwin-buyback.jpg) the second glove is sold through the real path first and the
// Buy Back tab shows its own row (the buy-back row keeps the piece, stars and all).
// --screen inv with cashpets-demo shows six demo items, cashpets-held holds the second pet, and cashpets-scroll fills 48 cells and scrolls to the bottom. --screen shop with cashpets-shop or cashpets-buyback shows the second demo pet selected or sold to buy-back. Run panel cashshop first; the demo uses the exported items and WZ icons.
// --screen invscroll fills the demo USE tab with 40 cells and scrolls the
// small window to its bottom. --screen cashuserename opens the
// CASH rename popup over the inventory. --screen equipui opens
// the equipment window; --screen equipsetpart is the same with only the hat, overall and wand worn (three of the six 8th Magician Set pieces); --screen equipcompare opens the bag and
// the equipment window together with two gloves of the starter kind in the bag (a plain one, a strong one with 17 stars, a flame and a potential): --twin strong wears the plain gloves
// (hover the strong ones in the bag: the Combat Power Increase is positive), --twin plain wears the strong gloves (hover the plain ones: negative); --hover on a worn piece of the equipment window
// shows "Currently Equipped" and no second frame; --potential <grade> gives the strong gloves and the bag ring (hover 1163,168; it is in no set and its slot is empty, so one frame) six potential lines of that grade (that frame sets its own height). --screen decorations opens its Outfits page; --screen
// damageskins opens its Damage Skins page with a filled storage,
// damageskinsempty the same page with an empty storage, damageskinsselect
// poses a storage cell picked up in hand, damageskinsdeleted the page after that
// cell is deleted and damageskinsask its delete question; --screen dec opens
// only the inventory DEC tab; --screen etc opens the inventory ETC tab with
// one Eye of Fire (T-20261220182937); a shot
// named etc-crystal* adds two stacks of the weekly crystal of different prices
// (also --screen shop --talk <keeper> with "crystal" in the name: the sell rows).
// --screen inv on a shot named inv-zakum* wears the Chaos Zakum face, eye and
// belt and puts its other drops in the bag (hover them for their tips). --screen dropqty opens the inventory
// with five potions held and the drop quantity popup; dropqtymax fills MAX.
// Anything else is a mistake, not something to ignore.
// --screen enhance opens the equipment enhancement window (the official Enchant.img shell): Star Force by default, and
// --tab flame / --tab potential / --tab trace its other pages. It reads the demo's worn pieces (the shot shows the first; in the
// game a click on the item picture walks to the next one). All pages except Trace are wired: their button spends the picked
// material's meso and rolls locally (Star Force T-20261114000513, Flame T-20261114000514, Potential T-20261114000515; see
// MushTown.Client/Panels/HudEnhance.cs). The Material Cost cells of the Flame and Potential pages are drawn like an inventory
// cell: the art centred, the count at the inventory count spot (the infinite count is the game font's ∞). --mesos <n> sets that
// character's purse, so the page button and the price line are real (the Potential cubes cost 12M and 22M).
// --screen invtrace opens the equip bag on a destroyed piece's Equipment Trace, its tooltip open (the title is "<the item>'s Trace", the icon is the item icon
// tinted pale blue and half see-through; the WZ has no trace item icon); --screen enhancebagfull shows a 19-star worn piece with the equip bag full: the Enhance button is disabled and the
// notice "Bag full: clear an equipment slot first." sits above it (a break needs a free cell for the trace).
// --screen tracetransfer --fx transfer [--flyms <ms>] poses the show of the transfer (T-20261208093339) over the trace and the recipient (--flyms 0..~1840: the light on the recipient slot from 0, the success word from 540 ms);
// the clicks are held while it plays and the page shows the real state after it (the sound is not played in a shot: listen in the game).
// --screen tracetransfer / tracetransferempty / tracetransferdone / tracetransferreject pose the Enchant window's Trace Restoration page (--tab trace opens it empty):
// a 22-star glove trace in the top slot with a same-id recipient below (empty: nothing chosen; done: after the transfer, the trace gone and the recipient restored;
// reject: a 25-star recipient, above the table, so the Transfer button is disabled with the reason).
// --screen arc opens the Arcane Equipment window as a new character has it: one level 1 Vanishing Journey symbol in the first
// slot, so the top area shows ARC 30 and INT +300 (T-20261114000926). --screen arcask poses a symbol in all six slots instead,
// so every card state is on show (the top area then shows the ARC and main stat those symbols give; the second card is at
// level 20, so it shows the MAX Lv plate; the fourth is at level 19 with its exp full, so it shows the ENHANCE button; the
// first is half way; the fifth is one point short of full) and opens the level 19 card's question; arcfx poses its upgrade
// show at --flyms <ms> (that pose is photographed, the card there is not really upgraded). Every symbol is picked up off the
// ground straight into its slot, and a click on a card's ENHANCE asks first and then pays the mesos and plays the upgrade show
// on that card. In the game the equipment window's SYMBOL button opens it (MushTown.Client/Panels/HudArc.cs). With --hover the
// window's two tips show: over a card's symbol icon (the arc shot's symbol is at 961,194; with arcask/arcfx the level 19 card's
// is at 961,278) the Arcane Symbol tooltip, the same frame and text as a piece of gear; over the exp bar (the first card's is
// at 961,243) that card's line "x / y ( z% )", and "MAX" on a level 20 card.
// --screen hyper opens the Hyper Stats window on a level 200 character (339 points, every term at 0, a purse that covers a reset):
// the official 212x479 frame, the 17 rows with their level digits, a plus per row, the points left in the POINT strip and the
// window's own X in the top right corner. hyperlv stages a term at the 15 level cap (its plus is the greyed art) and one at 12
// levels instead. hyperpop opens one row's level up popup with the target two levels up: the term's name in its green bar, the
// level now and the level Level Up reaches, the points in hand and what the target costs, the minus / plus / MAX buttons and the
// big Level Up button (nothing applied yet: those three buttons only move the target). hyperpopdrag is that popup dragged away from
// the window (its green bar drags it). hyperup is the same two levels applied by Level Up: the row's level and the POINT number
// follow. hyperreset opens the reset question (10,000,000 mesos). RESET pays and puts every term back to 0; the levels are real stat records
// (HyperStat.Modifiers), so the stat panel and the damage follow them. In the game the Character Info window's Hyper Stats button opens it (MushTown.Client/Panels/HudHyper.cs).
// hyperhover is the window with the mouse parked on its Ignore Defense row (every term at 0): the row tooltip in the stat row tip's frame, the term's name, [Max Level: 15], its
// description, a divider and [Next Level 1] with the sentence of that level; hyperhovermax is the hyperlv window with the mouse on the INT row at the 15 level cap: its last block reads
// "Max Level reached.". An explicit --hover <x,y> moves the mouse for either (hyperlv --hover shows the next level of a term already raised).
// --screen inner opens the Inner Ability page on a level 200 character with what a new character has (MushTown.Client/Panels/HudAbility.cs): the official 246x191
// frame, the Epic title bar, three line bars (Epic, Rare, Rare) with "All Stats +15", "+5" and "+5", and 1,000,000 Honor EXP in hand; the Reset button is the
// Reset button opens the reroll window and the page's own X is in the top right. innerlegendary stages a Legendary total (Boss Monster Damage +18%
// on a Legendary bar, Critical Rate +17% on a Unique bar, Magic ATT +9 on an Epic bar) and 987,654 Honor EXP, so the title and line colors change. In the game the
// Character Info window's Ability button (bottom right of the stats page) opens it.
// --screen innerreset opens the Inner Ability reroll window (MushTown.Client/Panels/HudAbilityReset.cs) for the same new character (Epic total, All Stats lines, 1,000,000
// Honor EXP): the official 248x408 frame, the Epic title bar, three line bars with their words (the Rare and Epic ones with the greyed lock), the Honor EXP in hand
// and the cost of this reroll (200 at Epic with no lock), and the live Use button. innerresetlock stages the Legendary total of innerlegendary and locks its
// Legendary Boss line: the lock overlay and the title lock layer show, the Epic line shows the greyed lock, the Unique line can still be locked, the cost reads 11,000 (Legendary, one lock).
// innerresetpoor is the same Legendary total with 5,000 Honor EXP (the cost is 8,000): the Use button is the greyed art and takes no click.
// innerwords opens both windows (the page and the reroll window, side by side) on a Unique total with three of the words T-20261210111041 added: a pair
// (LUK +29, DEX +15 on the Unique bar), Normal Monster Damage +5% (Epic) and Abnormal Status Damage +3% (Rare, the longest name).
// --screen equipui --stars <n> [--flame] [--flamepct] [--flameroll <seed>] [--flametiers] [--weapon] [--potential <rare|epic|unique|legendary>] --hover <x,y>: every worn piece carries n stars (and with --flame the four staged flame lines) and the hover
// over a box opens the equipment tooltip of that piece (stars row, the stat brackets white + gold + blue); the gloves box is at 817,327, the hat box (Pensalir Mage Sallet, no base
// magic attack: its Magic ATT row is all star) is at 772,282; without --stars the pieces are unenhanced.
// --potential <grade> (with --screen equipui) gives every worn piece that grade and three staged potential lines (INT +6%, Magic ATT +3%, Max HP +3%, line 1 at the grade, lines 2 and 3 one
// grade lower; the hat gets a cooldown line and two Ignore Defense lines instead): the tooltip
// then shows its potential block (a divider, the grade badge and "Potential : <grade>" in the grade color, a square of each line's own grade and the text of each line; the stat rows above it do not carry the potential, T-20261209163457); it combines with
// --stars and --flame. --flamepct (with --screen equipui or enhance) stages the percent flame lines of T-20261210195031 instead of --flame's point lines: a weapon gets All Stats +6%, Boss Damage +10%,
// Damage +5% and Max MP +840; any other piece gets All Stats +6%, Speed +4%, Jump +3% and Max MP +840 (hover the staff and the gloves; with --screen enhance --tab flame the posed piece is the first worn one, or the worn weapon with --weapon).
// --flameroll <seed> (with --screen equipui or enhance, instead of --flame / --flamepct) gives each flameable worn piece a real Flame.RollFlame of that seed (T-20261210195033): four lines of its own pool, percent lines included.
// --flametiers (with --screen equipui or enhance, instead of --flame) stages four lines of the tiers T4, T5, T6 and T7 (INT T4, STR&DEX T5, Max HP T6, Magic ATT T7), rolled in a name order that is not sorted: the Flame page and the Black flame's
// keep/replace screen show them sorted by name (INT, Magic ATT, Max HP, STR, DEX) and each in its tier's potential grade color (Rare, Epic, Unique, Legendary), T1..T3 in the plain color (T-20261208093339).
// The numbers are staged for the picture; the Potential page's button rolls real lines (Potential.Roll).
// The same tooltip from the other hover paths: --screen inv --hover 1255,165 (the bag's Brown Lolico Armor, a Warrior item: the Required Job shows red for the Magician demo),
// --screen inv --hover 1165,258 (the Frost Fiends Mask, Lv. 0: no star row), --screen shop --talk 11000 --map 1000000 --hover 1050,660 on a shot named shop-equiptwin-*.jpg
// (the sell row of the 17-star gloves) and with "buyback" in the name too --hover 640,200 (the buy-back row).
// --fx success|fail|destroy|protected|fullwait|fullsuccess|fulldestroy|potchoice|potchoiceflip|potchoicerank|potshow|potrankup|flameeternal|flameblack|flamechoice|flamekeepold|flamekeepnew (with --screen enhance) poses the result show of an attempt on the piece as it is (--stars is the star count it starts from, which picks the
// look: 0-9 band 0, 10-14 band 1, 15-19 band 2, 20-24 band 3, 25-30 band 4): --flyms <ms> is the moment of the show (0..~3000: the light around the item from 0, the banner word from 1500 ms, on success the
// burst on the star strip after it; no --flyms = the first frame). The page keeps showing the piece as it was before the attempt.
// flamechoice|flamekeepold|flamekeepnew pose the Black Rebirth Flame's full-screen keep/replace screen (T-20261208095253, assets/ui/flamechoice; the Flame page opens by itself): the piece's own four lines on the left card, a fixed roll on the right one;
// --flyms is the moment of the flip (none: the settled cards); flamekeepold / flamekeepnew make the pick (the left / the right card) and show the window after it, with the lines the piece holds now.
// potshow|potrankup pose the show of a Potential reset of the piece on show (T-20261208094043; the Potential page opens by itself, the piece's own grade is the one the show starts from, Epic by default):
// potshow = a plain reset, the grade's try light around the item and nothing else (--flyms 0..~720; no SUCCESS word, T-20261209163457); potrankup = a reset that lifts the grade: the try light, then from 720 ms the rank-up
// light and the banner word of the grade reached (--flyms 0..~1840). The page keeps the piece as it was.
// flameeternal|flameblack pose the show of a Flame reroll with that flame (T-20261208094042; the Flame page opens by itself): the flame's light around the item and nothing else (--flyms 0..~720; --stars does not matter).
// fullwait|fullsuccess|fulldestroy pose the full-screen show of a 20+ star attempt instead (assets/ui/enchfull, MushTown.Client/Panels/HudEnhanceFull.cs): fullwait = the wait stage (--flyms 0..1200 the start frames, then the loop).
// fullsuccess / fulldestroy = the result stage at --flyms (the end frames 0..1800 / 0..1980, then the loop). --stars is the stars it started from (19 > 20 is the lowest; the
// success bar names the target star; the destroy bar has the words drawn). The piece in the window is the one on show.
// potchoice|potchoiceflip|potchoicerank pose the Bright Cube keep/replace screen instead (the Potential page, assets/ui/potchoice,
// MushTown.Client/Panels/HudEnhanceChoice.cs): potchoice = the settled comparison (the piece's own Epic roll on the Before card, a
// Unique roll taken with a fixed random on the After card), potchoiceflip = the flip at --flyms (0..1080, the cards show from 360),
// potchoicerank = the rank-up burst over the new card at --flyms (1080..1860).
// --twin plain|strong (with --screen enhance) puts two gloves of one kind in the bag, stages the numbers on the second
// one only (--stars, default 17) and shows the first (plain: 0 stars, nothing else) or the second (strong): two pieces of one
// item id never share a record.
var shot = new ShotOptions();
bool host = false;
string? join = null;
bool shotShow = false;
bool shotIfrit = false; // --ifrit, --hop and --recast are the old way to write steps: they become steps below
int shotHop = 0;
int shotRecastMs = 0;
var rest = args.ToList();
bool perf = rest.Remove("--perf"); // --perf draws the live performance overlay over the game (a --shot never shows it)
double finalRatio = 1; // --final-ratio <x>: multiplies every hit's final damage (1 = off)
bool ratioOk = true;
int ratioAt = rest.IndexOf("--final-ratio");
if (ratioAt >= 0)
{
    ratioOk = ratioAt + 1 < rest.Count && double.TryParse(rest[ratioAt + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out finalRatio) && double.IsFinite(finalRatio) && finalRatio > 0;
    rest.RemoveRange(ratioAt, Math.Min(2, rest.Count - ratioAt));
}
bool sureEnhance = rest.Remove("--sure-enhance"); // --sure-enhance: every Star Force attempt succeeds (acceptance switch, this machine only)
int startStars = 0; // --enhance-start-stars N: a 0-star piece put into the enhancement window gets N stars (acceptance switch, this machine only)
bool startOk = true;
int startAt = rest.IndexOf("--enhance-start-stars");
if (startAt >= 0)
{
    startOk = startAt + 1 < rest.Count && int.TryParse(rest[startAt + 1], out startStars) && startStars is >= 0 and <= 30;
    rest.RemoveRange(startAt, Math.Min(2, rest.Count - startAt));
}
if (rest.Count >= 1 && rest[0] == "--host") { host = true; rest.RemoveAt(0); }
else if (rest.Count >= 2 && rest[0] == "--join") { join = rest[1]; rest.RemoveRange(0, 2); }
bool ok = rest.Count == 0;
if (rest.Count >= 2 && rest[0] == "--shot")
{
    shot.Path = rest[1];
    ok = true;
    for (int i = 2; i < rest.Count && ok;)
    {
        if (rest[i] == "--hit") { shot.Hit = true; i++; }
        else if (rest[i] == "--drop") { shot.Drop = true; i++; }
        else if (rest[i] == "--totemwin") { shot.TotemWin = true; i++; }
        else if (rest[i] == "--arcwin") { shot.ArcWin = true; i++; }
        else if (rest[i] == "--hurt") { shot.Hurt = true; i++; }
        else if (rest[i] == "--hurtblink") { shot.HurtBlink = true; i++; }
        else if (rest[i] == "--hurtmiss") { shot.HurtMiss = true; i++; }
        else if (rest[i] == "--hurtpre") { shot.Hurt = true; shot.HurtPre = true; i++; }
        else if (rest[i] == "--wear") { shot.Wear = true; i++; }
        else if (rest[i] == "--weak") { shot.Weak = true; i++; }
        else if (rest[i] == "--ignite") { shot.Ignite = true; i++; }
        else if (rest[i] == "--meteor") { shot.Meteor = true; i++; }
        else if (rest[i] == "--sturdy") { shot.Sturdy = true; i++; }
        else if (rest[i] == "--ifrit") { shotIfrit = true; i++; }
        else if (rest[i] == "--crit") { shot.Crit = true; i++; }
        else if (rest[i] == "--show") { shotShow = true; i++; }
        else if (rest[i] == "--press") { shot.Press = true; i++; }
        else if (rest[i] == "--move") { shot.Move = true; i++; }
        else if (rest[i] == "--passivelv") { shot.PassiveLv = true; i++; }
        else if (rest[i] == "--down") { shot.Down = true; i++; }
        else if (rest[i] == "--nofx") { shot.NoFx = true; i++; }
        else if (rest[i] == "--noflip") { shot.NoFlip = true; i++; }
        else if (rest[i] == "--peer") { shot.Peer = true; i++; }
        else if (rest[i] == "--peerfx") { shot.PeerFx = true; i++; }
        else if (rest[i] == "--noshake") { shot.NoShake = true; i++; }
        else if (rest[i] == "--minionhit") { ok = int.TryParse(rest[i + 1], out int summon) && summon is >= 8800113 and <= 8800116; if (ok) shot.MinionHit = summon; i += 2; }
        else if (rest[i] == "--mobpower") { shot.MobPower = true; i++; }
        else if (rest[i] == "--status") { shot.Status = rest[i + 1] switch { "stun" => PlayerStatus.Stun, "slow" => PlayerStatus.Slow, "reverse" => PlayerStatus.Reverse, "poison" => PlayerStatus.Poison, "blind" => PlayerStatus.Blind, _ => null }; ok = shot.Status != null; i += 2; }
        else if (rest[i] == "--potioncd") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 10; shot.PotionCd = n; i += 2; }
        else if (rest[i] == "--flame") { shot.Flame = true; i++; }
        else if (rest[i] == "--flamepct") { shot.FlamePct = true; i++; }
        else if (rest[i] == "--flametiers") { shot.FlameTiers = true; i++; }
        else if (rest[i] == "--weapon") { shot.Weapon = true; i++; }
        else if (rest[i] == "--teleportpre") { shot.TeleportPre = true; i++; }
        else if (rest[i] == "--bosskill") { shot.BossKill = true; i++; }
        else if (rest[i] == "--revive") { shot.Revive = true; i++; }
        else if (rest[i] == "--worldhurts") { shot.WorldHurts = true; i++; }
        else if (i + 1 >= rest.Count) ok = false;
        else if (rest[i] == "--bosscharge") { ok = int.TryParse(rest[i + 1], out int n) && n >= 0; shot.BossCharge = n; i += 2; }
        else if (rest[i] == "--bossbody")
        {
            var parts = rest[i + 1].Split(':');
            int n = 0;
            ok = parts.Length == 2 && parts[0] is "slam" or "safe" or "rocks" or "dive" && int.TryParse(parts[1], out n) && n >= 0;
            if (ok) shot.BossBody = (parts[0], n);
            i += 2;
        }
        else if (rest[i] == "--step") { ok = ShotStep.TryParse(rest[i + 1], out var step); shot.Steps.Add(step); i += 2; }
        else if (rest[i] == "--wear-only") { shot.WearOnly = rest[i + 1]; i += 2; }
        else if (rest[i] == "--dmg") { ok = long.TryParse(rest[i + 1], out long n) && n > 0; shot.Dmg = n; i += 2; }
        else if (rest[i] == "--dmgskin") { ok = int.TryParse(rest[i + 1], out int dmgSkin) && dmgSkin >= 0; if (ok) shot.DmgSkin = dmgSkin; i += 2; }
        else if (rest[i] == "--lock") { ok = rest[i + 1] is "rope" or "swing"; shot.Lock = rest[i + 1]; i += 2; }
        else if (rest[i] == "--teleportfrom") { ok = rest[i + 1] is "rope" or "swing"; shot.TeleportFrom = rest[i + 1]; i += 2; }
        else if (rest[i] == "--manawave") { ok = rest[i + 1] is "boost" or "air" or "float" or "release" or "timeout"; shot.ManaWave = rest[i + 1]; i += 2; }
        else if (rest[i] == "--blink") { ok = rest[i + 1] is "ground" or "float"; shot.Blink = rest[i + 1]; i += 2; }
        else if (rest[i] == "--rope") { shot.Rope = true; i++; }
        else if (rest[i] == "--teleport") { ok = rest[i + 1] is "left" or "right" or "up" or "down"; shot.Teleport = rest[i + 1]; i += 2; }
        else if (rest[i] == "--at")
        {
            string[] at = rest[i + 1].Split(',');
            int atX = 0, atY = 0;
            ok = at.Length is 1 or 2 && int.TryParse(at[0], out atX) && (at.Length == 1 || int.TryParse(at[1], out atY));
            if (ok) shot.At = (atX, at.Length == 2 ? atY : null);
            i += 2;
        }
        else if (rest[i] == "--hold") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.HoldMs = n; i += 2; }
        else if (rest[i] == "--skill") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Skill = n; i += 2; }
        else if (rest[i] == "--talk") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Talk = n; i += 2; }
        else if (rest[i] == "--job") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Job = n; i += 2; }
        else if (rest[i] == "--hop") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shotHop = n; i += 2; }
        else if (rest[i] == "--recast") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shotRecastMs = n; i += 2; }
        else if (rest[i] == "--flyms") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Flyms = n; i += 2; }
        else if (rest[i] == "--mapms") { ok = int.TryParse(rest[i + 1], out int n) && n >= 0; shot.MapMs = n; i += 2; }
        else if (rest[i] == "--comein") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.ComeIn = n; i += 2; }
        else if (rest[i] == "--standoff") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Standoff = n; i += 2; }
        else if (rest[i] == "--mark") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 3; shot.Mark = n; i += 2; }
        else if (rest[i] == "--drain") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 5; shot.Drain = n; i += 2; }
        else if (rest[i] == "--mp") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Mp = n; i += 2; }
        else if (rest[i] == "--hp") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Hp = n; i += 2; }
        else if (rest[i] == "--aim") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 5; shot.Aim = n; i += 2; }
        else if (rest[i] == "--totems") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 3; shot.Totems = n; i += 2; }
        else if (rest[i] == "--exp") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 100; shot.ExpPct = n; i += 2; }
        else if (rest[i] == "--equippage") { ok = rest[i + 1] is "pet" or "android"; shot.EquipPage = rest[i + 1]; i += 2; }
        else if (rest[i] == "--cdr") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 30; shot.Cdr = n; i += 2; }
        else if (rest[i] == "--cdskip") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 100; shot.CdSkip = n; i += 2; }
        else if (rest[i] == "--timers") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 239; shot.Timers = n; i += 2; }
        else if (rest[i] == "--blocks") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 11; shot.Blocks = n; i += 2; }
        else if (rest[i] == "--deaths") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 5; shot.Deaths = n; i += 2; }
        else if (rest[i] == "--aiticks") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Aiticks = n; i += 2; }
        else if (rest[i] == "--action") { shot.Action = rest[i + 1]; i += 2; }
        else if (rest[i] == "--skin")
        {
            ok = int.TryParse(rest[i + 1], out int skin) && skin is >= 0 and < CharaSlot.SkinCount;
            if (ok) shot.Skin = skin;
            i += 2;
        }
        else if (rest[i] == "--map") { ok = int.TryParse(rest[i + 1], out int n); shot.Map = n; i += 2; }
        else if (rest[i] == "--spine") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Spine = n; i += 2; }
        else if (rest[i] is "--bossmob" or "--bosspose") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.BossMob = n; i += 2; } // --bosspose: the MobGage report's name for the same staging
        else if (rest[i] == "--bossat")
        {
            string[] bossAt = rest[i + 1].Split(',');
            int bx = 0, by = 0;
            ok = bossAt.Length == 2 && int.TryParse(bossAt[0], out bx) && int.TryParse(bossAt[1], out by);
            if (ok) shot.BossAt = (bx, by);
            i += 2;
        }
        else if (rest[i] == "--bosshp") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 100; shot.BossHp = n; i += 2; }
        else if (rest[i] == "--bosshide") { ok = rest[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > 0; shot.BossHide = rest[i + 1]; i += 2; }
        else if (rest[i] == "--bossmark") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 1 and <= 10; shot.BossMark = n; i += 2; }
        else if (rest[i] == "--bossdmg") { ok = long.TryParse(rest[i + 1], out long n) && n > 0; shot.BossDmg = n; i += 2; }
        else if (rest[i] == "--bossfx") { shot.BossFx = rest[i + 1]; i += 2; }
        else if (rest[i] == "--bosswarn") { var warn = rest[i + 1].Split(':'); ok = warn.Length == 2 && warn[1].Split(',').All(t => int.TryParse(t, out _)); if (ok) shot.BossWarn = (warn[0], warn[1].Split(',').Select(int.Parse).ToArray()); i += 2; }
        else if (rest[i] == "--ownfx") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 100; shot.OwnFx = n; i += 2; }
        else if (rest[i] == "--otherfx") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 100; shot.OtherFx = n; i += 2; }
        else if (rest[i] == "--bossfade") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 100; if (ok) shot.BossFade = n; i += 2; }
        else if (rest[i] == "--bosscastfx") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; if (ok) shot.BossCastFx = n; i += 2; }
        else if (rest[i] == "--eyefade") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 100; if (ok) shot.EyeFade = n; i += 2; }
        else if (rest[i] == "--eyethrow") { shot.EyeThrow = true; i++; }
        else if (rest[i] == "--bossarms") { shot.BossArms = true; i++; }
        else if (rest[i] == "--bossregen") { shot.BossRegen = true; i++; }
        else if (rest[i] == "--armslam") { shot.ArmSlam = rest[i + 1].Split(',').Select(t => int.TryParse(t, out int n) ? n : 0).ToArray(); ok = shot.ArmSlam.All(n => n is >= 1 and <= 8); i += 2; }
        else if (rest[i] == "--armclap") { shot.ArmClap = rest[i + 1].Split(',').Select(t => int.TryParse(t, out int n) ? n : 0).ToArray(); ok = shot.ArmClap.All(n => n is >= 1 and <= 3); i += 2; }
        else if (rest[i] == "--armgrab") { var grab = rest[i + 1].Split(':'); ok = grab.Length == 2 && grab[0] is "hold" or "hold_stand" or "hold_fail" && grab[1] is "1" or "2" or "3" or "5" or "6" or "7"; if (ok) shot.ArmGrab = (grab[0], int.Parse(grab[1])); i += 2; }
        else if (rest[i] == "--bossstatues") { shot.BossStatues = true; i++; }
        else if (rest[i] == "--bosspetrified") { shot.BossPetrified = true; i++; }
        else if (rest[i] == "--bossflame") { shot.BossFlame = true; i++; }
        else if (rest[i] == "--bossflame2") { shot.BossFlame2 = true; i++; }
        else if (rest[i] == "--bosswall") { shot.BossWall = true; i++; }
        else if (rest[i] == "--bosspreload") { ok = int.TryParse(rest[i + 1], out int n) && n >= 0; shot.BossPreload = n; i += 2; }
        else if (rest[i] == "--spinepage") { shot.SpinePage = rest[i + 1]; i += 2; }
        else if (rest[i] == "--anim") { shot.SpineAnim = rest[i + 1]; i += 2; }
        else if (rest[i] == "--ms") { ok = int.TryParse(rest[i + 1], out int ms) && ms >= 0; if (ok) shot.SpineMs = ms; i += 2; }
        else if (rest[i] == "--travel") { ok = int.TryParse(rest[i + 1], out int n) && n > 0; shot.Travel = n; i += 2; }
        else if (rest[i] == "--frame") { ok = int.TryParse(rest[i + 1], out int n) && n >= 0; shot.Frame = n; i += 2; }
        else if (rest[i] == "--facing" && rest[i + 1] == "left") { shot.FacingRight = false; i += 2; }
        else if (rest[i] == "--facing" && rest[i + 1] == "right") { shot.FacingRight = true; i += 2; }
        else if (rest[i] == "--hover" && rest[i + 1].Split(',') is [var hx, var hy] && int.TryParse(hx, out int px) && int.TryParse(hy, out int py)) { shot.Hover = (px, py); i += 2; }
        else if (rest[i] == "--screen" && (rest[i + 1] is "saves" or "server" or "chars" or "chars2" or "job" or "job2" or "setup" or "loading" or "delete" or "inv" or "invtrace" or "use" or "cashuserename" or "invscroll" or "stat" or "stat2" or "stat200" or "death" or "equipui" or "equipsetpart" or "equipcompare" or "enhance" or "enhancebagfull" or "tracetransfer" or "tracetransferempty" or "tracetransferdone" or "tracetransferreject" or "decorations" or "arc" or "arcask" or "arcfx" or "hyper" or "hyperlv" or "hyperpop" or "hyperpopdrag" or "hyperup" or "hyperreset" or "hyperhover" or "hyperhovermax" or "inner" or "innerlegendary" or "innerreset" or "innerresetlock" or "innerresetpoor" or "innerwords" or "damageskins" or "damageskinsempty" or "damageskinsselect" or "damageskinsdeleted" or "damageskinsask" or "dec" or "etc" or "dropqty" or "dropqtymax" or "hud" or "fashionworn" or "skill" or "skillscroll" or "quest" or "questask" or "questforfeit" or "questpick" or "talk" or "settings" or "settingsrates" or "settingseffects" or "shop" or "shopscroll" or "shopnotice" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter" or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "keys" or "keyskills" or "quickedit" or "quickeditswap" or "quickeditnocap" or "menu" or "guide" or "guidecard" or "macro" or "macrohold" or "macrobind" or "macromove" or "party" or "partysearch" or "partyask" or "boss" or "bosslevel" or "bossin" or "bossout" or "bossenter" or "bossentermember" or "cashshop" or "cashshopfashion" or "cashshopfashionoutfits" or "cashshopreset" or "cashshopempty" or "cashshopcart" or "cashshopladder" or "cashshopbeauty" or "cashshopbeautygear" or "cashshopface" or "cashshopfacegear" or "cashshopcheckout" or "cashshopbuyall" or "cashshopnotice" or "vmatrix" or "vmatrixup" or "vmatrixfx" or "vmatrixresult" or "vmatrixreset" or "vmatrixshort" or "vstoneinv" or "vstone" or "vstonemax" or "vstoneresult" or "vstoneunlock" or "vstonefx" or "vstoneunlocked" or "vstoneunlockedpts" or "vmatrixlocked" or "vmatrixopened" or "vmatrixtip" or "vmatrixtip0" or "vtransform" or "vtransformshort")) { shot.Screen = rest[i + 1]; i += 2; }
        else if (rest[i] == "--vlevel") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 30; shot.VLevel = n; i += 2; }
        else if (rest[i] == "--clevel") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 30; shot.CLevel = n; i += 2; }
        else if (rest[i] == "--blevel") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 60; shot.BLevel = n; i += 2; }
        else if (rest[i] == "--skilltab") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 5; shot.SkillTab = n; i += 2; }
        else if (rest[i] == "--tab") { shot.Tab = rest[i + 1] switch { "star" => EnhancePage.Star, "flame" => EnhancePage.Flame, "potential" => EnhancePage.Potential, "trace" => EnhancePage.Trace, _ => null }; ok = shot.Tab != null; i += 2; }
        else if (rest[i] == "--flameroll") { ok = int.TryParse(rest[i + 1], out int n) && n >= 0; shot.FlameRoll = n; i += 2; }
        else if (rest[i] == "--stars") { ok = int.TryParse(rest[i + 1], out int n) && n is >= 0 and <= 30; shot.Stars = n; i += 2; }
        else if (rest[i] == "--mesos") { ok = long.TryParse(rest[i + 1], out long n) && n >= 0; shot.Mesos = n; i += 2; }
        else if (rest[i] == "--fx") { ok = rest[i + 1] is "success" or "fail" or "destroy" or "protected" or "fullwait" or "fullsuccess" or "fulldestroy" or "potchoice" or "potchoiceflip" or "potchoicerank" or "potshow" or "potrankup" or "flameeternal" or "flameblack" or "flamechoice" or "flamekeepold" or "flamekeepnew" or "transfer"; shot.Fx = rest[i + 1]; i += 2; }
        else if (rest[i] == "--potential") { shot.Potential = rest[i + 1] switch { "rare" => PotentialGrade.Rare, "epic" => PotentialGrade.Epic, "unique" => PotentialGrade.Unique, "legendary" => PotentialGrade.Legendary, _ => PotentialGrade.None }; ok = shot.Potential != PotentialGrade.None; i += 2; }
        else if (rest[i] == "--twin") { shot.Twin = rest[i + 1] switch { "plain" => 0, "strong" => 1, _ => -1 }; ok = shot.Twin >= 0; i += 2; }
        else ok = false;
    }
}
if (shot.Steps.Count > 0 && (shotIfrit || shotHop > 0 || shotRecastMs > 0)) ok = false; // --step does not mix with the old --ifrit, --hop and --recast
if (shotIfrit) shot.Steps.AddRange(new[] { new ShotStep(ShotStepKind.Cast, WzSkillData.Ifrit), new ShotStep(ShotStepKind.Fly, 2000), new ShotStep(ShotStepKind.Cast, shot.Skill) }); // Ifrit first, 2 s later the --skill cast
if (shotHop > 0) shot.Steps.AddRange(new[] { new ShotStep(ShotStepKind.Hop, shotHop), new ShotStep(ShotStepKind.Fly, Math.Max(shotRecastMs, 100)) }); // --hop: change map, --recast runs on there (the first tick carries Ifrit)
else if (shotRecastMs > 0) shot.Steps.Add(new ShotStep(ShotStepKind.Recast, shotRecastMs));
if (shot.Path != null && (host || join != null)) ok = false;
if (shot.Path != null && Path.GetExtension(shot.Path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg")) ok = false; // the extension picks the format
if (shot.Press && shot.Hover == null) ok = false; // --press holds the button down on the --hover point
if (shot.WearOnly != null && !shot.Wear) ok = false; // --wear-only narrows --wear
if (shot.DmgSkin != null && shot.Dmg == 0 && !shot.Hit) ok = false; // --dmgskin draws a --dmg or --hit number
if (shot.Crit && !shot.Hit && shot.Skill == 0 && shot.Dmg == 0) ok = false; // --crit rides a --dmg, --hit or --skill number
if ((shot.Teleport != null || shot.ManaWave != null && shot.ArmSlam.Length == 0 || shot.Blink != null || shot.Rope || shot.Lock == "rope" || shot.Aiticks > 0 && shot.At != null && shot.BossMob == 0 && shot.BossCharge < 0 && shot.BossBody == null && !shot.BossKill) != (shot.At != null && shot.BossMob == 0 && shot.BossCharge < 0 && shot.BossBody == null)) ok = false; // the cast poses and --at come together; --aiticks may use --at to place the feet (plain AI only: --bosscharge, --bossbody and --bosskill keep their old check); --bossmob, --bosscharge and --bossbody use --at only to place the player (--manawave rides --armslam)
if (shot.At != null && shot.Aiticks > 0 && (shot.Hit || shot.Skill != 0 || shot.Hurt || shot.Drop || shot.Mark > 0 || shot.Dmg > 0 || shot.MinionHit != 0)) ok = false; // --at + --aiticks is the plain AI shot's placement: --hurt and wzSkill --skill return early, --mark returns at PoseMarks (GameShot.cs:91), --hit/--drop stage their own pose, --dmg (:93) and --minionhit (:375) use the feet before placement; the mix is rejected (round 1 policy, round 2 added --mark, round 4 added --dmg/--minionhit)
if (shot.TeleportFrom != null && shot.Teleport == null) ok = false; // --teleportfrom is the stage of the --teleport cast
if (shot.Rope && shot.Job != 210) ok = false; // --rope poses the Fire/Poison character (--job 210): it reads that class's skill set
if (shot.HoldMs > 0 && shot.ManaWave == null && shot.Blink == null && shot.Teleport is null or "up" or "down") ok = false; // --hold keeps a Left/Right key held after the cast (or with --teleportpre, with no cast), runs the --manawave move that long, or holds Blink's hover direction that long
if (shot.TeleportPre && shot.Teleport == null) ok = false; // --teleportpre is the stage before the --teleport cast
if ((shot.Hit || shot.Drop || shot.Hurt || shot.Dmg > 0 || shot.Aiticks > 0 || shot.Teleport != null || shot.ManaWave != null || shot.Blink != null || shot.Rope || shot.Mark > 0) && shot.Screen != null) ok = false; // poses and AI are plain game shots: no screens
if (shot.WorldHurts && (shot.Aiticks == 0 || shot.Hurt || shot.Mark > 0 || shot.Teleport != null || shot.Blink != null || shot.Rope || shot.ManaWave != null || shot.Skill != 0)) ok = false; // --worldhurts applies the hurts of the --aiticks steps; every --skill returns before RunShotAi (buff GameShot.cs:197, NoEffect/NeedsIfrit :206, --down :304, plain wzSkill :315), as do the other branches listed here
if (shot.Mark > 0 && shot.Job == 0) ok = false; // --mark poses the character beside the mob: it needs a demo character (--job)
if (shot.Drain >= 0 && shot.Job == 0) ok = false; // --drain stages the mage's skill numbers: it needs a demo character (--job)
if (shot.EquipPage != null && shot.Screen != "equipui") ok = false; // --equippage opens another page of the equipment window shot
if (shot.ArcWin && shot.Screen != "equipui") ok = false; // --arcwin opens the Arcane window beside the equipment window shot
if (shot.TotemWin && shot.Screen != "equipui") ok = false; // --totemwin opens the totem window of the equipment window shot
if (shot.Totems >= 0 && shot.Screen is not ("stat" or "stat2" or "equipui")) ok = false; // --totems takes the totems off the demo of the stat window and the equipment window
if (shot.ExpPct >= 0 && shot.Screen != "stat200") ok = false; // --exp sets the EXP of the fresh level 200 character of --screen stat200
if (shot.PassiveLv && (shot.Screen != "skill" || shot.Job == 0)) ok = false; // --passivelv is seen in the skill window of a demo character
if (shot.CdSkip > 0 && (shot.Timers <= 0 || shot.Screen != "keyskills")) ok = false; // --cdskip is seen through the --timers cast, on the key window
if (shot.Cdr > 0 && (shot.Timers <= 0 || shot.Screen != "keyskills")) ok = false; // --cdr is seen through the --timers cast, on the key window
if (shot.Timers >= 0 && shot.Job == 0) ok = false; // --timers stages the buff countdowns on a demo character (--job)
if (shot.Blocks > 0 && shot.Skill != WzSkillData.ElementalAdaptation) ok = false; // --blocks asks the shield of the --skill 2111011 cast
if (shot.HurtBlink && !shot.Hurt) ok = false; // the blink shot is the hurt pose's second frame
if (shot.HurtPre && shot.HurtBlink) ok = false; // one hurt stage per shot
if (shot.HurtMiss && (!shot.Hurt || shot.HurtPre || shot.HurtBlink)) ok = false; // the miss is the hurt pose's own hit, not the pre or blink stage
if (shot.Weak && shot.Skill == 0) ok = false; // --weak marks the mobs before the --skill cast
if (shot.Ignite && shot.Skill == 0) ok = false; // --ignite makes the --skill cast start Ignite's wall
if (shotIfrit && (shot.Skill == 0 || shot.Skill == WzSkillData.Ifrit)) ok = false; // --ifrit casts Ifrit before another --skill cast
if (shot.Sturdy && shot.Skill == 0) ok = false; // --sturdy changes the --skill pose's mobs and build
if (shot.Meteor && shot.Skill == 0) ok = false; // --meteor makes the --skill hits roll Meteor Shower's passive at 100%
if (shot.Flyms > 0 && shot.Skill == 0 && shot.Teleport == null && shot.Blink == null && !shot.Rope && shot.Screen is not ("vmatrixfx" or "vstonefx" or "arcfx" or "death") && shot.Fx == null) ok = false; // --flyms runs the world after the --skill cast (or the --teleport/--blink/--rope cast); on vmatrixfx it is the burst time, with --fx the time of the result show; on vstonefx and arcfx it is the time of the show
if (shot.Steps.Count > 0 && shot.Skill == 0) ok = false; // the steps are the --skill pose
if (shot.Steps.Any(s => s.Kind == ShotStepKind.Recast) && shot.Flyms == 0) ok = false; // a recast step casts again after the --flyms run
if (shot.Steps.Any(s => s.Kind == ShotStepKind.Hop) && (shot.Skill != WzSkillData.Ifrit || shot.Flyms == 0)) ok = false; // a hop step changes map after the --flyms run of the --skill 2121005 cast
if (shot.Mp > 0 && shot.Skill == 0) ok = false; // --mp sets the MP of the --skill caster
if (shot.PeerFx && shot.Skill == 0) ok = false; // --peerfx casts the --skill beside the caster
if (shot.Hp > 0 && shot.Skill == 0) ok = false; // --hp sets the HP of the --skill caster
if (shot.Down && shot.Skill != WzSkillData.ErdaShower) ok = false; // --down places the fountain with the Erda Shower key
if ((shot.Move || shot.Peer && !shot.Rope && shot.Blink != "float" && shot.Screen != "death" && shot.Status == null && shot.MinionHit == 0 || shot.NoFx || shot.Lock != null) && shot.Skill == 0) ok = false; // --move, --peer, --nofx and --lock are poses of the --skill buff (--lock rope also needs --at: the check above; --peer also rides --rope and --blink float)
if (shot.ComeIn > 0 && (shot.Skill == 0 || shot.Standoff <= 250 || shot.Flyms <= shot.ComeIn)) ok = false; // --comein moves the mobs in after the --skill cast of a caster that stands out of reach, inside the --flyms run
if (shot.Standoff > 0 && shot.Skill == 0) ok = false; // --standoff places the --skill caster
if (shot.Skill != 0 && shot.Screen != null && shot.Screen is not ("skill" or "stat200")) ok = false; // --skill rides only with the skill window and the fresh character's stat window (a buff shows in its stats)
if ((shot.Hit ? 1 : 0) + (shot.Skill != 0 && !shot.Hurt && shot.ArmSlam.Length == 0 ? 1 : 0) + (shot.Drop && shot.BossMob == 0 ? 1 : 0) + (shot.Dmg > 0 ? 1 : 0) + (shot.Hurt ? 1 : 0) + (shot.Teleport != null ? 1 : 0) + (shot.ManaWave != null && shot.ArmSlam.Length == 0 ? 1 : 0) + (shot.Blink != null ? 1 : 0) + (shot.Rope ? 1 : 0) + (shot.Mark > 0 ? 1 : 0) + (shot.BossMob != 0 ? 1 : 0) > 1) ok = false; // one pose per shot (--hurt takes a --skill beside it; --armslam takes a --manawave and a --skill; --drop may ride --bossmob for the layer shot)
if (shot.Screen is not ("skill" or "skillscroll") && shot.SkillTab != 1) ok = false; // --skilltab needs the skill window
if (shot.Tab != null && shot.Screen != "enhance") ok = false; // --tab picks the page of the enhancement window
if (shot.Fx != null && shot.Screen != (shot.Fx == "transfer" ? "tracetransfer" : "enhance")) ok = false; // --fx poses the result show of the enhancement window (transfer: the Trace Restoration page's, with --screen tracetransfer)
if (shot.Stars != -1 && shot.Screen is not ("enhance" or "equipui")) ok = false; // --stars sets the enhancement shot's star count (or the star count every worn piece carries in the equipui shot)
if (shot.Mesos >= 0 && shot.Screen != "enhance") ok = false; // --mesos sets the purse of the enhancement shot
if (shot.Potential != PotentialGrade.None && shot.Screen is not ("equipui" or "equipcompare")) ok = false; // --potential gives the worn pieces of the equipui shot a potential grade and the staged lines
if (shot.Flame && shot.Screen != "equipui") ok = false; // --flame gives the worn pieces of the equipui shot the staged flame lines
if (shot.Weapon && shot.Screen != "enhance") ok = false; // --weapon poses the worn weapon, not the first worn piece, in the enhancement shot
if (shot.FlameTiers && shot.Screen is not ("equipui" or "enhance")) ok = false; // --flametiers stages four lines of tiers T4..T7
if (shot.FlameRoll >= 0 && shot.Screen is not ("equipui" or "enhance")) ok = false; // --flameroll rolls the flame lines for real (Flame.RollFlame with that seed) instead of the staged ones
if (shot.FlamePct && shot.Screen is not ("equipui" or "enhance")) ok = false; // --flamepct swaps the staged flame lines for the percent set (equipui: every worn piece; enhance: the posed piece)
if (shot.Twin != -1 && shot.Screen is not ("enhance" or "equipcompare")) ok = false; // --twin puts two gloves of one kind in the bag and shows one of them
if (shot.VLevel >= 0 && shot.Screen is not ("skill" or "skillscroll") && shot.Skill == 0) ok = false; // --vlevel rides with the skill window or a --skill pose
if (shot.CLevel >= 0 && shot.Screen is not ("skill" or "skillscroll" or "vmatrix" or "stat" or "stat2" or "stat200") && shot.Skill == 0 && shot.Blink == null && !shot.Rope) ok = false; // --clevel rides with the skill window, the vmatrix screen, the stat window or a --skill/--blink/--rope pose
if (shot.BLevel >= 0 && shot.Screen is not ("skill" or "skillscroll" or "vmatrix") && shot.Skill == 0) ok = false; // --blevel rides with the skill window, the vmatrix screen or a --skill pose
if (shot.Talk != 0 && shot.Screen is not ("talk" or "shop" or "shopscroll" or "shopnotice")) ok = false; // --talk rides only with the talk/shop screens
if (shot.Job != 0 && shot.Screen is not ("job" or "job2" or "setup" or "stat" or "stat2" or "stat200" or "skill" or "skillscroll" or "keyskills") && !(shot.Screen == null && (shot.Hit || shot.Skill != 0 || shot.Hurt || shot.Teleport != null || shot.ManaWave != null || shot.Blink != null || shot.Rope || shot.Mark > 0 || shot.Drain >= 0 || shot.Aim > 0 || shot.Timers >= 0 || shot.BossMob != 0 || shot.BossBody != null || shot.BossKill))) ok = false; // --job rides only with the job screens, the stat window, the skill window (also scrolled to its end), the key window with skills and the game poses (--hit, --skill, --hurt, --teleport, --manawave, --blink, --rope, --mark, --drain, --aim, --timers, --bossmob, --bossbody, --bosskill)
if (shot.Screen == "talk" && shot.Talk == 0) ok = false; // the talk screen needs its NPC
if ((shot.Screen is "shop" or "shopscroll" or "shopnotice") && shot.Talk == 0) ok = false; // the shop screens need their keeper
if (shot.Travel != 0 && shot.Screen is not (null or "worldmap" or "worldmapsearch" or "worldmapask" or "worldmapcombo" or "worldmapworld" or "worldmapmaps" or "worldmaproot" or "minimap" or "minimapbig" or "minimapnpc" or "minimapfilter")) ok = false; // --travel needs the game, the world map or the minimap
if (shot.Spine != 0 && shot.Screen != null) ok = false; // the Boss Spine preview is its own screen
if (shot.BossMob != 0 && shot.Screen != null) ok = false; // the staged mob is a game shot, not a screen
if (shot.BossMob != 0 && shot.Spine != 0) ok = false; // the rig preview and the staged mob are two shots
if (shot.BossMob != 0 && shot.BossAt == null) ok = false; // --bossmob needs --bossat
if (shot.BossMob != 0 && (shot.Timers >= 0 || shot.Drain >= 0 || shot.Aim > 0 || shot.Aiticks > 0)) ok = false; // these poses stage something else
if (shot.MobPower && !shot.BossStatues) ok = false;
if (shot.BossMob == 0 && (shot.BossAt != null || shot.BossHp != null || shot.BossHide != null || shot.BossMark != 0 || shot.BossDmg != 0 || shot.BossFx != null || shot.BossWarn != null || shot.BossFade != null || shot.BossCastFx != null || shot.BossArms || shot.BossRegen || shot.ArmSlam.Length > 0 || shot.ArmClap.Length > 0 || shot.ArmGrab != null || shot.BossStatues || shot.BossPetrified || shot.BossFlame || shot.BossFlame2 || shot.BossWall)) ok = false; // the other --boss* options need --bossmob
if (shot.BossRegen && !shot.BossArms) ok = false; // the regeneration pose stages through --bossarms
if ((shot.ArmSlam.Length > 0 || shot.ArmClap.Length > 0 || shot.ArmGrab != null) && !shot.BossArms) ok = false; // and so do the arms' slam, clap and grab
if (shot.ArmSlam.Length > 0 && shot.ManaWave != null && shot.At == null) ok = false; // the Mana Wave of a slam pose starts at --at
if (shot.BossFlame && shot.BossFlame2) ok = false; // one flame pose at a time: the first stage or its revive stage
if (shot.BossPreload >= 0 && shot.Travel == 0) ok = false; // --bosspreload holds the black beat of --travel <bossMap>
if (shot.BossPreload >= 0 && shot.Screen != null) ok = false; // --bosspreload holds the black preload bar, not a --screen shot
if (shot.SpinePage != null && shot.Spine == 0 && shot.BossMob == 0) ok = false; // the alternate page needs --spine or --bossmob
if (shot.SpineAnim != null && shot.Spine == 0 && shot.BossMob == 0) ok = false; // the animation needs --spine or --bossmob
if (shot.SpineMs != null && shot.SpineAnim == null && shot.BossFx == null && shot.BossWarn == null && shot.ArmSlam.Length == 0 && shot.ArmClap.Length == 0 && shot.ArmGrab == null && shot.Status == null && shot.MinionHit == 0 && !shot.MobPower) ok = false; // the time needs --anim, --bossfx, --bosswarn, --armslam, --armclap, --armgrab, --status, --minionhit or --mobpower
if (shot.NoFlip && shot.SpineAnim == null) ok = false; // the flip preview switch needs --anim
if (shot.NoFlip && shot.BossMob != 0) ok = false; // --noflip is the rig preview only; a staged mob follows its MobData NoFlip
if (!startOk) ok = false;
if (!ratioOk) ok = false;
if (!ok)
{
    Console.WriteLine("usage: MushTown.Client [--perf] [--sure-enhance] [--enhance-start-stars <0..30>] [--final-ratio <x>] [--host | --join <ip>] | [--shot <file.png | file.jpg> [--skin <0..42>] [--map <id>] [--mapms <ms>] [--spine <id>] [--spinepage <key>] [--anim <name>] [--ms <ms>] [--noflip] [--bossmob <id>] [--bossat <x,y>] [--bosshp <1..100>] [--bosshide <slot,...>] [--bossmark <1..10>] [--bossdmg <n>] [--bossfx <effect>[:<anim>]] [--bosswarn <attack7|attack8>:<x,...>] [--bossfade <0..100>] [--bosscastfx <skillId>] [--eyefade <0..100>] [--eyethrow] [--bossarms] [--bossregen] [--armslam <1..8,...>] [--armclap <1..3,...>] [--armgrab <hold|hold_stand|hold_fail>:<1|2|3|5|6|7>] [--bossstatues] [--bosspetrified] [--bossflame] [--bossflame2] [--bosswall] [--travel <id> [--bosspreload <n>]] [--action <name>] [--frame <n 0-based>] [--facing left|right] [--screen saves|server|chars|chars2|job|job2|setup|loading|delete|inv|invtrace|use|dropqty|dropqtymax|cashuserename|invscroll|stat|stat2|stat200|death|equipui|equipsetpart|equipcompare|enhance|enhancebagfull|tracetransfer|tracetransferempty|tracetransferdone|tracetransferreject|decorations|arc|arcask|arcfx|hyper|hyperlv|hyperpop|hyperpopdrag|hyperup|hyperreset|hyperhover|hyperhovermax|inner|innerlegendary|innerreset|innerresetlock|innerresetpoor|innerwords|damageskins|damageskinsempty|damageskinsselect|damageskinsdeleted|damageskinsask|dec|etc|hud|fashionworn|skill|skillscroll|quest|questask|questforfeit|questpick|talk|settings|settingsrates|settingseffects|shop|shopscroll|shopnotice|minimap|minimapbig|minimapnpc|minimapfilter|worldmap|worldmapsearch|worldmapask|worldmapcombo|worldmapworld|worldmapmaps|worldmaproot|keys|keyskills|quickedit|quickeditswap|quickeditnocap|menu|guide|guidecard|macro|macrohold|macrobind|macromove|party|partysearch|partyask|boss|bosslevel|bossin|bossout|bossenter|bossentermember|cashshop|cashshopfashion|cashshopfashionoutfits|cashshopreset|cashshopempty|cashshopcart|cashshopladder|cashshopbeauty|cashshopbeautygear|cashshopface|cashshopfacegear|cashshopcheckout|cashshopbuyall|cashshopnotice|vmatrix|vmatrixup|vmatrixfx|vmatrixresult|vmatrixreset|vmatrixshort|vstoneinv|vstone|vstonemax|vstoneresult|vstoneunlock|vstonefx|vstoneunlocked|vstoneunlockedpts|vmatrixlocked|vmatrixopened|vmatrixtip|vmatrixtip0|vtransform|vtransformshort] [--skilltab <0|1|2|3|4|5>] [--tab <star|flame|potential|trace>] [--stars <0..30>] [--mesos <n>] [--fx <success|fail|destroy|protected|fullwait|fullsuccess|fulldestroy|potchoice|potchoiceflip|potchoicerank|potshow|potrankup|flameeternal|flameblack|flamechoice|flamekeepold|flamekeepnew|transfer>] [--flame] [--flamepct] [--flameroll <seed>] [--flametiers] [--weapon] [--potential <rare|epic|unique|legendary>] [--twin <plain|strong>] [--vlevel <0..30>] [--blevel <0..60>] [--clevel <0..30>] [--talk <npc>] [--job <id>] [--hit | --skill <id> [--weak] [--ignite] [--meteor] [--sturdy] [--ifrit] [--down] [--step <cast|fly|recast|hop|die|revive|lift|land|slay>:<n>]... [--flyms <ms> [--recast <ms>] [--hop <map>]] [--blocks <1..11>] [--standoff <px> [--comein <ms>]] [--mp <n>] [--hp <n>] [--move] [--peer] [--nofx] [--peerfx] [--lock <swing|rope> [--at <x>,<y>]] | --drop | --mark <1|2|3> | --drain <0..5> | --hurt [--hurtblink | --hurtmiss] | --hurtpre | --teleport <left|right|up|down> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>] [--teleportpre] [--teleportfrom <rope|swing>] | --manawave <boost|air|float|release|timeout> --at <x>[,<y>] [--hold <ms>] | --rope --at <x>[,<y>] [--flyms <ms>] [--peer]] [--dmg <n>] [--dmgskin <id>] [--crit] [--show] [--wear] [--wear-only <slots>] [--totemwin] [--arcwin] [--equippage <pet|android>] [--totems <0..3>] [--aiticks <n>] [--worldhurts] [--deaths <0..5>] [--bosskill] [--bosscharge <ms>] [--bossbody <slam|safe|rocks|dive>:<ms>] [--revive] [--hover <x,y> [--press]] [--exp <0..100>] [--timers <0..239>] [--cdskip <1..100> (only with --screen keyskills --timers <1..239>)] [--cdr <1..30> (only with --screen keyskills --timers <1..239>)] [--passivelv] [--aim <1..5>] [--ownfx <0..100>] [--otherfx <0..100>] [--noshake] [--status <stun|slow|reverse|poison|blind>] [--minionhit <8800113..8800116>] [--mobpower] [--potioncd <1..10>]]");
    Console.WriteLine("--shot is headless: no window is ever shown and the focus stays where it is. --show opens the window (full screen, shown until the shot is saved).");
    Console.WriteLine("--sure-enhance makes every Star Force attempt succeed (a test switch for acceptance: the same cost, +1 star each, up to the cap; this machine only, not saved, not sent to peers). The enhancement window shows TEST: always success.");
    Console.WriteLine("--enhance-start-stars <0..30> (a test switch for acceptance, alone or with --sure-enhance): a piece with no stars put into the enhancement window gets that many stars; a piece with stars is not changed; 0 = off; outside 0..30 is this usage; level 140 pieces only (a lower level piece has a lower star cap). Window line: TEST: start at N stars.");
    Console.WriteLine("--perf draws a live performance overlay over the game: FPS, frame/Update/Draw/Pump ms, and the AssetLoader backlog. Logs startup and cash shop input, music, build, draw and synchronous texture misses. Use it on a live start (--host/--join or menus); a --shot never shows it.");
    Console.WriteLine("--final-ratio <x> multiplies every hit's final damage (default 1: no change). A test knob for boss tuning; in net play the host's value rules and a joiner's is ignored.");
    Console.WriteLine("--mesos <n> (with --screen enhance): the mesos of the shot's character, so the page button draws its live art and its price line is real; without it the save's own mesos are shown.");
    Console.WriteLine("--blink <ground|float> --at <x>[,<y>] [--hold <ms>] [--flyms <ms>] casts Blink for real: ground teleports to a random floor (the console prints where), float jumps, casts in the air and shows the hover (--hold holds a direction key that long; releasing it ends the hover; --peer with float shows it as another player's cast).");
    Console.WriteLine("--down (with --skill 400001036) presses Down with the Erda Shower key: the real fountain cast (Erda Fountain); --flyms 1600 shows it standing, 4000 its first attack.");
    Console.WriteLine("--totemwin (only with --screen equipui) opens the totem window of the equipment window (closed by default). --totems <0..3> (with --screen stat, stat2 or equipui) keeps that many worn totems; to see the change in the small window give --totemwin too.");
    Console.WriteLine("--screen death --flyms <ms> poses the tombstone at that age; add --peer to show another player's death instead. Without --flyms it shows the resting tombstone.");
    Console.WriteLine("--mapms <ms> (with --shot): the animation time of the map's Spine backgrounds and objects (0 = first frame).");
    Console.WriteLine("--spine <id> (with --shot): draw that Boss Spine rig on a plain background, without the map or HUD (e.g. 8800102).");
    Console.WriteLine("--spinepage <key> (with --spine or --bossmob): draw that phaseAtlas page instead of the main page (8800102: 3 or 4); only the page texture changes.");
    Console.WriteLine("--anim <action|animation> (with --spine): play a WZ action through the rig's action map (e.g. stand, attack4, die1) or a skeleton animation name (e.g. 01_stand); without it the setup pose is drawn. With --bossmob: the staged MobArt action (WZ action name; hit1 proves the fallback).");
    Console.WriteLine("--ms <ms> (with --spine/--bossmob and --anim, or with --bossfx or --bosswarn): the exact animation time (default 0); the same action and time give the same pose.");
    Console.WriteLine("--noflip (with --spine and --anim): preview only; ignore the animation's flipX and flipY timelines and draw the setup flips (default: use the timelines).");
    Console.WriteLine("--bossmob <id> --bossat <x,y> (game shot; --bosspose is the same option): stage one Spine mob (8800102) in the map; --bossat is its feet. --at <x[,y]> places the player instead (ground nearest below y), --job poses the player's class.");
    Console.WriteLine("--bosshp <1..100> (with --bossmob): stage its HP percent (default 100: full top bar, no head-top green bar). --bosshide <slot[,slot...]> hides slots (e.g. L_arm,L_arm_b,R_arm).");
    Console.WriteLine("--bossmark <1..10> (with --bossmob): set Poison Chain mark layers over its head. --bossdmg <n> (with --bossmob): one real ApplyHit (a damage number; never kills) and starts HitBlendEffect (its on/off timing is inferred).");
    Console.WriteLine("--bossfx <effect>[:<anim>] (with --bossmob): play that WZ spine_effect sub rig, e.g. puple or body_attack; --ms advances it. A main-skeleton event also starts a sub animation of the same name (inferred: 8800102 attack4 bust_* -> body_attack).");
    Console.WriteLine("--bosswarn <attack7|attack8>:<x,...> (with --bossmob 8800102): that attack's ground picture (attack7 = green box, attack8 = falling rock) at each x on the body's ground, played to --ms.");
    Console.WriteLine("--bossfade <0..100> (with --bossmob): stage the body's spawn-fade opacity percent (default solid). --bosscastfx <skillId> (with --bossmob): spawn that skill's cast effect at the boss's feet, mid-effect (the front-layer proof).");
    Console.WriteLine("--eyefade <0..100> (with --shot): stage the eaten Eye's ground shadow at that opacity percent (the 1 s fade; no shadow by default).");
    Console.WriteLine("--eyethrow (with --shot): stage the Eye mid-throw at the altar (half-way through the 400 ms throw; the fade starts only on landing).");
    Console.WriteLine("--ownfx / --otherfx <0..100> (with --shot): the opacity of my skill effects / the other players' (default 100, never the saved setting); --noshake: no screen shake; --peerfx (with --skill): another player beside the caster casts it too.");
    Console.WriteLine("--minionhit <8800113..8800116> (with --map): that summon's hit on the character (--peer: on another player beside him), --ms after it; --mobpower (with --bossstatues): the Boogies' power-up, --ms after it.");
    Console.WriteLine("--status <stun|slow|reverse|poison|blind> (with --shot): the status's animation on the character's head (--peer: another player beside him has the other one; with reverse, the same one); --potioncd <1..10> (with --map 280030000): the potion countdown with that many seconds left.");
    Console.WriteLine("--armslam <1..8,...> / --armclap <1..3,...> (with --bossarms): those arms (Arm N = mob 8800102+N) play their slam / the arms of those rows (1 upper, 2 middle, 3 lower) play their clap; --ms is the time in the action.");
    Console.WriteLine("--armgrab <hold|hold_stand|hold_fail>:<1|2|3|5|6|7> (with --bossarms): that grab arm plays it, the player in its hand (not in hold_fail); --ms is the time in it.");
    Console.WriteLine("--bossarms/--bossstatues/--bosspetrified (with --bossmob): stage the fight's eight arms (8800103..8800110) / the ten statues (8800111..8800115 twice each) / one petrified regen mob (8800130), solid; --bossregen (with --bossarms): stage the arms mid-regeneration (regen shaping, 0.3 s into its 2 s); --bossflame/--bossflame2 (with --bossmob): stage the Fury's Flame (8800117 / its revive stage 8800120) on its fixedPos ground (the side platforms stand with 8800117 only); --bosswall (with --bossmob): stage the Stone Wall (8800118) at the body's ground spot.");
    Console.WriteLine("The --bossmob shot log prints action, animation name/time, page, HP, body size and whether a finished die1 was removed.");
    Console.WriteLine("--bosspreload <n> (with --travel <bossMap>): advance n Boss Spine preload steps and hold the black progress bar for screenshot checks.");
    Console.WriteLine("The picture is always 1366x768 (one file pixel is one game pixel). .png saves a PNG, .jpg and .jpeg save a JPEG, any other extension is refused. --press (with --hover) holds the mouse button down there: the button shows its pressed art.");
    Environment.ExitCode = 1;
    return;
}

try
{
    using var game = new MushTownGame(shot, host, join, perf, sureEnhance, startStars, finalRatio);
    if (shot.Path != null && !shotShow) game.RunHidden();
    else game.Run();
}
catch (Exception ex) when (ex is InvalidDataException or IOException)
{
    CrashFile.Write(ex);
    Console.WriteLine($"error: {ex.Message}");
    Environment.ExitCode = 1;
}
catch (Exception ex) // anything else: leave a crash file, then fail loud
{
    CrashFile.Write(ex);
    Console.WriteLine($"error: unexpected crash, see logs/crash-{Environment.ProcessId}.log");
    Environment.ExitCode = 1;
}
