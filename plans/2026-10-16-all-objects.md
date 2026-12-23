# All-objects design — plan (grilled 2026-10-16)

Status: L1 committed, playtests pending (one-by-one, autonomous
review-loop per slice, user decides ties). (Overnight run:
each slice ends with autonomous review-loop; user reviews in the
morning). UI input migration (W1-W5) is done and committed.
- S4 pooled numbers + fx (done): damage numbers, hit sparks,
  cast effects, and buff loops ride two Stack freelists
  (Take/Drop; live lists keep insertion order). Cast pipeline
  stays Client-side (net/judge/fx-bound; SkillCost/SkillDamage
  already Shared). No new tests (Client-side; fight/buff shots
  cover spawns). Gates 0/0 + 226/226, 20/20 shots match HEAD.
- S3 fighter clocks (done): Fighter (attack lock, cooldowns,
  buffs, orbs, regen timer) moved to Shared, held directly like
  SkillCost; Client calls Tick at frame-top (the exact old spot),
  drains ExpiredBuffs/RegenDue right after. Riding the world
  step would shift every gate one phase (S2 lesson), so Update
  stays a no-op. Cast pipeline + numbers/fx pooling stay for S4.
  5 headless tests. Gates 0/0 + 226/226, 20/20 shots match
  HEAD. Playtest pending.
- S2 world + mover (done): Component.Update + TreeUpdate walker
  (Shared, headless) + RemoveChild; PlayerMover (walk, jump,
  ladder, portal) moved from the Client verbatim; Client builds
  a PlayerInput snapshot, steps the world, drains JumpSfx/Travel/
  FellOut. Skills poke mover state pre-step (same order).
  9 headless tests (walk/wall/jump/portal/ladder/drop/lock/void/
  despawn). Gates 0/0 + 221/221, 20/20 shots match HEAD.
  Playtest pending (feet must feel identical; known seam cost:
  portal travel while holding Alt now arrives standing, not
  jumping; one stale pose frame after travel/respawn;
  swing/skill trigger frames no longer slide ~2px (lock now
  zeroes dir same-frame)).
- S1 core move (done): Component{Owner} + GameObject{structure}
  moved to Shared (Tree.cs, no Draw); Client gains IDrawable +
  TreeDraw walker; Scene/UiGfx/Rect/Button stay Client (input +
  draw are UI-only). QuestState/QuestLog/SkillCost/SkillDamage
  gain the base. Button.Draw goes virtual (Slot inherits it).
  Pure move: gates 0/0 + 212/212, 20/20 shots match HEAD. No
  Update pass yet (first user lands in S2). Playtest pending.
- U6 panel art 2 (done): quest/settings/shop/talk panels in-tree.
  New visuals: Fill (plain body), FlatButton (hover-aware, reads
  the legacy _hoverId: sibling scenes keep stale hover when a
  front panel wins, so gfx.HoverButton would lie), StepBox,
  ShopRow, LiveTint (live text + live ink), QuestDetail (+
  QuestLive snapshot; wrap cache extracted to QuestDetailLines),
  TalkBody. Shot staging runs after the scene build, so
  LoadContent re-syncs panel scenes after SetupShotMobs (shots
  skip Update; quest rows/shop/talk baked pre-staging state).
  6 code draws deleted. No new unit tests (shots are the proof).
  Gates 0/0 + 212/212. 20/20 shots match HEAD (settings screen
  added to the batch). Review R1: 0 P0/P1, 2 P2 fixed (quest-row
  guard back to legacy-exact `c!`, shop dys as `16 + n`). No R2
  (literal-level). Playtest pending.
- U5 panel art 1 (done): inv/stat/skill panels in-tree. New
  visuals: TitleBar (shared with U6), StatRow, RightLabel, SkillRow
  (+ SkillLive snapshot struct), InvSlot; Picture gains a Texture2D
  overload for the prebuilt navy backings. Panel scenes now build
  at load too (SyncPanelScenes at the end of BuildGameScene:
  shots skip Update, so the panels drew empty there; first Update
  no-ops). 8 code draws deleted. No new unit tests (all new code
  needs textures; shots are the proof). Gates 0/0 + 212/212.
  19/19 shots match HEAD (stat screen added to the batch).
  Review R1 (subagent; first reviewer stalled and was replaced,
  retry answered after a status ping): 0 P0/P1, 2 P2 (dead alias
  in SkillRow fixed; OwnBuild 3x accepted as trivial). No logic
  change from the fix, so no R2. Playtest pending.
- U4 menu art 2 (done): job, setup, log panel, cursor. New
  visuals: ImgButton, Border (2px; static reused by WhitePanel +
  UiBox — the U3 twin is dead, DrawBoxBorder deleted), UiBox,
  Text, LogPanel (bare root drawn by DrawLogOverlay in menu +
  game; plaque clicks + panel swallow stay code). Cursor brain
  extracted to Shared/CursorAnim (Select + Tick; OS hands stay;
  no fake object — the tree has no Update pass). 8 code draws
  deleted; DrawMenu is tree-only now. 9 new CursorTests (212
  total). Review R1 clean (0 P0/P1; 3 P2, 2 fixed + 1 keep).
  Gates 0/0 + 212/212. 17/17 shots match HEAD. Playtest pending
  (job pick border, setup typing, log panel in menu + game).
- U3 menu art 1 (done): saves, server, chars in-tree. New visuals:
  Sign, ServerRow, CancelRow, CenterText, PagerCell, Round, Dim,
  WhitePanel, Invoke (doll bridge); Picture gains Tint +
  HoverAlpha/PressAlpha; MenuAlpha holds the one 0.9/0.6 spelling;
  GameWidth/Height go internal for components. 12 code draws
  deleted (BtnAlpha stays: the log plaque still draws raw). No new
  unit tests (all new code needs textures; shots are the proof).
  Review R1: 0 P0, 3 P1 + 3 P2 fixed (shared alpha, internal
  consts, orphan comments, stretch note), 1 P2 rejected (empty
  bake = U2 precedent), 1 P2 to playtest (covered buttons no
  longer light under the delete modal: matches input). Gates 0/0
  + 203/203. 17/17 shots match HEAD. Playtest pending.
- U2 HUD art (done): plate, HP/MP, quickslot, tracker, boss bar,
  minimap in-tree. New visuals: Picture, LiveLabel, PlateLevel,
  BarNumber, Tracker, BossBar, Minimap; Label gains Tint (quickslot
  gray); GameObject gains NoHit (art skips hit tests, subtrees
  included). 7 code draws deleted. No new unit tests (all new code
  needs textures; shots are the proof). Review R1 clean (0 P0/P1;
  2 P2 fixed). Gates 0/0 + 203/203. 10/10 shots match HEAD.
  Playtest pending.
- U1 art core (done): Bar visual (back + partial fill + cover,
  SceneMath.BarWidth int math, no clamp/guards: corrupt saves break
  like legacy) + EXP bar and menu/char buttons in-tree (Image art
  children; DrawExpBar/DrawHudButton deleted). Scene draws first
  (HP background hangs 3px over the EXP strip; all overlaps
  measured safe). Review R1 clean (0 P0/P1; 2 P2 comments fixed;
  reviewer mis-measured cover vs background, shots ruled). Gates
  0/0 + 203/203. 10/10 shots match HEAD. Playtest pending.
- C1 carry (done): take-1 CarryHand in Shared, double-click drink,
  wear/swap through hands, Esc-first, cursor icon + grab, save
  returns the hand. Per-scene funnel deleted (rebuilds would eat
  the item). Review R1 0 P0/P1 + 5 P2 fixed + 1 kept by choice
  (TakeOffEquip stays: tested shared rule), R2 clean. Gates 0/0 +
  202/202. 10/10 shots match HEAD (empty hands). Playtest pending.

## Goal

All game code runs as objects on the object-component core.
No stray systems. Defs stay data.

## Core split (Q2, agreed)

- Defs are JSON data rows. One row per kind. Dumb numbers and text.
  `ItemDef`, `SkillDef`, `QuestDef`, `DropTable`, layouts.
- Live things are objects. Each holds a def id and reads the row live.
- 10k rows of data is fine. 10k live objects is not.
- Live objects always read def rows live, never copy at spawn (Q12).
  Hot reload applies at once. Cost is one dict lookup per use.

## Authority (Q1, agreed)

- Server always wins. Client shows movement at once, then takes
  server fixes.
- Only the server rolls game numbers. Rolls ride with server events
  (hit, drop, crit). Client never rolls game numbers.
- Client may roll looks only (spark spread, drift).

## Server logic (Q4, agreed)

- All number-changing logic runs on the server: skill cost,
  damage, drops, quest kill counts, rewards.
- Client runs the same code to show at once, then takes fixes.
- Talk text stays client-only. Accept and turn-in call the server.
- Rule: if a number changes, the server ran it.

## Quest (agreed)

- `QuestDef` data: name, text, need items, kill needs, level gates,
  pre quests.
- `QuestLog` global object, lives in menu and game scenes.
- One `QuestState` component per quest taken. Holds kill counts,
  done flag.
- `Reward` component: exp, mesos, items (Q5: three fields only now;
  fame and skill points come with their systems). VERDICT (S10):
  DROPPED — Reward stays def fields + TurnIn act (no quest needs
  custom payout logic a row cannot hold; a component would be a
  shell).
- One `TurnIn` act runs all rewards.

## Skill (agreed)

- `SkillDef` data: name, max level, art keys.
- Player holds `SkillBar` (ids, levels, cooldowns). VERDICT:
  DROPPED — levels live on the save (SkillLv), cooldowns in
  Fighter; a SkillBar object would duplicate both.
- Shared components per cast, all read the def row:
  - `Cost`: HP, MP. DONE (SkillCost, S1 probe).
  - `Hitbox`: circles only (user ruled). Many circles per skill
    build other shapes. VERDICT: DEFERRED to flying skills (none
    in v1; melee reach is hardcoded numbers).
  - `Damage`: multiplier, hit count. DONE (SkillDamage, S1 probe).
  - `BuffFx`: stat, amount, time (buffs only). VERDICT: DROPPED —
    buff clocks live in Fighter, buff loops ride the S4 fx pool.
- Paths (Q6, user ruled): fixed paths are point lists in data;
  logic paths (homing, meso-blast style) are mover code that reads
  live targets each tick. Data only names the mover plus numbers
  (speed, turn rate, blast range). VERDICT: DEFERRED with Hitbox
  (no flying skills in v1).

## Drop (agreed)

- `DropTable` data: chances, item list, meso range.
- Each mob object holds a `DropTable` component with a table id.
  VERDICT (S9): CORRECTED — tables live in MobWorld keyed by
  MobId (bodies re-plant per spawn; a per-mob field would copy
  the table per body); DropTable holds the def row, not an id
  (no table registry exists).
- One `Loot` act for all mobs and bosses (Q10). Reads the table,
  rolls once, spawns drops. Boss tables are bigger rows.
  Quest scripted drops go through the same act with bonus lines.
  VERDICT (L1): BUILT NARROW — DropKill is the Loot act (table
  rolls once, BonusDrops hook appends, world places all); killer
  id threads Strike/SkillStrike->Bury->DropKill (0 = local).
  Callback, not registry: no writers exist yet, and the test
  pins the (mob, attacker) contract.

## Layout (Q3, agreed)

- Layout JSON nodes map to `GameObject` + `Rect` + children.
  VERDICT: CORRECTED — Layout JSON carries positions only; sizes
  stay in code (one spelling per visual, no second source).
- Hot reload first: edit JSON, press a key, trees rebuild. No restart.
  VERDICT: BEAT SPEC — auto FileSystemWatcher reload, no key press.
- In-game editor only if hot reload proves too slow. Not planned.

## Global objects (Q7, agreed)

- `SceneManager` holds the screen scene plus one globals scene that
  never drops: audio, quest log, save store, net client, clock.
  VERDICT: DROPPED — audio/questlog/save/net/clock stay held
  directly (exactly one owner each; a globals scene adds lookup
  without a user). SceneManager stays screen-only.
- Plain `GameObject`s, no singletons. Tests build one global alone.
- Matches Unity: one scene, many root objects; globals match
  `DontDestroyOnLoad` managers.

## Factories (Q8, Q9, agreed)

- One small factory per kind: `MobFactory`, `DropFactory`,
  `FxFactory`. No god factory. VERDICT: DROPPED — one builder
  each (mob spawn, art creation, fx Take); a factory per single
  case is ceremony. QuestStateFactory stays (custom per-quest
  states are the known extension point; its registry has no
  production users yet, one test pins it).
- Each holds its own id-to-builder map. Builders register at boot.
- Constructors stay dumb (store parts, set fields). Setup logic
  lives in the factory act, so pool reuse can run it.
- Unknown id fails loud with the id in the log. KEPT ad hoc
  (QuestLog.State and MobWorld throw with the id).

## Pooling (Q11, agreed)

- Pool high-churn small things only: damage numbers, hit sparks,
  cast effects, flying projectiles. VERDICT (S4): projectiles
  DROPPED — no flying skill exists in v1, nothing to pool.
- No pool for mobs, drops, quests, skills. Rare spawns with state;
  pooling them buys reset bugs.

## Services that stay services

- Shared: GameData, QuestData, SkillData, Shop, Progression, Saves,
  Net, SoundKey, SceneMath, layout shapes, drop/manifest/discovery.
- Server: GameServer, NetClient, Damage math. MobWorld gets rebuilt
  on shared components in the sim phase (only service that changes
  shape).
- Client: Audio player, UiText cache, RollLog, content loaders,
  Exporter tool.

## Headless shots (user demand, before next slice)

- Shot mode hides the game window through the OS. Game still draws
  in memory. Shots stay the same. No window flash.

## Order (Q13, agreed)

Probe, carry, art, sim.

## Sprints (1 sprint = ~10h, gates + shots + review + live check each)

- P1 probe: one quest end to end (def, state, reward, turn-in) plus
  one skill end to end (cost, hitbox, damage). Tests data split,
  factory, server-wins, live reads. 1 sprint. DONE, waiting for
  review + user acceptance. QuestLog static becomes a QuestLog
  object (defs + states + acts); QuestState per taken quest via
  QuestStateFactory (default builder + per-id registry); TurnIn
  pays mesos/items and returns EXP (caller routes through GainExp);
  SkillCost/SkillDamage read defs live (math stays in Progression);
  Sync at StartGame rebuilds states from the save. Gates 0/0 +
  188/188 (6 new tests); 9 shots pixel-identical vs HEAD. Headless
  shots land in this slice (hide loop from ctor, proven 0 visible
  samples). Honest notes: quest server protocol deferred to S9-S10
  (no protocol exists); flying circle hitbox deferred to S3-S4 (no
  flying skills exist); new logic classes do not derive Component
  yet (core still Client-side, S1 moves it to Shared). Review-loop
  R1 clean (0 P0/P1; 2 P2 fixed: dead try/catch in hide loop cut,
  GetCurrentProcess().Id swapped for Environment.ProcessId, unused
  using dropped). User delegated both fixes. Gates 0/0 + 188/188.
- C1 carry acts: pick, drop, swap, wear through hands, Esc cancels.
  Behavior change: new shots plus live check. 1 sprint.
- U1 art core: slice-image and bar visuals, buttons get art
  children, one pilot screen. 1 sprint. Pilot = EXP bar + menu/char
  buttons (the only bar + the only in-tree buttons; plate/HP go to
  U2 with their live digits).
- U2 HUD art: plate, HP/MP, quickslot, tracker, boss bar,
  minimap. 1 sprint.
- U3 menu art 1: saves, server, chars. 1 sprint.
- U4 menu art 2: job, setup, log plaque and panel, cursor. 1 sprint.
  Must kill the WhitePanel/DrawBoxBorder twin (U3 review P1-3):
  delete DrawBoxBorder or make WhitePanel reuse it. Components:
  ImgButton (art + white-40 hover), Border (static color, job
  cell gold), UiBox (live border + text + hint), Text (big static),
  LogPanel (dark fill + baked block on a bare root drawn by
  DrawLogOverlay in menu + game); setup preview rides the Invoke
  bridge (2nd user); job:cell rebuilds the scene on pick (pager
  precedent) so the gold border is build-time. Plaque click order
  ("runs before the switch") and panel swallow stay code.
  Playtest: modal-covered buttons no longer light (U3 P2-5).
- U5 panel art 1: bag, stats, skill. 1 sprint.
- U6 panel art 2: quest, settings, shop, talk. 1 sprint.
- S1-S2 sim core: logic components in Shared, world object,
  spawn/despawn, player mover (walk, jump, ladder, portal). 2 sprints.
  Moves the headless core (GameObject/Component/Scene) to Shared;
  QuestLog/QuestState/SkillCost/SkillDamage gain the base for free.
  RULING (user, 2026-10-16): option A — copy Unity's layering
  (core = structure + Update, input + rendering are modules on
  top). Scene.cs couples to Client-only types (Button/Rect/Point,
  UiGfx), so Scene stays Client; only the structure moves. The
  plan letter is corrected, the intent kept.
- S3-S4 fight: swing, skills, buffs, cooldowns, regen, pooled
  numbers and fx. 2 sprints. CORRECTION (S4): the flying circle
  hitbox stays deferred — no flying skill exists in v1 (all 12
  actives are instant rings; SkillData has no projectile
  columns), so building it here would be code with no user.
- S5 mobs, AI to one Shared Mob component (done): Live state +
  Walk/Fall/TryTouch moved from MobWorld, member names kept (only
  Mob->MobId, class-name rule), Tick keeps its shape (Step + touch
  loop + Hurt build in Server, records stay Server-side). Held
  directly and stepped manually (Tick carries players, Update
  cannot). Graves/judge/drops stay: not AI. Gates 0/0 + 226/226,
  21/21 shots match HEAD. Review R1 converged, no R2. Playtest
  pending.
- S6 mobs, art to tree + drops and pickup (done): MobView/DropView
  become MobArt/DropArt components on _world children (uid dicts
  kept, same field names); spawn pairs Add+AddChild, removals pair
  RemoveChild+dict-remove (ClearMobs/ClearDrops for the 4 clear
  sites). No Update overrides: the anim tick stays at its exact
  Update spot (casts-before/drains-after), draw stays in the
  y-sorted list (the tree does not y-sort; S8 verdict: the list
  stays, moving it buys nothing and risks pixels). Z pickup
  and the server judge untouched (tables are S9-S10). Gates 0/0
  + 226/226, 22/22 shots match HEAD. Review R1 converged, no R2.
  Playtest pending.
- S7 peers + live-game plates to tree (done): RemoteEvents become
  PeerArt on _world children (spawn-or-update ApplyRemote,
  RemovePeer/ClearPeers pair the dict with RemoveChild); plates are
  sibling PlateArt (peers fill on Name events + spawn-pull, the
  the character's syncs per frame + once after shot staging). Draw stays in
  the y-sorted list. SCOPE CUT: NPCs + talk clicks move to S8 —
  Quest.cs:80 rules static NPCs read MapData direct (no view copy),
  their tree home is the S8 map object, and click-through-tree
  needs S8's camera. Gates 0/0 + 226/226, 22/22 shots match HEAD.
  Review R1 converged, no R2. Playtest pending.
- S8 camera + map furniture as objects (done): CameraComp on a
  _world child (spring + rounded X/Y, Snap/Follow, manual tick at
  its exact spot, ~20 uses rewired incl. 11 draw reads); portals
  become PortalComp (anim + delays in the comp, parallel lists
  deleted); NPCs become NpcArt refs under a per-load map object
  (draw/click/presence/shot-pose rewired, validation still reads
  _map direct). SCOPE CUT: static backs/tiles/objs stay
  MapData-direct (extends the no-view-copy rule: zero behavior to
  house, shells would be over-design). Y-SORT VERDICT: the
  y-sorted draw list stays; the tree never y-sorts (audit fix:
  S6 promised S8 owns it, S8 finds the move buys nothing and
  risks pixels). Gates 0/0 + 226/226, 22/22 shots match HEAD.
  Review R1 converged, no R2. Playtest pending.
- S9 drop tables to components (done): Shared DropTable over the
  def row (Roll pays meso + items with slot offsets; placement
  stays server-side), MobWorld holds tables and places payouts.
  Quest/skill verified already live (S1 probe: QuestState/
  SkillCost/SkillDamage, UI reads states, QuestKills never read
  direct) — no stragglers, no churn. 4 direct Roll tests. Gates
  0/0 + 230/230, 22/22 shots match HEAD. Review R1 converged
  (1-ulp float assoc accepted), no R2. Playtest pending.
- S10 quest server protocol (done): QuestSync/Accept/Complete/
  Ok/Kill messages; server holds one QuestLog + chara copy per
  client (Sync on connect + level-up), judges intents and kill
  bumps, client applies confirms and sets pushed counters. Reward
  stays def fields + TurnIn act (client pays on QuestOk). Joiner
  customs the host lacks go unanswered (logged, dialog stays for
  Bye). Quest drains before mob hits; re-syncs merge, never clobber
  (R1 P0: level-up Sync wiped the just-pushed counter). 8 protocol
  tests. Gates 0/0 + 238/238, 22/22 shots match HEAD. Review R1
  (1 P0 + 1 P1 + 1 P1-test fixed) + R2 clean. Playtest pending.
  LAN trusts the host's quest files now.
- L1 loot act (done): killer id threads to the drop site
  (Strike/SkillStrike gain attacker = 0; server passes the real
  id; solo/shots default to local 0); BonusDrops hook appends
  quest-scripted lines after the table roll (null in v1: no quest
  items yet). 4 Loot tests (placement, swing wire, skill wire,
  default). No registry: the hook's contract is test-pinned
  instead. Gates 0/0 + 242/242, 22/22 shots match HEAD. Review
  R1 (comment placement fixed + skill-path test added), no R2.
  Playtest pending.

Total: about 18 sprints.

## Risks

- U1-U6 stay pixel-same. S-phase can not. New baselines there.
  VERDICT: CLOSED — S-phase stayed pixel-same too (every S
  commit matches HEAD: S1-S4 20/20, S5 21/21, S6-S10 22/22; no
  baselines re-cut; batch grew 20->22 as stat + settings
  screens joined).
- Shot mode must keep every flag alive through the sim phase.
  VERDICT: HELD — all flags alive at S10.

## After S10 (audit 2026-10-17)

- No next phase is scoped. Next step is user playtests, then
  scope from acceptance.
- Playtest tracker (all pending): P1, C1, U1, U2, U3, U4 (modal
  buttons under delete modal), U5, U6, S1, S2 (feet must feel
  identical; portal-Alt arrival stands; one stale pose frame;
  trigger frames no longer slide ~2px), S3, S4, S5, S6, S7, S8,
  S9, S10 (net quests: accept/kill/turn-in + joiner customs
  silence).
- Deferred futures (not promises): flying skills + Hitbox
  circles + paths, fame + SP rewards, ETC bag, Mob/Drop/Fx
  factories, globals scene, JSON sizes in Layout.
