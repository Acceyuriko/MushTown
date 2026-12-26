using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// A boss room as the player entered it: the family, the difficulty and the battle map. In a net game which players are in one room is the server's to know
// (GameServerRooms): every entry is a new room, except for the members called in after their party leader.
internal sealed record BossRoom(int FamilyId, int Difficulty, int MapId);

// The Boss UI's data and the boss field trip: the boss table from assets/bossparty.json, the room
// the player entered, and the saved map the official exit goes back to.
public partial class MushTownGame
{
    internal const int AmonNpc = 2030010; // the battle map's NPC: talking to him opens the talk panel with the Leave row
    internal const int AdobisNpc = 2030008, ZakumLobbyMap = 211042300; // Adobis there opens the Boss Entry window
    internal const int GolluxLobbyMap = 863010000, GolluxHeadMap = 863010600, GolluxRewardMap = 863010700;
    internal const int GolluxGuardianNpc = 9390120, GolluxHeartNpc = 9390126; // lobby NPCs opening Gollux's Boss Entry window

    private BossPartyData _bossParty = new();
    private BossRoom? _bossRoom; // the room of this session (null after a relog: the saved return map still knows the way back)
    private BossEnterWindow _bossEnterWindow = null!; // the lobby window Adobis opens
    private BossWindow _bossWindow = null!; // made in the game constructor; the HUD hands it the wheel
    private MobWorld? _savedGolluxLocal; // preserved local Gollux instance across out00 exit/re-entry when stacks == 0
    private int _golluxBlockedLeftMs;   // remaining ms of current 30m attempt blocking re-entry after leaving with stacks >= 1
    private float _savedGolluxRestMs;   // fractional ms accumulator for ticking _savedGolluxLocal / _golluxBlockedLeftMs

    internal BossPartyData BossParty => _bossParty;
    internal BossRoom? BossRoom => _bossRoom;

    private void LoadBossParty() => _bossParty = LoadJson<BossPartyData>(Path.Combine(_assetsDir, "bossparty.json"));

    // The player stands in a boss area: a boss lobby of the table or an implemented battle map.
    internal bool InBossField => IsBossMap(_mapSession.Id);

    private static bool IsBossBattleMap(int mapId) =>
        ImplementedBoss.Any(b => b.BattleMap == mapId);

    internal static bool IsBossBattleMap(MapInfo info, int mapId) =>
        info.BossMobId > 0 || IsBossBattleMap(mapId);

    internal static int BossLobbyTarget(MapInfo info, int mapId) =>
        info.ReturnMap == mapId && info.ForcedReturn != 0 && info.ForcedReturn != PortalRules.NoTarget
            ? info.ForcedReturn
            : info.ReturnMap;

    private bool IsBossMap(int mapId) =>
        _bossParty.InField(mapId).Any() || IsBossBattleMap(mapId);

    // A family opens when its entry field has the official way out: the return portal the entry map
    // marks. Teams and levels do not decide it. An entry with an NPC exit joins this check when that
    // entry gets its NPC; today only Zakum has a return portal, so only Zakum is open.
    internal bool BossOpen(BossFamily family) =>
        family.Difficulties.Any(d => WorldMapUi.MapFile(d.EnterFieldId).Portals.Any(p => p.Return));

    // The boss difficulties this game has implemented, as (family key, difficulty number, battle map): the Move page
    // lists only these families and difficulties, the detail (Level Requirement, Item Requirement) and
    // the lobby entry use the first one. Today Zakum Chaos (280030000) and Gollux Hard (863010600); add a row here when another difficulty is implemented.
    private static readonly (int Family, int Difficulty, int BattleMap)[] ImplementedBoss =
    {
        (1, 3, 280030000),
        (16, 2, GolluxHeadMap),
    };

    internal static List<BossDifficulty> ImplementedDifficulties(BossFamily family) =>
        family.Difficulties.Where(d => ImplementedBoss.Any(b => b.Family == family.Id && b.Difficulty == d.Difficulty)).ToList();

    internal static BossDifficulty? DefaultDifficulty(BossFamily family) => ImplementedDifficulties(family).FirstOrDefault();

    internal static List<BossFamily> ImplementedFamilies(BossPartyData party) =>
        party.Ordered().Where(f => ImplementedDifficulties(f).Count > 0).ToList();

    internal static int? BattleMap(BossFamily family, BossDifficulty difficulty) =>
        ImplementedBoss.Where(b => b.Family == family.Id && b.Difficulty == difficulty.Difficulty)
            .Select(b => (int?)b.BattleMap).FirstOrDefault();

    // A map change remembers the trip of a boss field: entering one (with none on disk) keeps the
    // map the player came from, so the official exit always has a way back, even when the world
    // map drops the player in. A return map already saved is kept (a relog lands on the boss map
    // with it). Arriving in a lobby or outside a boss field drops the room: every way there
    // (Leave, the return door, the world map, death) goes through here. No save here: the next save
    // (the return door, the character screen) writes it.
    private void RememberBossTrip(int mapId)
    {
        if (IsBossMap(mapId))
        {
            if (!IsBossBattleMap(mapId)) _bossRoom = null; // the lobby sets no room
            if (Chara is { BossReturnMap: 0 } inBoss && !IsBossMap(_mapSession.Id)) inBoss.BossReturnMap = _mapSession.Id;
        }
        else
        {
            _bossRoom = null; // left the field: no stale room id
            if (Chara is { BossReturnMap: > 0 } outBoss) outBoss.BossReturnMap = 0;
        }
    }

    // Enter a boss family's lobby: the entry map of its implemented difficulty. The Move page does not
    // pick a difficulty, so the room is not set here (only entering a battle map sets it). The open check
    // is the window's (it disables the button); the map change remembers where the player came from.
    internal void EnterBossLobby(BossFamily family)
    {
        TravelTo(DefaultDifficulty(family)!.EnterFieldId);
        SaveChara(); // the return map is on disk: leaving works after a relog
    }

    // Enter a boss family's battle map: the map and the room are set here, only now. The lobby keeps the
    // trip's return map, so the room remembers it through the official exit. Entering gives one Eye of
    // Fire of the difficulty into the ETC bag: an existing one is kept and the entry still happens; a full
    // ETC bag with none refuses the entry, stays put and says the bag is full in the chat.
    internal bool EnterBossRoom(BossFamily family, BossDifficulty difficulty)
    {
        var chara = Chara!;
        int? grant = null;
        if (difficulty.ReqItem is { } req && Inventory.Count(chara, "etc", req.ItemId) == 0)
        {
            if (!Inventory.CanAdd(chara, "etc", req.ItemId, 1))
            {
                LogEvent(BagFullText);
                return false;
            }
            grant = req.ItemId;
        }
        int mapId = BattleMap(family, difficulty)!.Value;
        if (mapId == GolluxHeadMap && _golluxBlockedLeftMs > 0 && _savedGolluxLocal == null && _network.Client?.Connected != true)
        {
            LogEvent(GolluxData.ReentryBlockedText);
            return false;
        }
        _bossRoom = new BossRoom(family.Id, difficulty.Difficulty, mapId);
        TravelTo(mapId);
        if (mapId == GolluxHeadMap && _savedGolluxLocal != null && _network.Client?.Connected != true)
        {
            var resumed = _savedGolluxLocal;
            _savedGolluxLocal = null;
            _mapSession.RestoreLocal(resumed);
            var g = resumed.GolluxOf(GolluxHeadMap);
            if (g != null)
            {
                ClearMobs();
                foreach (var s in resumed.MobsOn(GolluxHeadMap)) ApplySpawnFull(s.Uid, s.Mob, s.X, s.Y, s.MaxHp, s.Hp, s.FacingRight, s.FirstAction, s.RegenElapsedMs);
                ApplyBossState(resumed.StateFor(new BossStateEvent(GolluxHeadMap, g.BossMobId, g.Phase, Stacks: g.Stacks, PhaseLeftMs: g.P3LeftMs), 0));
            }
        }
        if (grant is { } item) Inventory.Add(chara, "etc", item, 1);
        SaveChara(); // the return map is on disk: leaving works after a relog
        return true;
    }

    // Gollux out00 portal exit: preserves local room for re-entry if stacks == 0, blocks re-entry if stacks >= 1.
    internal void LeaveGolluxViaOut00()
    {
        if (_golluxBombLeftMs > 0f)
        {
            _golluxBombLeftMs = 0f;
            _combat.Fighter.SetStatus(PlayerStatus.Reverse, 0);
        }
        if (_mapSession.Local is { } local && local.GolluxOf(GolluxHeadMap) is { } g)
        {
            local.ClearGolluxBomb(0, GolluxHeadMap);
            if (g.AllowReentry)
            {
                _savedGolluxLocal = local;
                _golluxBlockedLeftMs = 0;
            }
            else if (g.Phase is >= 1 and <= 3)
            {
                _savedGolluxLocal = null;
                _golluxBlockedLeftMs = local.RoomLeftMs(GolluxHeadMap);
                LogEvent(GolluxData.ReentryBlockedText);
            }
        }
        LeaveBossRoom();
    }

    // Keep preserved local Gollux room clocks (30m & P3 90s) and re-entry block expiry ticking while the player is outside.
    private void TickSavedGollux(float dtMs)
    {
        if (_savedGolluxLocal == null && _golluxBlockedLeftMs <= 0) return;
        _savedGolluxRestMs += dtMs;
        int ms = (int)_savedGolluxRestMs;
        if (ms <= 0) return;
        _savedGolluxRestMs -= ms;
        if (_savedGolluxLocal != null)
        {
            _savedGolluxLocal.Tick(ms, new());
            _savedGolluxLocal.DiscardChangeQueues();
            if (_savedGolluxLocal.GolluxOf(GolluxHeadMap) is not { Phase: >= 1 and <= 3 } || _savedGolluxLocal.RoomLeftMs(GolluxHeadMap) <= 0)
            {
                _savedGolluxLocal = null;
                LogEvent("Gollux challenge failed (time expired).");
            }
        }
        else if (_golluxBlockedLeftMs > 0)
        {
            _golluxBlockedLeftMs = Math.Max(0, _golluxBlockedLeftMs - ms);
        }
    }

    // Reset local Gollux re-entry block (new session / explicit lobby reset / tests).
    internal void ResetGolluxReentry()
    {
        _savedGolluxLocal = null;
        _golluxBlockedLeftMs = 0;
        _savedGolluxRestMs = 0;
        if (_golluxBombLeftMs > 0f) _combat.Fighter.SetStatus(PlayerStatus.Reverse, 0);
        _golluxBombLeftMs = 0f;
    }

    private string? _golluxShotLabel; // optional dark-backed caption for T-20261223102907 P1 attack shots

    // Shot helper for T-20261223102906..09: stages Gollux phases, attacks, reward heart/drops, and Lucia coin shop.
    private void StageGolluxShot(string? shotPath)
    {
        _golluxShotLabel = null;
        if (shotPath == null) return;
        string name = Path.GetFileNameWithoutExtension(shotPath) ?? "";
        if (name.StartsWith("gollux-set-", StringComparison.Ordinal))
        {
            int[] wearIds = name switch
            {
                "gollux-set-reinforced-2" => new[] { 1032222, 1113074 },
                "gollux-set-reinforced-4" => new[] { 1032222, 1113074, 1122266, 1132245 },
                "gollux-set-superior-4" => new[] { 1032223, 1113075, 1122267, 1132246 },
                "gollux-set-cracked-4" => new[] { 1032220, 1113072, 1122264, 1132243 },
                _ => Array.Empty<int>(),
            };
            if (wearIds.Length > 0 && Chara is { } chara)
            {
                Inventory.Ensure(chara);
                chara.Gear ??= new List<EquipPiece>();
                // Remove any existing Gollux accessory pieces in the same slots before dressing the shot set.
                chara.Gear.RemoveAll(p => _items.TryGetValue(p.ItemId, out var d) && d.Slot is "Ae" or "Ri" or "Pe" or "Be");
                foreach (int id in wearIds)
                    chara.Gear.Add(chara.NewPiece(id));
                var equip = (EquipWindow)WindowFor(HotkeyAction.Equip)!;
                equip.Pos = new Microsoft.Xna.Framework.Point(120, 110);
                ShowWindow(HotkeyAction.Equip);
                var box = equip.SlotBoxScreen("earrings");
                _shot.Hover = (box.X + box.Width / 2, box.Y + box.Height / 2);
            }
            return;
        }
        if (_mapSession.Id == GolluxRewardMap && name.StartsWith("gollux-reward", StringComparison.Ordinal))
        {
            ClearMobs();
            if (name == "gollux-reward-drops")
            {
                var done = LoadMob(GolluxData.RewardHeartDoneMob);
                ApplySpawnFull(9102, GolluxData.RewardHeartDoneMob, GolluxData.RewardHeartX, GolluxData.RewardHeartY, done.MaxHp, done.MaxHp, false, "", 0);
                if (_mobs.TryGetValue(9102, out var da)) { da.FadeIn = false; da.FadeAlpha = 1f; }
                int uid = 9200;
                int[] items = { 4310288, 4310288, 4310288, 4310288, 4310288, 1032222, 1132245, 2000005, 2433103 };
                float startX = -120f;
                for (int i = 0; i < items.Length; i++)
                {
                    int id = items[i];
                    string bag = _items[id].Slot != null ? "equip" : id == ItemData.GolluxCoin ? "etc" : "use";
                    ApplyDropSpawn(uid++, startX + i * 42f, 234f, GolluxData.RewardHeartX, GolluxData.RewardHeartY - 120f, bag, DropKind.Item, id, 1, 0, animate: false);
                }
                _golluxShotLabel = "Shattered Heart -> 9601463 (invincible=1) | Hard Drops: 4310288 x15-20, Earrings 1%, Belts 10/6/4%, Elixir, Medal";
            }
            else
            {
                var heart = LoadMob(GolluxData.RewardHeartMob);
                ApplySpawnFull(9101, GolluxData.RewardHeartMob, GolluxData.RewardHeartX, GolluxData.RewardHeartY, heart.MaxHp, heart.MaxHp, false, "", 0);
                if (_mobs.TryGetValue(9101, out var ha)) { ha.FadeIn = false; ha.FadeAlpha = 1f; }
                _golluxShotLabel = "Gollux Reward (863010700): Corrupted Heart 9601461 (10M HP, fixedDamage=10M = 1-hit)";
            }
            _mover.X = -150;
            _mover.Y = 234;
            SnapCamera();
            return;
        }
        if (_mapSession.Id == GolluxLobbyMap && name.StartsWith("lucia-shop", StringComparison.Ordinal))
        {
            if (Chara is { } chara)
            {
                Inventory.Ensure(chara);
                int have = Inventory.Count(chara, "etc", ItemData.GolluxCoin);
                if (have < 1234) Inventory.Add(chara, "etc", ItemData.GolluxCoin, 1234 - have);
            }
            OpenShop(GolluxData.LuciaNpc);
            if (name == "lucia-shop-p2")
            {
                _shopScroll.SetLeft(0, _shopScroll.LeftMax(_shopStock.Count));
                _golluxShotLabel = "Lucia (9390123) Coin Shop Page 2: Reinforced 450 / Superior 700 (No Purchase Limit)";
            }
            else
            {
                _shopScroll.SetLeft(0, 0);
                _golluxShotLabel = "Lucia (9390123) Coin Shop Page 1: Cracked 100 / Solid 250 / Reinforced 450 (Currency: 4310288)";
            }
            return;
        }
        if (_mapSession.Id != GolluxHeadMap) return;
        if (!name.StartsWith("gollux-p", StringComparison.Ordinal) && !name.StartsWith("gollux-veil", StringComparison.Ordinal)) return;
        int phase = name.StartsWith("gollux-p3", StringComparison.Ordinal) ? 3
            : name.StartsWith("gollux-p2", StringComparison.Ordinal) ? 2
            : 1;
        int stacks = name.StartsWith("gollux-veil", StringComparison.Ordinal) ? 3 : 0;
        int mobId = GolluxData.MobForPhase(phase);
        var mob = LoadMob(mobId);
        ClearMobs();
        ApplySpawnFull(9001, mobId, GolluxData.BossX, GolluxData.BossY, mob.MaxHp, mob.MaxHp, false, "", 0);
        if (_mobs.TryGetValue(9001, out var bossArt)) { bossArt.FadeIn = false; bossArt.FadeAlpha = 1f; }
        if (name.StartsWith("gollux-veil", StringComparison.Ordinal))
        {
            var v = LoadMob(GolluxData.VeilstoneHardMob);
            ApplySpawnFull(9002, GolluxData.VeilstoneHardMob, -360, GolluxData.GroundY, v.MaxHp, v.MaxHp, true, "", 0);
            ApplySpawnFull(9003, GolluxData.VeilstoneHardMob, 360, GolluxData.GroundY, v.MaxHp, v.MaxHp, false, "", 0);
            foreach (int uid in new[] { 9002, 9003 })
            {
                if (!_mobs.TryGetValue(uid, out var va)) continue;
                va.SetAction("move");
                va.FadeIn = false;
                va.FadeAlpha = 1f;
            }
        }
        ApplyBossStateCore(new BossStateEvent(GolluxHeadMap, mobId, phase, LeftMs: 28 * 60 * 1000, Deaths: 5, Stacks: stacks, PhaseLeftMs: phase == 3 ? 75_000 : 0), trustEvent: true);
        if (name.StartsWith("gollux-p3-top", StringComparison.Ordinal))
        {
            var top = _mapSession.Map.Footholds.FirstOrDefault(f => f.Y1 == GolluxData.P3PlatformY && f.Y2 == GolluxData.P3PlatformY);
            if (top != null)
            {
                _mover.Ground = top;
                _mover.X = (top.X1 + top.X2) / 2f;
                _mover.Y = top.Y1;
                SnapCamera();
            }
        }
        StageGolluxP1AttackShot(name);
        StageGolluxP2P3Shot(name);
    }

    private void StageGolluxP2P3Shot(string name)
    {
        if (!_mobs.TryGetValue(9001, out var boss)) return;
        switch (name)
        {
            case "gollux-p2-shockwave":
                _golluxShotLabel = "P2 attack 0: Knock Back Attack | WZ full-map (-1000..1000) | 30% HP + KB, CD 30s";
                _mover.X = -280; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack1", -1));
                boss.Update(0.54f);
                break;
            case "gollux-p2-poison":
                _golluxShotLabel = "P2 attack 1: Poison Gas (onlyFsm=1 after 171/7) | 30% HP + KB | (-350..250, -527..-351)";
                _mover.X = -220; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack2", -1));
                boss.Update(0.9f);
                break;
            case "gollux-p2-explode":
                _golluxShotLabel = "P2 attack 2: AOE Warning (type=3) | 9 ground columns | 50% HP, CD 7s";
                _mover.X = -260; _mover.Y = GolluxData.GroundY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack3", -1));
                boss.Update(0.6f);
                foreach (float wx in GolluxEyeAi.BuildExplosionXs(9))
                {
                    ApplyAreaWarning(new AreaWarningEvent(9001, "attack3", wx, GolluxData.GroundY));
                }
                foreach (var aw in _areaWarnings.Where(w => w.Uid == 9001)) aw.Update(0.8f);
                break;
            case "gollux-p2-upper-hand":
                _golluxShotLabel = "P2 attack 4: Upper Left Hand | 100% HP, oneWay=-1, no prone dodge, CD 15s";
                _mover.X = -280; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack5", -1));
                boss.Update(1.0f);
                foreach (var aw in _areaWarnings.Where(w => w.Uid == 9001)) aw.Update(1.0f);
                break;
            case "gollux-p2-lower-hand":
                _golluxShotLabel = "P2 attack 7: Lower Right Hand (inner) | 100% HP, oneWay=+1, no prone dodge, CD 20s";
                _mover.X = 240; _mover.Y = GolluxData.GroundY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack8", 1));
                boss.Update(1.0f);
                foreach (var aw in _areaWarnings.Where(w => w.Uid == 9001)) aw.Update(1.0f);
                break;
            case "gollux-p2-bomb":
                _golluxShotLabel = "P2 skill 1: Reverse Bomb 171/7 | WZ 3s timer | 99% HP + Reverse + 2s Stun | out00 clears";
                _mover.X = -280; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "skill2", -1));
                boss.Update(0.36f);
                ApplyGolluxBomb(new GolluxBombEvent(GolluxHeadMap, 3000));
                break;
            case "gollux-p2-reflect":
                _golluxShotLabel = "P2 skill 0: Immune / Reflect 145/26 | time=4s, interval=30s, HPDeltaR=5";
                _mover.X = -280; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "skill1", -1));
                ApplyBossStateCore(new BossStateEvent(GolluxHeadMap, GolluxData.P2EyesMob, 2, LeftMs: 26 * 60 * 1000, Deaths: 5, BossFlags: GolluxData.FlagReflect), trustEvent: true);
                break;
            case "gollux-p3-hardskin":
                _golluxShotLabel = "P3 attack 0 (PADamage=8500 KB) + skill 0: HARDSKIN 142/8 (HP <= 10%, 10s)";
                var top = _mapSession.Map.Footholds.FirstOrDefault(f => f.Y1 == GolluxData.P3PlatformY && f.Y2 == GolluxData.P3PlatformY);
                if (top != null) { _mover.Ground = top; _mover.X = -120; _mover.Y = top.Y1; }
                SnapCamera();
                ApplyMobAction(new MobActionEvent(9001, "attack1", -1));
                boss.Update(0.36f);
                ApplyBossStateCore(new BossStateEvent(GolluxHeadMap, GolluxData.P3JewelMob, 3, LeftMs: 25 * 60 * 1000, Deaths: 5, PhaseLeftMs: 65_000, BossFlags: GolluxData.FlagHardSkin), trustEvent: true);
                break;
            case "gollux-p2-dmg-numbers":
                _golluxShotLabel = "P2 9390601: Damage numbers + DoT anchored at real HitBounds (Y=-397, NOT -807)";
                _mover.X = -260; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                ApplyHit(9001, 12345678, boss.MaxHp - 12345678, true, 0, WzSkillData.FlameHaze, false, settle: true, mpGain: 0);
                ApplyHit(9001, 98765432, boss.MaxHp - 111111110, true, 0, WzSkillData.FlameHaze, true, settle: false, mpGain: 0);
                _mobDots[9001] = new List<int> { WzSkillData.PoisonMist };
                break;
            case "gollux-p2-flamehaze":
                _golluxShotLabel = "P2 9390601: Flame Haze Poison Mist at AimBounds bottom (-26, -310), NOT floor 1 (62)";
                _mover.X = -260; _mover.Y = GolluxData.P2PlatformY; SnapCamera();
                if (boss.AimBounds is { } ab)
                {
                    float mx = (ab.Left + ab.Right) / 2f;
                    var mistWz = _wzSkills[WzSkillData.PoisonMist];
                    var lt = mistWz.Vectors["lt"];
                    var rb = mistWz.Vectors["rb"];
                    _effects.StartZone(new ZoneEvent(9901, WzSkillData.PoisonMist, GolluxHeadMap, mx + lt[0], mx + rb[0], ab.Bottom, 12000, 0, false, mx, 0, 0, 0));
                    foreach (var z in _effects.Zones) z.Update(0.5f);
                }
                break;
        }
    }

    private void StageGolluxP1AttackShot(string name)
    {
        (string action, sbyte facing, int poseMs, float playerX, string label)? spec = name switch
        {
            "gollux-p1-gas" => ("attack1", -1, 800, 320, "P1 attack 0: Purple Gas | 50% HP + Stun 2s (ignoreResist) + MP -800 | Right side safe"),
            "gollux-p1-inhale" => ("attack2", -1, 1000, -280, "P1 attack 1: Orange Inhale | 50% HP + Pull (touch jaw = KO & Boss +10% HP) | Right side safe"),
            "gollux-p1-exclude" => ("attack3", -1, 1230, -240, "P1 attack 2: Exclude (type=6) | 100% HP, notMiss, trembleForce=400, CD 30s"),
            "gollux-p1-smack-in-r" => ("attack4", 1, 1230, 240, "P1 attack 4: Right Hand Smack (inner) | 100% HP, oneWay=+1, no prone dodge, CD 15s"),
            "gollux-p1-smack-out-l" => ("attack6", -1, 1050, -600, "P1 attack 5: Left Hand Smack (outer) | 100% HP, oneWay=-1, -980..-400, CD 7s"),
            "gollux-p1-smack-out-r" => ("attack6", 1, 1050, 600, "P1 attack 6: Right Hand Smack (outer) | 100% HP, oneWay=+1, +400..+980, CD 7s"),
            _ => null,
        };
        if (spec is not { } s || !_mobs.TryGetValue(9001, out var boss)) return;
        _golluxShotLabel = s.label;
        _mover.X = s.playerX;
        _mover.Y = GolluxData.GroundY;
        _mover.FacingRight = s.playerX < GolluxData.BossX;
        SnapCamera();
        ApplyMobAction(new MobActionEvent(9001, s.action, s.facing));
        boss.Update(s.poseMs / 1000f);
        foreach (var aw in _areaWarnings.Where(w => w.Uid == 9001))
            aw.Update(s.poseMs / 1000f);
    }

    // Our party leader went into a new boss room (Net.BossCall): we go in with him, if we still stand in the lobby. The entry rules are the ones of ENTER (a full ETC bag
    // with no Eye of Fire keeps us here).
    private void FollowLeaderIn(BossCallEvent call)
    {
        var entry = ImplementedBoss.First(b => b.BattleMap == call.Map);
        var family = _bossParty.Ordered().First(f => f.Id == entry.Family);
        var difficulty = family.Difficulties.First(d => d.Difficulty == entry.Difficulty);
        if (_mapSession.Id != difficulty.EnterFieldId) return; // we walked out (or stand in another boss lobby) while the call was on its way
        if (!EnterBossRoom(family, difficulty)) return;
        _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0; // a talk in the lobby ends with the lobby
        _network.SendBossJoin(call.Room); // before the next State, which is the first one on the room's map
    }

    // Boss battle map exit (Leave row): the battle map's official returnMap (or forcedReturn when returnMap points to itself, e.g. Gollux head 863010600 -> 863010000)
    // is the lobby; the return map of the trip stays until the lobby's return portal takes the player home.
    internal void LeaveBossRoom()
    {
        _bossRoom = null;
        _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0;
        TravelTo(BossLobbyTarget(_mapSession.Map.Info, _mapSession.Id));
        SaveChara();
    }

    // Leave the boss field (the return door): back to the map the player entered from.
    internal void LeaveBoss()
    {
        if (Chara is not { BossReturnMap: > 0 } chara) return;
        int back = chara.BossReturnMap;
        _bossRoom = null;
        TravelTo(back); // the arrival outside a boss field clears the return map
        SaveChara();
    }
}
