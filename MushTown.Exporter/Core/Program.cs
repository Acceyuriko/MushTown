using MushTown.Exporter;

// Subcommands:
//   smoke    [DataDir]                        WzLib open test (default)
//   dump     <path-under-Base> [depth]        print WZ node structure
//   catdump  <Category> <path> [depth]        same, inside a category wz
//   find     <node name>                      locate nodes by name under Base
//   cat      <Category> <path>               print a string node's full value
//   raw      <Category> <path> <out>         save a raw-data node's bytes
//   spine    <skel-file> [bone]              print a .skel rig's bones, slots, and timelines
//   spinebake [id|all]                       bake ClassSelect rigs to assets/spine/
//   spineboss [id|all|scan] [OutDir]         export one 2.1 Boss rig, the BossSpineIds set, or scan every mob rig
//   arcane   [OutDir]                        raw-export the not-yet-open Arcane River plan maps+mobs (lists/arcane-maps.json + lists/arcane-mobs.json); opens nothing (no world-map node)
//   cra      [OutDir]                        export CRA lobby/5 battle maps, 14 mobs (finalmaxHP), 3 reactors, Bgm29/Mob SFX, MobSkills, and boss UI
//   cpap     [OutDir]                        export Chaos Papulatus lobby/battle maps, mobs, reactors, BossPapulatus parts, items (no Soul Shard), and boss UI
//   gollux   [OutDir]                        export Gollux lobby/head/reward maps, mobs 9390600..602/620..623/9601461/9601462/9601463, BGM, and boss UI
//   zakum    [OutDir]                        export Chaos Zakum map 280030000, body/arms/summons, and assets/mobskill.json
//   uipng    [Category] <node-path> <out.png>   save one canvas as png
//   export   [DataDir] [OutDir]               export map + character assets
//   sound    [OutDir]                        export only the sounds
//   vcore    [OutDir]                        export only the V Matrix node table (assets/vmatrix.json)
//   symbols  [OutDir]                        export only the six Arcane Symbols (assets/item/1712001..6.json + icons)
//   medals   [OutDir]                        export only the two Medals of Honor (assets/item/2431174.json, 2433103.json + icons; the list is Export/lists/honor.json)
//   petart   [OutDir]                        export nine pets and their pet equipment animation frames
//   panel    <name> [OutDir]                  export one panel's art (inventory|equip|hyper|ability|enhance|stat|skill|passive|quest|map|keys|menu|quickmenu|chat|shop|buff|guide|party|cashshop|loading|vmatrix|petteleport|petset|boss)
//   questscan <npcid> [<npcid>...]       list quests starting/ending at these NPCs
//   pick item <folder> <prefix>          list Character part ids with names
//   pick hair <out.png> <id,id,...>       contact sheet of the doll per hair
// Re-run export for the Zakum face and eye art, eight transparent equips and the cash shop catalog.
// Only smoke and export take a DataDir; the others always read the default one,
// so their first argument is their own.
//
// Rerun after you pull a change (the client stops at start when a file is missing or old):
//   arcane - T-20261229222811 raw-exports the not-yet-open Arcane River plan maps (lists/arcane-maps.json) and mobs
//             (lists/arcane-mobs.json) as data + art only: no world-map/minimap panel is written (those ride
//             lists/maps.json), and open maps are never overwritten. Rerun after either list changes.
//             A full export re-exports the arcane mobs that are in the Mobs table with includeMeta (Export.cs
//             passes it for ArcaneMobIds), same file shape; the 55 table-outside kinds are written only here.
//             T-20261230002256: all 492 plan maps export; pt=3 contact doors keep their target and hRange/vRange
//             with no art (the client travels on entering the rectangle), and a normal spawn the 3-point spread
//             cannot hold keeps its WZ point (450002019 keeps all 28 points single).
//             Exit code: 0 = everything exported; 1 = failures remain (see the arcane maps/mobs tail lines).
//   vanishing (or export) - T-20261229222628 refreshes all open Vanishing Journey maps from their individual
//             sources, including the village, passages 005/007/105/107/100 and the hidden 260/261, and the map panels.
//             T-20261229222629: the Erda mobs 8641001-8641006 are exported by `export`/`arcane` from their own WZ art.
//   export  - T-20261230002331: a linked mob (info/link) reads its attack metadata (attackAfter, range, hit/effect/ball)
//             from the linked image. Rerun the full `export` for the linked mobs outside the arcane plan.
//   export  - T-20261230002332: normal type-2 shots export bulletSpeed (300 when WZ omits it) and the server fires them.
//             Rerun the full `export` for every type-2 mob JSON.
//   export  - T-20261230002333: normal type-7 attacks export rotateMinAngle/rotateMaxAngle/rotateMinDistance (project rule: WZ has no
//             algorithm; the server judges the mirrored range box with the sp dead zone, the client turns the effect downwards); every
//             mob with meta exports info/specialDieAction (the client plays dieF on death); ExportMobSkills also exports 8643007's
//             disease 123/4 (Stun 3 s). Run the full export.
//   gollux (or export) - T-20261223102910 exports Gollux accessory sets 315..318 (assets/set/315..318.json) and populates SetId on the 16 Gollux accessory item defs (including flat incMHP/incMMP and display-only Freeze 10241).
//   gollux (or export) - adds Lucia's shop currency icon (item/4310288_shop.png) from info/iconShop.
//   gollux (or export) - Hellux 3-core update adds reward heart 9601462 and overrides 9390600..602 HP to 350B/350B/70B (9601461 retained).
//   gollux (or export) - T-20261223102909 remaps reward map 863010700 out00 -> lobby 863010000:sp, exports mob FixedDamage/Invincible (9601461/9601463), Gollux Coin 4310288, and the 16 Gollux accessories (Cracked/Solid/Reinforced/Superior).
//   gollux (or export) - T-20261223102905 adds Gollux lobby 863010000 (out00 return portal), head battle map 863010600 (5 footholds, 4 hidden portals, 15s potion CD), reward map 863010700 (raw data/art only), mobs 9390600..602/9390620..623/9601461/9601462/9601463, bossenter_mob_16.png, and Hard difficulty override in bossparty.json.
//   export  - T-20261225233937 adds 100 Shoes, 100 Gloves, and 95 Accessories (5 pure 1x1 without ItemEff deferred: 1012901/1012900/1022340/1022396/1022395), lists move-effect items 1082588/1082581/1032324, and extends ItemEff fallback (with string z lookup) to Accessory\. Run the full export.
//   export  - T-20261225233936 adds 100 royal/new-release Tops and 100 Bottoms (preserving existing 89/69 items; WZ price NX*10,000 cur > old, else 30M). Run the full export.
//   export  - T-20261225233935 adds 99 royal/Master Label capes (50M; 30 real Character/Cape + 69 ItemEff; 1103966 deferred with no art) and renames TryAddItemEff with secondary link resolution. Run the full export.
//   export  - T-20261225233934 adds 99 royal/Master Label cash weapons (Wp + group 30; 1702405 at 35M, 98 at 50M; 1703339 deferred for WZ self-looping icon), extends ItemEff fallback to 1x1 weapon frames (1703646), and adds cycle detection to UiPng/WzNodeUtil. Run the full export.
//   export  - T-20261225233933 adds 100 royal/PSSB hats (35M) and 100 outfits (45M) to the cash shop, and extends ItemEff fallback to 1x1 animated hats. Run the full export.
//   export  - T-20261225233932 exports info/effect (Effect/CharacterEff.img/*) move effects, adds bottoms 1062114/1062116/1062119 to the cash shop, and exports royal move-effect items 1082588/1082581/1032324. Run the full export.
//   export  - T-20261223102903 & T-20261223102904 add Universal Transparent Weapon (1702585) and popular cash sets 1-11 (male & female) to the cash shop. Run the full export.
//   export  - T-20261225162829 expands character skins from 6 to 43 (2005, 2041, 2050, 2051 excluded for missing ghoststand/1 frames). Run the full export.
//   export  - T-20261225162826 adds 89 coats and 66 pants to the cash shop (1062114, 1062116, 1062119 deferred for movement effects). Run the full export.
//   export  - T-20261225162825 adds coupon hair styles. Run the full export for the doll parts, coupon definitions and catalog.
//   export  - T-20261225144629 adds the coupon faces (including doll parts) and updates cash shop prices. Run the full export.
//   export  - the popular cash shop cosmetics (T-20261223102901): 14 hairs, 12 faces, 10 damage skins and the Beauty list's scroll bar. Only a full `export`
//             writes the hair and face doll parts (assets/chara/hair, face; Ciel Hair's jump with all 4 of its frames) and lists the new skins in the manifest.
//   export  - the Chaos Zakum drops (T-20261220213451): assets/item gets their eleven new items (the weekly crystal 4001928, the three weapons, the
//             unimplemented-weapon dummy 1302312, the hat, face, eye, belt and cape pieces), and assets/set/462.json (Boss Accessory Set) is new.
//   panel cashshop - the pet and pet equipment descriptions now say that other players see the pets and the worn equipment and do not get the Attack bonus (T-20261212142743:
//                   pets are shown to the other players). Rerun after this change; it only rewrites the descriptions in assets/item/<pet and pet equipment id>.json.
//   panel cashshop - refresh pet descriptions after the Pet slots were added.
//   panel cashshop - the pet and pet equipment descriptions now say what the set bonus (+8/+18/+36) and the worn equipment give, and that the equipment
//                   shows on its pet (T-20261212142948). Rerun after this change. The worn equipment is drawn from assets/pet/equip/<equip>/<pet>/art.json (the `petart` command); its art did not change.
//   panel cashshop - exports the nine Luna Petit pets, seven pet equips and their WZ icons and compatibility; its description now
//                   says the equipment goes on a pet but changes no appearance or stats yet (T-20261212142744). Rerun after this change.
//   export  - Lento and Pio stock Power Elixir (T-20261211110133). Rerun to generate assets/item/2000005.json
//             and its 32 px WZ icon assets/item/2000005.png (replaces the old art override). An old assets/ has no item definition and the client stops at startup.
//   export  - the equip json got NoPotential / FixedPotential (WZ info/noPotential, info/fixedPotential), and a piece with no price node
//             now fails the export (price 0 is fine; the client no longer checks the price). An old assets/item/*.json lacks the two fields
//             (T-20261208161122): the client reads them as false, so the potential rules go wrong until you rerun.
//   export  - the start gear changed (the start gear is the eleven-piece starter kit).
//           - the equipment tooltip was reworked (the set table assets/set/448.json; the required stats, the category and the
//             set number in the equip json; the ui/etip_*.png art; `panel stat` exports the etip art too).
//           - the swing actions changed (body, hair, face and all exported gear got swingO2 and swingO3).
//           - the fly action was added (body, hair, face and all exported gear got fly: the floating pose of Mana Wave's slow fall).
//           - the stabO2 action was added (body, hair, face and all exported gear got stabO2: the last step of the Flame Orb and Explosion scripts; the State action byte 17 is new, so host and joiners must run the same build).
//           - a Fire/Poison skill's art or numbers changed (assets/skill/wz/<id>.json and its art): the skill's own file, MushTown.Shared/Skills/FirePoison/<Skill>.cs,
//             says what its export holds and when to run `export`. The client stops at start when an exported wz def or art is missing or old (GameAssets.cs).
//           - the map background was fixed (back is exported in the order of its node numbers, not the order of the WZ file: the Erda
//             maps 450001000 and 450001010 store it out of order; an ani back is saved as back/<set>/ani/<no>.png, no longer over the plain back of the
//             same number). The old assets/maps/*.json and assets/back pictures draw the sky layers over the scene: run `export`.
//           - the dodge changed (the mob json got Acc; an old one reads 0 and the dodge rate comes out wrong. effect/hurtdmg.json
//             got the Miss word and effect/hurtdmg/Miss.png; an old hurtdmg.json has no Miss word and the client fails on a dodge).
//           - the monster MP was added (the mob json got MaxMp from WZ info/maxMP; MP Eater absorbs it). Rerun export after the change;
//             an old mob json has MaxMp 0.
//   export  - the V point items were added (lists/vstones.json: the Nodestone and the gemstones, 15 ids): item/<id>.json, their icons and manifest.VStones are new; an old assets/ lacks them.
//           Rerun export after the list changed.
//   export  - the five empty boss maps now carry hide/tags/spineRandomStart, 410013608 back 1 bakes its t=0 draw order, and
//           Eye of Fire (4001017) joins item/<id>.json + item/<id>.png. Rerun export after this change.
//   zakum (or export) - map 280030000 now carries its altar reactor (2111101): the Reactors list in the
//           map json plus reactor/2111101/x.png. Rerun `zakum` after this change; an old map json reads
//           back with an empty Reactors list and simply shows no altar.
//   export (or `symbols`) - the six Arcane Symbols were added (T-20261114000523): item/1712001..6.json (Arc from WZ info/incARC) and their icons.
//           The client stops at start when one is missing (GameAssets reads the six ids).
//   export (or `medals`) - the two Medals of Honor were added (T-20261210111044, lists/honor.json): item/2431174.json and 2433103.json (HonorExp is the list's number, the wiki's 10 and 150) and their icons.
//           The client stops at start when a drop table names one and it is missing (GameAssets.ValidateDropTables).
//   export  - the gems that open a node (C3b): item/<id>.json got OpenCore and GemAnim, and vmatrix.json (also `vcore`) got GemOnly and LockedDesc on the nodes; an old assets/ has no GemOnly node and
//           Mirror World and Mitra's would only give V points. Rerun `export` (or `vcore` for the nodes, `export` for the items) and `panel vmatrix` (the next line).
//   export (or `panel vmatrix`) - C3b: the gem open animations assets/ui/vgem_fx<0..3>_<0..24>.png (100 frames, one canvas each), vgem_res_unlock.png and vgem_res_cover.png (the unlock result page).
//   export  - the mobs got their WZ touch box (mob/<id>.json TouchBox, T-20261224104736). `zakum` redoes only the Zakum mobs, so rerun `export` for all maps' mobs.
//           With an old mob json nothing stops: the server silently keeps the box around the feet (35 x 45 px, a boss 60 x 60).
//   export  - every mob frame got its WZ lt/rb (mob/<id>.json Actions/Frames/Box, T-20261224200151): hits and touches go by the box of the picture shown.
//           `zakum` redoes only the Zakum mobs, so rerun `export`. With an old mob json nothing stops: a frame-art mob is judged as before (the line at
//           its feet, the old touch box). Zakum's body and arms are Spine and take their boxes from the rig, no rerun needed.
//   export  - the mobs got WZ info/bodyAttack (mob/<id>.json BodyAttack, T-20261222220534): only a mob with it hurts by touching. `zakum` redoes only the Zakum mobs,
//           so rerun `export`. With an old mob json nothing stops: no mob hurts by touching.
//   zakum (or export) - the Zakum arm mob jsons now carry effect triggers read from the event strings (T-20261222220524, EffectTriggers.EventString): an old
//           assets/ plays the arms' slam and clap without their ground circles, hands, warning lines and lasers.
//   zakum (or export) - the Zakum body got the pictures of its stage 3 attacks (T-20261222220533): mob/8800102.json AreaWarnings (the green box "attack7" and
//           the falling rock "attack8", frames under mob/8800102/) and the action "attackAfter7" (04_jump_end, the landing). The re-export is required: with an old
//           assets/ the client stops with an error when a ground picture arrives (AreaWarningEvent), and the landing shows the idle instead.
//   zakum (or export) and sound (or export) - the Zakum explosion got its hit on the character (assets/effect/explosionhit.json and effect/explosionhit/) and its
//           sound (assets/sound/zakum_explosion.wav) (T-20261224000523). With an old assets/ the client stops at start (the sound) or when the explosion hits.
//   zakum (or export) - the flying Zakum summons (8800112..8800116) got their speed from WZ info/flySpeed (T-20261223230346): an old mob json has speed 100 and they fly at the wrong speed.
//   zakum (or export) - the Stun and Slow head animations were added (T-20261222220531): assets/effect/stun.json, slow.json and the pngs under effect/stun/
//           and effect/slow/ (see ExportPlayerStatus.cs). With an old assets/ the client stops with an error when a status is put on.
//   zakum (or export) - the Zakum summons got their attacks (T-20261222220539): assets/effect/reverse.json, minionattack<mob>.json, minionhit<mob>.json and their
//           folders (see ExportPlayerStatus.cs). With an old assets/ the client stops with an error when a summon attacks or the Reverse status is put on.
//   zakum (or export) - the Zakum arm mob jsons got the actions holdStand and holdFail (T-20261224152013): without them the grab poses (--armgrab) show the idle arm.
//   zakum (or export) - the rest of the summons' attacks (T-20261224201227): assets/effect/poison.json, blind.json, blindsight.png, minionhit8800116.json,
//           powerup.json, powerupicon.json and their folders (see ExportPlayerStatus.cs). With an old assets/ the client stops with an error when one of them is shown.
//   export (or `panel vmatrix`) - the Use Nodestones box was added (C3): assets/ui/vgem_*.png (the two boxes, the buttons, the result orb and text; see ExportVMatrixUi.cs). The client stops when one is missing.
//   export (or panel vmatrix) - C2: assets/ui/vtransform_bg.png + vtransform_confirm/close/up/down/max_*.png; the client stops when one is missing.
//   export (or `vcore`) - the V Matrix node table changed (assets/vmatrix.json, see MushTown.Exporter/Export/ExportVCore.cs). The Matrix window reads it. `vcore` now also reads the skill WZ for the common
//           nodes' passive numbers (C6), so it loads the skill packs and is slower than before.
//   export (or `panel vmatrix`) - the Matrix window was added: assets/ui/vmatrix_*.png (window, cells, digits, the skill window banner, one icon per node;
//           see MushTown.Exporter/Export/ExportVMatrixUi.cs). The client stops at start when one is missing.
//   export (or `panel vmatrix`) - the Matrix window became operable (B4): the upgrade and result boxes, their buttons and the 10 burst frames are new files, and the boost node icons
//           are now one picture of all the skills they raise (1 icon, 2 cut by a diagonal, 3 in 120 degree sectors). An old assets/ shows the first skill icon only.
//   export (or `panel loading`) - the loading screen backgrounds: assets/ui/loadbg/ (one set per UI/LoginBack.img/WorldSelect subfolder, its full-screen frames + sets.json;
//           see ExportLoading.cs). The client stops at start when sets.json is missing. Rerun after a new/edited WorldSelect world.
//   sound   - once after the decoder changed (every wav is encoded again). It exports only the sounds: the effects, the bgm of
//             each map and the login theme.
//   sound   - the enhancement window's Star Force show sounds were added (assets/sound/ench_sf_*.wav, about 26 files: the try, the
//             item light, the banner word and the star-strip burst, plus fail / destroy / protected; see SoundExport.cs and
//             MushTown.Shared/Data/EnhanceSound.cs). Rerun `sound` after adding or changing them. The client reads them on the first
//             Enhance click and a missing one only plays nothing (it logs), so an old assets/ still runs without them.
//   sound   - the full-screen high-star show sounds were added (assets/sound/ench_fs_*.wav, 7 files: the wait start and its two loop
//             tracks, the success end + loop, the destroy end + loop; the loops are written untrimmed so their seam stays exact; see
//             SoundExport.cs and EnhanceSound.FullWaitStart / EnhanceFullSfx). Rerun `sound` after adding or changing them. The client
//             reads them when a 20+ star show starts (lazily) and drops the loops when it closes; a missing one only plays nothing (it
//             logs). Never preload them: the four loops are 30-59 s of PCM (about 30 MB).
//   export (or `panel enhance`) - the enhancement window was added: assets/ui/ench_*.png (the frame, the four pages,
//           their tabs, the boxes, the star, the flame tier digits, the potential grade bars and the page buttons;
//           see MushTown.Exporter/Export/ExportEnchantUi.cs). The Trace Restoration page adds the traceTransfer frame, tab,
//           Transfer button and the blue dashed slot (cut from the traceTransfer onEquip overlay). The client stops at start when one is missing.
//   export (or `panel enhance`) - the result show of a Star Force attempt was added: assets/ui/enchfx/ (fx.json + b<band>_<action>_<layer>_<i>.png, about 1000 pictures: Enchant.img/effect/starForce;
//           see ExportEnchantFx in ExportEnchantUi.cs). The enhancement window reads fx.json at the first click of Enhance (before anything is paid) and fails when it is missing.
//   export (or `panel enhance`) - the Black Rebirth Flame's full-screen keep/replace screen was added (T-20261208095253): assets/ui/flamechoice/ (fx.json + card_before/card_after/card_over, info_top/info_btm, item_frame and
//           flip_front_<i>/flip_back_<i>, 36 pictures; Enchant.img/fullScreen_bonusStat, ExportChoiceScreen in ExportEnchantChoice.cs). The flip sound is the Bright Cube's (ench_pc_flip), no new sound. An old assets/ stops the screen (no fx.json).
//   export (or `panel enhance`) - the Flame page's two flames changed (T-20261208094042: the red flame is gone, the Black one is new): assets/ui/ench_flame_black.png (Item.wz 2048753) and the light around the item of the two
//           flame rerolls, assets/ui/enchfx/f_eternal_item_<0..11>.png / f_black_item_<0..11>.png and the Flame table of enchfx/fx.json. An old assets/ stops the Flame page (no black icon) and the reroll show (no Flame table).
//   sound   - the Flame reroll's two try sounds were added (T-20261208094042): assets/sound/ench_bs_try_eternal.wav and ench_bs_try_black.wav. A missing one is only logged: the reroll plays without it.
//   export (or `panel enhance`) - the Potential reroll's lights were added (T-20261208094043): assets/ui/enchfx/p_<rare|epic|unique|legendary>_<try|rank>_item_<0..11>.png and p_<grade>_rank_text_<0..9>.png (Legendary has no rank), and the
//           Potential table of enchfx/fx.json (Enchant.img/effect/potential). T-20261209163457: a plain reroll plays only the try, so the success light and word pictures (p_*_succ_*) are no longer exported (old ones in assets/ stay unused). An old assets/ stops the reroll (no Potential table).
//   sound   - the Potential reroll's seven sounds were added (T-20261208094043): assets/sound/ench_pt_try_<rare|epic|unique|legendary>.wav and ench_pt_rank_<epic|unique|legendary>.wav. A missing one is only logged: the reroll plays without it.
//   export (or `panel enhance`) - the Trace Restoration transfer's light was added (T-20261208093339): assets/ui/enchfx/t_keep_item_<0..17>.png and the TraceKeep list of enchfx/fx.json (Enchant.img/effect/traceTransfer/keep/itemIcon); the banner word is
//           the Star Force band 2 success word that is already exported (b2_success_text_<i>.png). An old assets/ does not stop the transfer: its fx.json has no TraceKeep (the list is empty by default), so the show plays only the banner word and no light.
//   sound   - the transfer's light charge was added (T-20261208093339): assets/sound/ench_tt_item_keep.wav (Enchant_TraceTransfer_ItemIcon_Keep_Try). A missing one is only logged: the transfer plays without it.
//   export (or `panel enhance`) - the full-screen show of a 20+ star attempt was added: assets/ui/enchfull/ (fx.json + wait/success/destroy discs, info bars and the cut screen-effect frames: Enchant.img/fullScreen_starForce;
//           see ExportEnchantFull.cs). The client reads fx.json when a high-star attempt starts and fails when it is missing. The blur and gradient shaders are not exported (a black layer is drawn).
//   panel   - exports one panel's art only.
//           - panel passive exports the default passive skills of the skill window's beginner page (name, text, max-level
//             numbers, icon) into assets/skill/passive/. Rerun `panel passive` and `panel skill` after DefaultPassiveSkills
//             changed (the client fails on a mismatch). Rerun `panel passive` after the Monster Park Potion change (new green
//             potion icon assets/skill/passive/item2023126.png). Rerun it after the Familiar row was added too (the Snail Familiar card
//             icon assets/skill/passive/item2870000.png; the row's numbers are MushTown.Shared/Stats/FamiliarBonus.cs).
//           - panel skill also exports the macro list window and the five macro_*.png icons: rerun it after the macro change.
//           - panel map refreshes the NPC and monster index in ui/mapui.json from maps/*.json. Rerun after
//             exporting individual maps with changed spawns. A full export includes this step.
//           - panel map also exports the minimap shop NPC triangle icons mini_dot_shop.png and npclist_shop.png: rerun it after
//             the minimap shop icon change.
//           - panel petteleport exports the pet's teleport effect, Effect/PetEff.img/Basic/Teleport's five frames
//             (assets/effect/petteleport.json and assets/effect/petteleport/0..4.png; see ExportPetTeleport.cs). Rerun it after
//             pulling the pet teleport change; the client reads them when a pet teleports.
//           - panel petset exports the three pet sets' Buff bar art (T-20261216115107): each set's name (Etc SetItemInfo.img/<id>/setItemName) and
//             its three hidden set skills' 32x32 icons from Skill 800006.img (assets/pet/set/<skill id>.png and assets/pet/set/sets.json; see
//             ExportPetSets.cs; it fails when a shop pet is in a set it does not list). Rerun it after pulling that change: the client loads them at start-up and stops without them.
//           - panel arc exports the Arcane Equipment window (UI/UIArcaneForce.img/ArcEquip): the frame, the star field, the two
//             content bands and the cap, the symbol card and its MAX Lv plate, the exp bar's track and gold fill, the ENHANCE
//             button's four states, the ARC / main stat labels, the "+", the two digit sets and the upgrade show's 12 frames
//             (see ExportArcUi.cs). Rerun it after any of those arts changes; the window's numbers are in layouts/arc.json.
//           - panel hyper exports the Hyper Stats window (UI/UICharacterInfo.img/local/detailStat/HyperStat): the 212x479 frame,
//             a row's plus button and the reset button in four states, the 212x230 level up popup with its Level Up (194x36) and
//             plus / minus / MAX buttons, the popup's close X, and the 17 terms' names, descriptions and next-level sentences from
//             String.wz/Skill.img (ui/hyper_desc.json; see ExportHyperUi.cs). Its way in, the stat window's hyper button, rides with `panel stat`.
//           - panel ability exports the Inner Ability page (UI/UICharacterInfo.img/local/detailStat/ability, T-20261210094713): the
//             246x191 frame, the four grade title bars, the four grade line bars, the Reset button in three states and the close X
//             in three (ui/ability_*.png, 15 files), and the reroll window (UI/UIWindow4.img/AbilitySetting, T-20261210094714): the 248x408 frame,
//             the grade title bars and lock layer, the grade line bars, the line lock / unlock overlays and the Use button in four states, the close X
//             in three (ui/abset_*.png, 25 files; see ExportAbilityUi.cs). The eight grade title bars (ability_title_*, abset_grade_*) are not the raw WZ pixels: the bookmark icon is moved down 1 row so it is centered on the words
//             (T-20261210111041; rerun `panel ability` after pulling that ticket). Its way in, the stat window's Ability button
//             (ui/ability_btn_n/_h/_p.png), rides with `panel stat`. After pulling the ticket run `panel ability` and `panel stat`
//             (or `export`); the Inner Ability page and the stat window's Ability button fail when one of them is missing.
//   export (or `panel equip`) - the equipment window's totem window (UIEquip.img/Equip/EquipTab/totemEquip, T-20261208121122): assets/ui/equip_totem.png
//           (the 198x127 canvas) and assets/ui/equip_slot_totem1/2/3.png (the part names of the three cells); the Equipment page fails when one is missing.
//   export (or `panel equip`) - the equipment window's buttons with three states (T-20261211092222): assets/ui/equip_totem_btn_n/_h/_p.png (UIEquip.img/Equip/EquipTab/button:totem, the art says VALUABLE; it opens the totem window),
//           equip_deco_n/_h/_p.png (button:DecoUI), deco_equip_n/_h/_p.png (Deco/CoordiTab/button:EquipUI) and equip_close_n/_h/_p.png (Equip/main/button:close, the Deco page uses it too). The old single files
//           equip_deco.png, deco_equip.png and equip_close.png are no longer read: rerun `panel equip` (the Equipment page fails when a new file is missing).
//   export (or `panel equip`) - the equipment window's buttons that have no job (T-20261211110132): assets/ui/equip_btn_<name>_n/_h/_p.png for 15 buttons of UIEquip.img: Equip/EquipTab/button:titleSkin (titleSkin), button:preset1/2/3 (preset1..3),
//           button:presetApplication (presetApply); Equip/PetTab/button:Exception (petPouch), HpUP (hpUp), HpDown (hpDown), MpUP (mpUp), MpDown (mpDown), PetCureOpen (petCure); Deco/CoordiTab/button:CoordiPreset (coordiPreset),
//           BeautyRoom (beautySalon), EffectSetting (effectSetting); Deco/AndroidTab/button:Shop (androidShop); and equip_btn_preset1/2/3_c.png (the checked art, not drawn yet). The Arcane Equipment window's X reuses
//           equip_close_n/_h/_p.png, so after pulling this change rerun `panel equip` (not only `panel arc`): the equipment window and the Arcane window fail when a file is missing.
//   export - the three Red Beryl totems (Character.wz/Totem/01202326, 01202327, 01202328; names from String/Eqp.img/Eqp/Accessory, not a Totem shelf): assets/item/<id>.json
//           and .png, with the new incARC (Arc) and incAUT (Aut) fields; the new character's kit and the totem boxes need them. Rerun `export` (items only: the other item jsons do not change).
//   export - the Red Beryl Totem Set (Etc.wz SetItemInfo.img/1116, T-20261208121126): assets/set/1116.json (three parts, one per totem, and the one 3 piece tier of incPAD 15 + incMAD 15),
//           and the three totem jsons now carry SetId 1116. Rerun `export` (the client refuses a totem that names set 1116 with no set/1116.json). assets/set/448.json and the other item jsons do not change.
//   export (or `panel equip`) - the equipment window's SYMBOL button (UIEquip.img/Equip/EquipTab/button:symbol, T-20261114000522):
//           assets/ui/equip_symbol_n/_h/_p.png. The button opens the Arcane Equipment window and is never disabled; the
//           equipment page fails when one of the three is missing.
//   export (or `panel equip`) - the Pet page's empty-slot labels (T-20261213165804): assets/ui/equip_petlabel_pet.png
//           (PET), equip_petlabel_acc.png (PET ACC), equip_petlabel_skill.png (PET SKILL) from
//           UIEquip.img/Equip/PetTab/SlotName/{Pet1,114,Skill1_1} (42x42; the 14 nodes share these three pictures). The
//           HP/MP boxes have no label. Rerun `panel equip`; the Pet page fails when one is missing.
//   export (or `panel equip`) - the Pet page's two skill icons (T-20261213165804): assets/ui/equip_petskill_autohp.png
//           and equip_petskill_longrange.png from Item/Cash/0519.img/{05190001,05190002}/info/icon (32x32, drawn at
//           +5,+5 in the two PET SKILL cells). Rerun `panel equip`; the Pet page fails when one is missing.
//   export / panel boss / sound - the Boss UI (T-20261218142302, T-20261218233933): the UIBoss art (the Move page's boss
//             illustrations, row buttons, tab pair, Auto matching, Help and DAILY/WEEKLY box) and the boss table
//             (assets/bossparty.json: families, difficulties, and the Move page's order, quest lines, required items and
//             counts) come from `panel boss`, the boss entry maps and their return maps (lists/maps.json) from
//             `export`, and their bgm from `sound`. Rerun all three after pulling it.
//   cpap - rerun for the heal clock, alarm timer and animated seal gate (2208011).
//   panel boss - rerun for the Papulatus entry portrait (assets/ui/bossenter_mob_22.png).
//   panel boss - the Boss Entry window (UIBossEnter.img/main, T-20261220103747): assets/ui/bossenter_bg.png, the
//             five difficulty buttons in four states (bossenter_diff_<0..4>_{n,h,d,c}.png), the entry, close,
//             help and practice buttons in four states, and Zakum's illustration (bossenter_mob_1.png).
//             Rerun `panel boss`; the Boss Entry window fails to draw when one is missing.
//   panel boss - the MobGage boss HP bar (UIWindow2.img/MobGage + DeathCountInfo, T-20261220213444):
//             assets/ui/mobgage/*.png (frame, bar ends/middle, 22 colour strips, pink digits, border caps,
//             GageEffect frames, count plates) and assets/ui/deathcount/*.png. The mob Gage/hpTag fields
//             (MobData.Gage, HpTagColor, HpTagBgcolor, GageIcon) come from `zakum`/`export` mob exports.
//             Rerun `panel boss` for the art and `zakum` (or `export`) for the mob jsons.
//   panel boss - the boss room's timer box (Map.wz Obj/etc.img/timer2, T-20261221183116): assets/ui/bosstimer/
//             backgrnd.png and number_0..9.png. Rerun `panel boss` (or `export`); the game fails to start without them.
//   panel boss - the prompt frame (UIWindow.img/FloatNotice/0, T-20261222220534): assets/ui/floatnotice/0..2.png. Rerun `panel boss` (or `export`); the game fails to start without them.
//   export / panel death - the boss room's revive popup (UIWindow2.img/Revive, T-20261220213450): assets/ui/revive_{top,bottom,exist,
//            banish,ok_n,ok_h,ok_p}.png. Rerun `panel death` (or `export`); the game fails to start without them.
//   export - map Life now holds three spawn points per normal WZ life, 100 px apart on the same platform
//            (T-20261219161434); a narrow platform shortens the gap and a platform too narrow keeps the
//            original point and logs it per point; the export does not fail.
//            the wild boss is removed; map json no longer has InstantRespawn; normal mobs respawn after 2 s, bosses after 5 min.
//            Rerun `export` after pulling it.
string cmd = args.Length > 0 ? args[0] : "smoke";

switch (cmd)
{
    case "smoke":
        Smoke.Run(Arg(1, ExporterPaths.DataDir));
        return;

    case "export":
        Export.Run(Arg(1, ExporterPaths.DataDir), Arg(2, ExporterPaths.OutDir));
        return;

    case "sound":
        Environment.ExitCode = Export.ExportSounds(WzRoot.LoadBase(ExporterPaths.DataDir), Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "vcore":
        Environment.ExitCode = Export.RunVCore(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "symbols":
        Environment.ExitCode = Export.RunSymbols(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "medals":
        Environment.ExitCode = Export.RunMedals(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "petart":
        Environment.ExitCode = Export.RunPetArt(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "dump":
        if (!TryOptionalInt(2, 3, "depth", out int dumpDepth)) return;
        Environment.ExitCode = Dump.Run(WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), Arg(1, ""), dumpDepth) ? 0 : 1;
        return;

    case "catdump":
        if (args.Length < 3)
        {
            Console.WriteLine("usage: catdump <Category> <path> [depth]");
            Environment.ExitCode = 1;
            return;
        }
        if (!TryOptionalInt(3, 3, "depth", out int catDepth)) return;
        Environment.ExitCode = Dump.Run(WzRoot.LoadCategory(ExporterPaths.DataDir, args[1]), args[2], catDepth) ? 0 : 1;
        return;

    case "find":
        if (args.Length < 2)
        {
            Console.WriteLine("usage: find <name> [category] [partial]");
            Environment.ExitCode = 1;
            return;
        }
        // the category is optional: without it the whole Base tree is searched
        var findRoot = args.Length > 2
            ? WzRoot.LoadFindCategory(ExporterPaths.DataDir, args[2])
            : WzRoot.LoadBase(ExporterPaths.DataDir);
        Environment.ExitCode = Dump.Find(findRoot, args[1], args.Length > 3 && args[3] == "partial") ? 0 : 1;
        return;

    case "cat":
        if (args.Length < 3)
        {
            Console.WriteLine("usage: cat <Category> <path>");
            Environment.ExitCode = 1;
            return;
        }
        Environment.ExitCode = Dump.Cat(WzRoot.LoadCategory(ExporterPaths.DataDir, args[1]), args[2]) ? 0 : 1;
        return;

    case "raw":
        if (args.Length < 4)
        {
            Console.WriteLine("usage: raw <Category> <path> <out>");
            Environment.ExitCode = 1;
            return;
        }
        Environment.ExitCode = Dump.Raw(WzRoot.LoadCategory(ExporterPaths.DataDir, args[1]), args[2], args[3]) ? 0 : 1;
        return;

    case "spine":
        if (args.Length < 2)
        {
            Console.WriteLine("usage: spine <skel-file> [bone]");
            Environment.ExitCode = 1;
            return;
        }
        if (!TryOptionalInt(2, -1, "bone", out int bone)) return;
        Environment.ExitCode = Dump.Spine(args[1], bone) ? 0 : 1;
        return;

    case "spinebake":
        Environment.ExitCode = SpineBake.Run(args.Length > 1 ? args[1] : "all") ? 0 : 1;
        return;

    case "spineboss":
        Environment.ExitCode = Export.RunBossSpine(args.Length > 1 ? args[1] : "8800102", Arg(2, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "cra":
        Environment.ExitCode = Export.RunCra(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "cygnus":
        Environment.ExitCode = Export.RunCygnus(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "pno":
        Environment.ExitCode = Export.RunPrincessNo(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "cpb":
        Environment.ExitCode = Export.RunChaosPinkBean(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "cpap":
        Environment.ExitCode = Export.RunChaosPapulatus(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "medaltags":
        Environment.ExitCode = Export.RunMedalTags(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "medalui":
        Environment.ExitCode = Export.RunMedalUi(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "chairs":
        Environment.ExitCode = Export.RunChairs(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "usereffect":
        Environment.ExitCode = Export.RunUserEffects(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "gollux":
        Environment.ExitCode = Export.RunGollux(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "vanishing":
        Environment.ExitCode = Export.RunVanishingBranch(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "arcane":
        Environment.ExitCode = Export.RunArcaneRiver(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "zakum":
        Environment.ExitCode = Export.RunZakum(Arg(1, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "uipng":
        if (args.Length == 3)
        {
            Environment.ExitCode = UiPng.Run(args[1], args[2]) ? 0 : 1;
            return;
        }
        if (args.Length == 4)
        {
            Environment.ExitCode = UiPng.Run(args[1], args[2], args[3]) ? 0 : 1;
            return;
        }
        Console.WriteLine("usage: uipng <node-path> <out.png> | uipng <Category> <node-path> <out.png>");
        Environment.ExitCode = 1;
        return;

    case "panel":
        if (args.Length < 2)
        {
            Console.WriteLine("usage: panel <inventory|equip|hyper|ability|stat|skill|passive|quest|map|keys|menu|quickmenu|chat|shop|buff|guide|party|cashshop|death|damageskin|loading|vmatrix|arc|petteleport|petset|boss> [OutDir]");
            Environment.ExitCode = 1;
            return;
        }
        Environment.ExitCode = Export.RunPanel(args[1], Arg(2, ExporterPaths.OutDir)) ? 0 : 1;
        return;

    case "questscan":
        if (args.Length < 2)
        {
            Console.WriteLine("usage: questscan <npcid> [<npcid>...]");
            Environment.ExitCode = 1;
            return;
        }
        Environment.ExitCode = QuestScan.Run(WzRoot.LoadBase(ExporterPaths.DataDir), args[1..]) ? 0 : 1;
        return;

    case "pick":
        if (args.Length >= 4 && args[1] == "item")
        {
            Environment.ExitCode = Pick.Items(args[2], args[3]) ? 0 : 1;
            return;
        }
        if (args.Length >= 4 && args[1] == "hair")
        {
            Environment.ExitCode = Pick.Hair(args[2], args[3]) ? 0 : 1;
            return;
        }
        Console.WriteLine("usage: pick item <folder> <prefix> | pick hair <out.png> <id,id,...>");
        Environment.ExitCode = 1;
        return;

    default:
        Console.WriteLine($"unknown command: {cmd}");
        Console.WriteLine("usage: smoke [DataDir] | dump <path> [depth] | catdump <Category> <path> [depth] | find <name> | cat <Category> <path> | raw <Category> <path> <out> | spine <skel-file> [bone] | spinebake [id|all] | spineboss [id|all|scan] [OutDir] | uipng [Category] <node-path> <out.png> | export [DataDir] [OutDir] | sound [OutDir] | petart [OutDir] | questscan <npcid> [<npcid>...] | pick item <folder> <prefix> | pick hair <out.png> <id,id,...>");
        Environment.ExitCode = 1;
        return;
}

string Arg(int i, string fallback) => args.Length > i ? args[i] : fallback;

// An unparsable optional number is a bad argument, not something to silently ignore.
bool TryOptionalInt(int i, int fallback, string label, out int v)
{
    v = fallback;
    if (args.Length <= i) return true;
    if (int.TryParse(args[i], out v)) return true;
    Console.WriteLine($"bad {label}: {args[i]}");
    Environment.ExitCode = 1;
    return false;
}
