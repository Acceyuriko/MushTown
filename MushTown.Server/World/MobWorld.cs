using System.Text.Json;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Server;

// The mob side of the world: spawns, HP, hit judging, AI, drops. The client
// never runs this logic (Q9: movement is client-side, mobs are server-side).
// Local worlds (shots, dropped links) drive one directly; net play lets the
// GameServer drive it for everyone.
public sealed partial class MobWorld
{
    // One spawn pushed to clients entering the map (live Hp, not MaxHp: a
    // late joiner must see wounded mobs as wounded). Respawns reuse it.
    // FacingRight is the mob's facing at spawn (the client's views start facing
    // along it). FirstAction is an authored opening action instead of the idle
    // ("" = none): a regenerated Zakum arm opens with "regen", its arm_create
    // shaping (T-20261222101454). RegenElapsedMs is how many ms of that opening
    // have already played when a snapshot is taken mid-window (T-20261222174839):
    // a newcomer poses the view at that progress instead of from zero. Both
    // default so ordinary spawns stay untouched.
    public sealed record Spawn(int Uid, int Mob, int Map, float X, float Y, long MaxHp, long Hp, bool FacingRight = false, string FirstAction = "", int RegenElapsedMs = 0);

    // One mob caught by a swing. HpLeft 0 means it died (no separate die message).
    // Exp is the mob's kill award (the killer's client claims it).
    // Skill is 0 for a basic swing, else the skill whose hit spark to play.
    // Crit picks the critical damage-number art on every client.
    // Settle: this hit carries the mob's HP, death and EXP for the whole cast. A multi-segment skill sends one hit per
    // segment (each with its own number) but only the first settles: HpLeft is the HP after ALL the segments, and the
    // other segments are numbers only (no flinch, no death sound, no EXP again). Every other hit settles.
    // MpGain: MP Eater absorbed this many MP from the mob on this hit (0 = none); it rides the first hit of the mob and the
    // attacker's client adds it to its own MP.
    public sealed record Hit(int Uid, int Map, long Damage, long HpLeft, long Exp, int Skill, int Mob, bool Crit, bool Settle = true, int MpGain = 0, bool Dot = false);

    // One mob step (10Hz on the wire): Uid now stands at X/Y, facing along.
    public sealed record Move(int Uid, int Map, float X, float Y, bool FacingRight);

    // One touch that landed: Mob's Uid dealt Damage to Victim. The victim's
    // client folds DEF and drains HP (death respawns at the map spawn).
    // Status/StatusMs: the disease a normal mob's slot carries (8643007 attack2: Stun 3 s, T-20261230002333).
    public sealed record Hurt(int Victim, int Uid, int Mob, int Map, long Damage, PlayerStatus? Status = null, int StatusMs = 0);

    // One ground drop: Kind is Mesos (Amount) or Item (Id + Count). Tab is the
    // bag a taken item returns to ("" for mesos). FromX/FromY is where the icon
    // pops from (monster centre or player feet); X/Y is the landing spot.
    // Fresh false is an entry snapshot: the client shows it at rest. State is the enhancement of a dropped piece (EquipEnhance.Encode, at most 255 bytes;
    // null = none: a monster's drop, a stack, a piece that was never enhanced). Owner is the killer's player id (0 = local play),
    // -1 = a player's own drop; it never expires and no pet takes a player's drop.
    public sealed record Drop(int Uid, int Map, float X, float Y, int Kind, int Id, int Count, long Amount,
        float FromX = 0, float FromY = 0, bool Fresh = true, string Tab = "", byte[]? State = null, int Owner = -1) : IWorldEvent
    {
        byte IWorldEvent.Type => Net.DropSpawn;

        int IWorldEvent.Audience => IWorldEvent.Everyone;

        public void Encode(BinaryWriter w)
        {
            w.Write(Uid);
            w.Write(Map);
            w.Write(X);
            w.Write(Y);
            w.Write(FromX);
            w.Write(FromY);
            w.Write(Kind);
            w.Write(Id);
            w.Write(Count);
            w.Write(Amount);
            w.Write(Fresh);
            w.Write(DropBagRule.Code(Tab));
            w.Write(Owner);
            w.Write((byte)(State?.Length ?? 0));
            if (State != null) w.Write(State);
        }
    }

    // One tick's events, in wire order: strikes are the damage of the balls that arrived (with the caster
    // who threw them), moves snap poses, hurts drain HP, spawns re-plant the respawned, takes clear expired
    // drops, mobTakes clear mobs that leave without dying (fight despawns: stage 3's arms, a regen's
    // petrified mob, the cleared statues). The two take lists stay apart: mob uids and drop uids are
    // separate counters, so one number can be both. Kill drops ride TakeDrops instead (they land at judge time, not tick time).
    public sealed record TickEvents(List<(Hit hit, int attacker)> Strikes, List<Move> Moves, List<Hurt> Hurts, List<Spawn> Spawns,
        List<(int uid, int map)> Takes, List<(int uid, int map)> MobTakes);

    // Swing reach in pixels: a mob is hit when roughly at swing height and
    // within arm's length ahead (a little behind counts, for jumps landing short).
    private const int ReachX = 90;
    private const int ReachY = 60;
    private const int BehindX = 10;
    public const int TickMs = 100; // the server tick: a ball lands on the first tick after it arrived, never before
    private const int LaunchDx = 40; // a ball starts this far in front of the caster...
    private const int LaunchDy = 40; // ...at the torso (the height of the cast effect); a proposal, WZ has no start point
    private const int SingleTargetDy = 100; // a single-target skill (Flame Haze) searches this far above and below the caster (covers Gollux P2 hit/attack box -344)
    private const int RespawnMs = 2000; // a normal mob's grave (the Wheel of Destiny effect is always on)
    private const int BossRespawnMs = 300000; // the boss rests 5 min between fights
    private const int DropMs = 60000; // drops fade after 60s unclaimed
    private const int TranquilErdaMob = 8641007; // dies into one child from its WZ info/revive (8641008)
    public const int PickDx = 90; // pickup reach, x half-box (the client filters Z with these)
    public const int PickDy = 90; // ... and the server judges with them (a miss sends nothing)

    private readonly World _world; // the object tree: services (clock, ids, files, maps) and the containers of the things that wait or run (casts, meteors, zones, graves, drops)
    private readonly Uids _uids;
    private readonly ServerAssets _assets;
    private readonly MapRegistry _maps;
    private readonly Phase _casts; // balls in the air
    private readonly Phase _meteors; // the meteors of Meteor Shower's passive that are still falling
    private readonly Phase _mobs;
    private readonly Phase _zones;
    private readonly Phase _summons;
    private readonly Phase _graves;
    private readonly Phase _drops;
    private readonly IEnumerable<Mob> _lives; // the mobs that are not dead (every query goes through this: a body that died earlier in the tick is never seen)
    private readonly IEnumerable<Mob> _targets; // the live mobs an attack can pick (not Mob.Untouchable, and with a box this moment): every aim and hit box goes through this
    private List<(Hit hit, int attacker)> _strikes = new(); // this tick's events that the containers' steps add to (Tick sets them fresh)
    private List<Spawn> _spawns = new();
    private readonly List<Spawn> _pendingSpawns = new(); // spawns planted between ticks (the altar's boss body): the next Tick hands them out with its own
    private List<(int uid, int map)> _takes = new();
    private readonly List<(int uid, int map)> _pendingTakes = new(); // takes planted between ticks (a fight ending between ticks): the next Tick hands them out with its own
    private List<(int uid, int map)> _mobTakes = new();
    private readonly List<(int uid, int map)> _pendingMobTakes = new(); // mob takes planted between ticks, the _pendingTakes pattern
    private bool _inTick; // true while Tick runs: fight spawns/takes ride this tick's lists, else the pending ones
    private List<Move> _moves = new();
    private List<Hurt> _hurts = new();
    private List<(int id, int map, float x, float y)> _tickPlayers = new();
    private List<(int id, int map, float x, float y)> _tickTargets = new();
    private readonly HashSet<int> _altarSummoned = new(); // maps whose altar sacrifice already fired: one boss per room, so it is cleared when the room closes (TickRooms)
    private readonly Dictionary<int, BossFight> _bossFights = new(); // the running boss fight of each map (Chaos Zakum)
    private readonly Dictionary<int, GolluxFight> _golluxFights = new(); // Hard Gollux 3-phase fight (863010600)
    private readonly Dictionary<int, GolluxJawAi> _golluxJawAis = new(); // P1 Jaw (9390600) full attack AI (863010600)
    private readonly Dictionary<int, GolluxEyeAi> _golluxEyeAis = new(); // P2 Eyes (9390601) full attack/skill AI (863010600)
    private readonly Dictionary<int, GolluxJewelAi> _golluxJewelAis = new(); // P3 Jewel (9390602) full attack/skill AI (863010600)
    private readonly Dictionary<int, BossRoomState> _rooms = new(); // the room of each boss battle map that has a player on it
    private HashSet<int> _onMap = new(); // the maps with a player on them this tick

    private readonly HitPipeline _pipeline; // every hit on a mob (swing, skill hit, DoT tick) is calculated here, in one order
    private readonly SymbolDrops _symbols; // the Arcane Symbols a kill can drop (T-20261114000523)
    private volatile WorldRates _rates;
    public WorldRates Rates { get => _rates; set => _rates = value; }

    // The final damage multiplier of every hit (--final-ratio; 1 = the normal numbers).
    public double FinalRatio { get => _pipeline.FinalRatio; set => _pipeline.FinalRatio = value; }

    private readonly string _assetsDir;

    public MobWorld(string assetsDir, WorldRates? rates = null)
        : this(assetsDir, new World(assetsDir), new SymbolDrops(assetsDir), rates ?? GameSettings.Load(Path.Combine(Path.GetDirectoryName(assetsDir)!, "data", "settings.json")).Rates)
    {
    }

    // The number of a boss room made by NewRoom (0: not one).
    public int Number { get; private init; }
    // When true (GameServer), boss battle rooms wait for BossReady from all present players (or 15s fallback) before starting AI/clocks.
    // Defaults to false so unit tests driving MobWorld directly without clients do not stall.
    public bool RequireBossReady { get; set; }
    // Marks a room created specifically for a Gollux attempt (shared by Heart 863010500 and Head 863010600).
    public bool IsGolluxRoom { get; set; }
    // Marks a room created specifically for a Chaos Von Bon attempt (shared by Arena 105200510 and Realm 105200520).
    public bool IsVonBonRoom { get; set; }
    // Marks a room created specifically for a Cygnus Normal attempt (shared by Battle 271040100 and Banish 271040300).
    public bool IsCygnusRoom { get; set; }
    // Marks a room created specifically for a Princess No attempt (shared by Waiting 811002000 and Battle 811000500).
    public bool IsPrincessNoRoom { get; set; }
    // Marks a room created specifically for a Chaos Pink Bean attempt (shared by Battle 270051100 and Banish 270051200).
    public bool IsPinkBeanRoom { get; set; }
    // Marks a room created specifically for a Chaos Papulatus attempt (220080300).
    public bool IsPapulatusRoom { get; set; }
    private int _cygnusBossUid;
    public int CygnusBossUid => _cygnusBossUid;
    private int _pnoBossUid;
    public int PrincessNoBossUid => _pnoBossUid;
    private int _cpbThroneUid;
    public int PinkBeanThroneUid => _cpbThroneUid;
    private readonly List<int> _cpbStatueUids = new();
    public IReadOnlyList<int> PinkBeanStatueUids => _cpbStatueUids;
    public bool IsPinkBeanThroneAlive => _cpbThroneUid != 0 && LiveByUid(_cpbThroneUid) != null;

    public bool IsNoChairMap(int map) => _maps.IsSpawned(map) && _maps[map].Info.NoChair;

    // A world for one boss room (T-20261220213452), with its own mobs, drops, fight, clock and death counts; the players, the ids and the loaded data are this world's.
    public MobWorld NewRoom(int number) => new(_assetsDir, new World(_assetsDir, _world), _symbols, Rates) { Number = number, FinalRatio = FinalRatio, RequireBossReady = RequireBossReady };

    private MobWorld(string assetsDir, World world, SymbolDrops symbols, WorldRates rates)
    {
        _assetsDir = assetsDir;
        _rates = rates;
        _ = ServerSkills.Default; // the table of the server skills is built here: a bad one (two skills with one id, two listeners with one order) fails when the world is made, not at the first cast
        _world = world;
        _uids = _world.Uids;
        _assets = _world.Assets;
        _maps = _world.Maps;
        _casts = _world.Casts;
        _meteors = _world.Meteors;
        _mobs = _world.Mobs;
        _zones = _world.Zones;
        _summons = _world.Summons;
        _graves = _world.Graves;
        _drops = _world.Drops;
        _world.Dots.Run = DotPass;
        _lives = new LiveOf<Mob>(_mobs);
        _targets = _lives.Where(m => !m.Untouchable && !m.Boxless);
        _symbols = symbols;
        _pipeline = new HitPipeline(_assets.Wz, _lives, (m, rng, attacker, build) => { _mobs.Remove(m); Bury(m, rng, attacker, build); }, FlushMarks,
            map => _maps[map].Info.BarrierArc)
        {
            Struck = (m, attacker) =>
            {
                if (_bossFights.TryGetValue(m.Map, out var fight)) fight.ArmStruck(m.Uid, attacker);
                // Gollux P2 145/26 Damage Reflect (未核实公式): reflect fixed %HP back to attacker while boss survives.
                if (attacker >= 0 && m.Hp > 0 && m.Statuses.Has(MobStatusKind.Reflect))
                {
                    if (m.MobId == CygnusData.GroupMihileMob)
                        Events.Raise(new FixedHurtEvent(m.Map, 0, attacker, ShakeForce: 150, FlatDamage: CygnusData.MihileReflectDamage));
                    else if (PinkBeanData.StatueIds.Contains(m.MobId))
                        Events.Raise(new FixedHurtEvent(m.Map, PinkBeanData.StatueReflectDamagePct, attacker, ShakeForce: 150));
                    else
                        Events.Raise(new FixedHurtEvent(m.Map, GolluxData.ReflectDamagePct, attacker, ShakeForce: 150));
                }
            },
            PierreHatOf = Players.GetPierreHat,
        };
    }

    // What the skills of MushTown.Server/Skills (their behaviors, the parts they add to a summon) read and write of the world: the object tree, the mobs that live and can be hit, this tick's players and the events they raise.
    internal World Tree => _world;
    internal IEnumerable<Mob> Lives => _targets;
    internal List<(int id, int map, float x, float y)> TickPlayers => _tickPlayers;
    internal HitPipeline Pipeline => _pipeline;
    internal WorldEvents Events => _world.Events; // what the world tells the clients: raised here (and by the skills), taken by the GameServer (the tests and a local world take through the Take methods below)
    internal List<(Hit hit, int attacker)> Strikes => _strikes; // this tick's strikes (a thing that lands in the tick loop adds its hits here)

    // Spawns a map's life mobs, once per session (re-entry keeps the old
    // bodies: the dead re-plant on their own timer, not on entry: a normal
    // mob after 2 s, a boss after 5 min). The map counts as spawned only after
    // its lives exist: a failed load must fail again on retry, not go quiet
    // with zero mobs.
    public void EnterMap(int map)
    {
        if (_maps.IsSpawned(map)) return;
        var data = _maps.Load(map);
        // All lives join at once: a failed load must leave zero behind, so a
        // retry never duplicates the mobs that loaded before the bad one.
        var fresh = new List<Mob>();
        foreach (var life in data.Life)
        {
            var st = _assets.Mob(life.MobId);
            if (life.MobId == TranquilErdaMob && st.Revive > 0) _ = _assets.Mob(st.Revive); // its death child's stats load before the tick
            fresh.Add(Plant(_uids.NextMob(), life.MobId, map, life.X, life.Cy, st));
        }
        // Gollux reward map (863010700): spawn the one-hit Corrupted Heart (9601462) on the center altar once per room.
        if (map == GolluxData.RewardMap && fresh.Count == 0)
        {
            var heartSt = _assets.Mob(GolluxData.RewardHeartMob);
            var heart = Plant(_uids.NextMob(), GolluxData.RewardHeartMob, map, GolluxData.RewardHeartX, GolluxData.RewardHeartY, heartSt);
            heart.Speed = 0;
            heart.Rooted = true;
            heart.FacingRight = false;
            fresh.Add(heart);
        }
        foreach (var m in fresh) AddMob(m);
        _maps.MarkSpawned(map);
    }

    // Clears a map's live mobs, drops, graves, and spawned flag so the next EnterMap spawns fresh (e.g. solo second Gollux reward run).
    public void ResetMap(int map)
    {
        foreach (var m in _lives.Where(m => m.Map == map).ToList())
            RemoveFightMob(m);
        _mobBalls.RemoveAll(b => b.Map == map);
        foreach (var d in _drops.Live<GroundDrop>().Where(d => d.Map == map).ToList())
            _drops.Remove(d);
        foreach (var g in _graves.Live<Grave>().Where(g => g.Map == map).ToList())
            _graves.Remove(g);
        _maps.ClearSpawned(map);
    }

    // One fresh body at the spawn feet (first plant and respawns share it).
    // The wander state is seeded from the uid in the Mob component.
    private static Mob Plant(int uid, int mob, int map, float x, float y, MobStats st)
    {
        var m = new Mob
        {
            Uid = uid,
            MobId = mob,
            Map = map,
            X = x,
            Y = y,
            HomeX = x,
            HomeY = y,
            BodyH = st.BodyH,
            Level = st.Level,
            ElemAttr = st.ElemAttr,
            Hp = st.Hp,
            MaxHp = st.Hp,
            Mp = st.MaxMp,
            MaxMp = st.MaxMp,
            Def = st.Def,
            Exp = st.Exp,
            Touch = st.Touch,
            Speed = st.Speed,
            Aggro = st.Aggro,
            Boss = st.Boss,
            Flies = st.Flies,
            TouchBox = st.TouchBox,
            Harmless = !st.BodyAttack,
            FixedDamage = st.FixedDamage,
            Invincible = st.Invincible,
            Untouchable = st.Invincible,
        };
        if (st.Boxes is { } boxes) m.Pose = new MobPose(boxes.Data, boxes.Rig);
        m.SeedWander(uid);
        return m;
    }

    // A mob joins the Mobs container: its object holds the Mob and its step.
    private void AddMob(Mob m)
    {
        var body = new GameObject();
        body.Add(m);
        if (m.Pose != null) body.Add(m.Pose);
        body.Add(new LiveMob { Mob = m, Run = MobRuns });
        if (_assets.Attacks(m.MobId) is { } attacks) body.Add(new MobAttackBrain { World = this, Mob = m, Kit = attacks });
        _mobs.Add(body);
    }

    // Live mobs on one map, for clients entering it. A regenerated arm still
    // inside its shaping window carries "regen" + the ms already played
    // (BossFight.RegenProgressMs, T-20261222174839); outside the window it
    // carries neither, like any standing mob.
    public List<Spawn> MobsOn(int map)
    {
        var fight = FightOf(map);
        var list = new List<Spawn>();
        foreach (var m in _lives)
        {
            if (m.Map != map) continue;
            int regenMs = fight?.RegenProgressMs(m.Uid) ?? -1;
            string firstAction = regenMs >= 0 ? "regen"
                : m.MobId == PapulatusData.Phase2Mob ? "fly"
                : m.MobId is CygnusData.BossMob or PrincessNoData.BossMob or PinkBeanData.ThroneMob or PinkBeanData.BodyMob or PapulatusData.OrbMob or PapulatusData.Phase1Mob
                    || PinkBeanData.StatueIds.Contains(m.MobId)
                    ? "stand" : "";
            if (map == PapulatusData.BattleMap && _cpapFights.TryGetValue(map, out var cpap) && (cpap.IsPhase1Uid(m.Uid) || cpap.IsPhase2Uid(m.Uid)))
            {
                if (cpap.CastingAlarm) (firstAction, regenMs) = cpap.AlarmPose;
                else if (cpap.SleepRouletteActive) firstAction = "sleep";
            }
            if (firstAction == "" && m.MobId == CraData.VonBonBossMob && _vonBonFights.TryGetValue(RoomKey(map), out var vbState))
            {
                if (vbState.CollapseActive) firstAction = "skillAfter1";
                else if (vbState.VulnerableLeftMs > 0) firstAction = "skillFail";
            }
            list.Add(new Spawn(m.Uid, m.MobId, m.Map, m.X, m.Y, m.MaxHp, m.Hp, m.FacingRight,
                firstAction, regenMs >= 0 ? regenMs : 0));
        }
        return list;
    }

    // A shot pose (--comein): every live mob of the map is moved dx sideways at once, as if it had walked there. The next tick tells the views.
    public void ShiftMobs(int map, float dx)
    {
        foreach (var m in _lives)
            if (m.Map == map)
                m.X += dx;
    }

    // Ground drops on one map, for clients entering it (drops land between
    // pushes, so entry re-lists them like mobs).
    public List<Drop> DropsOn(int map)
    {
        var list = new List<Drop>();
        foreach (var d in _drops.Live<GroundDrop>())
            if (d.Map == map)
                list.Add(new Drop(d.Uid, d.Map, d.X, d.Y, d.Kind, d.Id, d.Count, d.Amount, d.X, d.Y, false, d.Tab, d.State, d.OwnerId));
        return list;
    }

    // The players of the world (where they stand, their builds, who is in the cash shop): the net server keeps them here, and Tick(ms) steps the world with them.
    public Players Players => _world.Players;

    // One tick with the players the world holds.
    public TickEvents Tick(int ms) => Tick(ms, Players.Snapshot());

    // One AI step (net: 100ms server ticks; local: every frame). Each mob
    // chases its nearest in-range player or wanders its platform, turns at
    // edges and VR walls, falls when pushed off, and touches what it
    // reaches. Graves re-plant, drops expire. This form takes the players as a list (tests, a local world: the list is the truth for where they stand; only who is dead is read from the world's own players). Moves only cover maps with a
    // player on them (empty maps sleep: nobody watches). Each mob has its own
    // Random seeded from its uid: random turns and pauses are present, but the
    // same uid with the same tick sequence walks the same way (the determinism
    // comes from the seed). The boss rooms' clocks run by roomMs, the real time
    // since the last step (the server's steps come late); null = ms.
    public TickEvents Tick(int ms, List<(int id, int map, float x, float y)> players, int? roomMs = null)
    {
        var strikes = _strikes = new List<(Hit hit, int attacker)>();
        var spawns = _spawns = new List<Spawn>();
        spawns.AddRange(_pendingSpawns); // what the altar summoned between ticks arrives with this tick's own spawns
        _pendingSpawns.Clear();
        var takes = _takes = new List<(int uid, int map)>();
        var mobTakes = _mobTakes = new List<(int uid, int map)>();
        var moves = _moves = new List<Move>();
        var hurts = _hurts = new List<Hurt>();
        _tickPlayers = players;
        _onMap = new HashSet<int>();
        foreach (var p in players) _onMap.Add(p.map);
        _takes.AddRange(_pendingTakes);
        _pendingTakes.Clear();
        _mobTakes.AddRange(_pendingMobTakes);
        _pendingMobTakes.Clear();
        _inTick = true;
        foreach (var p in players) JoinRoom(p.map, p.id);
        TickRooms(roomMs ?? ms, players);
        // Room membership includes dead players. Bosses and their summons only hunt living participants.
        _tickTargets = _rooms.Count == 0 ? players : players.Where(p =>
            !_rooms.TryGetValue(RoomKey(p.map), out var room) ||
            (!Players.IsDead(p.id) && room.Deaths.GetValueOrDefault(p.id, BossRoomState.StartDeaths) > 0)).ToList();
        TickMobBalls(ms, _tickTargets); // before the mobs step: a ball fired by this tick's attack starts flying on the next
        foreach (var fight in _bossFights.Values.ToList()) // an awaiting body is planted on the tick its wait runs out; the fight clock is 0 on that tick and runs from the next
        {
            if (RequireBossReady && (!_rooms.TryGetValue(fight.Map, out var room) || !room.Started)) continue;
            if (fight.TickPending(ms)) BossArrives(fight, spawns);
            else if (fight.PendingMs <= 0) fight.TickClock(ms);
        }
        _world.Step(ms); // the clock, then the containers in tick order: casts, meteors, mobs, zones, summons, pool blasts, the DoT pass, graves, drops (each handler below adds to this tick's events)
        foreach (var fight in _bossFights.Values.ToList()) // after the step: the HP sighting first, then the tick's arm deaths settle (P-4), then regens and statues
        {
            if (fight.PendingMs > 0) continue; // the body is not planted yet
            var body = _lives.FirstOrDefault(m => m.Uid == fight.BodyUid);
            if (body == null) continue; // died in this tick's step: Bury already ended the fight
            if (fight.ObserveBodyHp(body.Hp)) // at or below 20%: stage 3, the arms let go
            {
                Events.Raise(new BossStateEvent(fight.Map, fight.MobId, fight.Stage));
                DespawnFightArms(fight);
                if (fight.Charging) CancelCharge(fight);
            }
            else if (fight.SettleArmDeaths()) // the last arm down with the body above 20%: stage 2
                Events.Raise(new BossStateEvent(fight.Map, fight.MobId, fight.Stage));
            foreach (int slot in fight.DueRegens()) RegenArm(fight, slot);
            if (fight.FlameOver) EndFlame(fight); // the ground flame's turn is over, or stage 1 is
            else if (fight.FlameDue) SummonFlame(fight);
            if (!fight.WallAlive) SummonStoneWall(fight);
            TickCharge(fight); // after the flame's turn: a charge's platforms stand whatever it just did
            TickArmAttacks(fight);
            TickFlame(fight);
            TickBody(fight, ms);
            TickBlasts(fight);
        }
        foreach (var gollux in _golluxFights.Values.ToList())
            TickGollux(gollux, ms, _tickTargets, moves, strikes);
        foreach (var pierre in _pierreFights.Values.ToList())
            TickPierre(pierre, ms, _tickTargets, moves);
        foreach (var vonBon in _vonBonFights.Values.ToList())
            TickVonBon(vonBon, ms, _tickTargets, moves);
        foreach (var queen in _queenFights.Values.ToList())
            TickQueen(queen, ms, _tickTargets, moves, strikes);
        foreach (var vellum in _vellumFights.Values.ToList())
            TickVellum(vellum, ms, _tickTargets, moves);
        foreach (var cygnus in _cygnusFights.Values.ToList())
            TickCygnus(cygnus, ms, _tickTargets, moves, strikes);
        foreach (var pno in _pnoFights.Values.ToList())
            TickPrincessNo(pno, ms, _tickTargets, moves);
        foreach (var cpb in _cpbFights.Values.ToList())
            TickPinkBean(cpb, ms, _tickTargets, moves, strikes);
        foreach (var cpap in _cpapFights.Values.ToList())
            TickPapulatus(cpap, ms, _tickTargets, moves);
        TickHazards(ms, _tickTargets);
        TickFixDec(ms, _tickTargets);
        _inTick = false;
        return new TickEvents(strikes, moves, hurts, spawns, takes, mobTakes);
    }

    // The container handlers: what a thing does when its time is up (they add to this tick's events).
    internal void CastLands(CastWait p)
    {
        foreach (var h in WzHits(p.Map, p.X, p.Y, p.FacingRight, p.Rng, p.Build, p.Wz, p.Element, p.MobCount, p.Segments, p.Pct, p.Attacker, p.Dot, p.CasterX, p.CasterY, p.Picked, p.TargetUid))
            _strikes.Add((h, p.Attacker));
    }

    private void ZoneJudges(LiveZone z)
    {
        foreach (var h in z.Own?.Invoke(z) ?? ZoneTick(z))
            _strikes.Add((h, z.Cast.Attacker));
    }

    private void GraveReplants(Grave g)
    {
        var live = Plant(_uids.NextMob(), g.Mob, g.Map, g.X, g.Y, _assets.Mob(g.Mob));
        AddMob(live);
        _spawns.Add(new Spawn(live.Uid, live.MobId, live.Map, live.X, live.Y, live.MaxHp, live.Hp, live.FacingRight));
    }

    private void DropExpires(GroundDrop d) => _takes.Add((d.Uid, d.Map));

    // One mob's step: it walks, the marks that ran out tell their owner, it touches the first player it reaches, and a map with a player on it gets its move.
    private void MobRuns(Mob m, int ms)
    {
        // Gollux Veilstones march steadily toward x=0 inside TickGollux; skip random wandering here.
        if (_golluxFights.TryGetValue(m.Map, out var gf) && gf.VeilstoneUids.Contains(m.Uid)) return;
        var (x, y) = (m.X, m.Y);
        m.Step(ms, _maps[m.Map], _tickTargets, Players.IsProne);
        m.Pose?.Step(ms, m.X != x || m.Y != y, m.Statuses.Has(MobStatusKind.Bind)); // the box of this moment, for what comes after
        FlushMarks(m); // the marks that ran out this step tell their owner to drop them
        foreach (var p in _tickTargets)
        {
            if (p.map != m.Map) continue;
            if (!m.TryTouch(p.x, p.y, Players.IsProne(p.id))) continue;
            _hurts.Add(new Hurt(p.id, m.Uid, m.MobId, m.Map, m.BodyDamage));
            break; // one victim per tick per mob
        }
        if (_onMap.Contains(m.Map) && !IsScriptedBossMob(m))
            _moves.Add(new Move(m.Uid, m.Map, m.X, m.Y, m.FacingRight));
    }

    // Scripted Boss AI (Pierre, Von Bon, Queen, Vellum, Gollux) owns and broadcasts its own moves; skip MobRuns duplicate Move.
    private bool IsScriptedBossMob(Mob m) =>
        (_pierreFights.TryGetValue(m.Map, out var pf) && pf.IsBossUid(m.Uid))
        || (_vonBonFights.TryGetValue(RoomKey(m.Map), out var vb) && (vb.BossUid == m.Uid || vb.SoulUid == m.Uid))
        || (_queenFights.TryGetValue(m.Map, out var qf) && qf.IsOwnedMobUid(m.Uid))
        || (_vellumFights.TryGetValue(m.Map, out var vf) && vf.IsOwnedMobUid(m.Uid))
        || (_cygnusFights.TryGetValue(m.Map, out var cf) && cf.IsBossUid(m.Uid))
        || (_pnoFights.TryGetValue(m.Map, out var pnf) && pnf.IsOwnedMobUid(m.Uid))
        || (_cpbFights.TryGetValue(RoomKey(m.Map), out var cpbf) && cpbf.IsOwnedMobUid(m.Uid))
        || (_cpapFights.TryGetValue(m.Map, out var cpapf) && cpapf.IsOwnedMobUid(m.Uid))
        || (_golluxFights.TryGetValue(m.Map, out var gf) && (gf.BossUid == m.Uid || gf.VeilstoneUids.Contains(m.Uid)));

    // A summon whose time is over goes (its pool has the same time and ended in the zones step before).
    private void SummonEnds(LiveSummon s)
    {
        var u = s.Unit;
        foreach (var part in s.Owner.Components.OfType<ISummonPart>()) part.Leaves(true);
        Events.Raise(new SummonEvent(u.Uid, u.Skill, u.Map, u.X, u.Y, 0, 0, true));
    }

    // A pool blast whose chain wait is over: the pool blows up (the pools it sets off blow one chain wait later).
    internal void BlastDue(PoolBlast b)
    {
        foreach (var h in b.Pools.Explode(b.Index, b.Attacker, false)) _strikes.Add((h, b.Attacker));
    }

    // One mob's DoT ticks that came due in the steps before (the DoT skills that came on or ran out tell everyone; a kill takes the mob out, and the dead mob takes no more ticks).
    private void DotPass(Mob m)
    {
        FlushDots(m);
        foreach (var dot in m.Statuses.TakeDue())
        {
            foreach (var h in DotTick(m, dot)) _strikes.Add((h, dot.Attacker)); // one hit for each segment of the tick
            if (m.Hp == 0) break;
        }
    }

    // A summon joins the Summons container: its object holds the SummonUnit (it runs the time), the LiveSummon and the parts the skill made (they step and clean up after the summon's own steps).
    internal void AddSummon(LiveSummon s, params Component[] parts)
    {
        s.Ended = SummonEnds;
        var body = new GameObject();
        body.Add(s.Unit);
        body.Add(s);
        foreach (var part in parts) body.Add(part);
        _summons.Add(body);
    }

    // A caster has one summon of a skill: a new cast takes the old one away.
    internal void RemoveSummonsOf(int attacker, int skill)
    {
        foreach (var old in _summons.Live<LiveSummon>().Reverse().ToList())
            if (old.Unit.Attacker == attacker && old.Unit.Skill == skill) RemoveSummon(old);
    }

    // The summon of a skill that a caster has up (null: none).
    internal LiveSummon? SummonOf(int attacker, int skill) =>
        _summons.Live<LiveSummon>().FirstOrDefault(s => s.Unit.Attacker == attacker && s.Unit.Skill == skill);

    // The balls of one caster that are still in the air vanish with no damage (the caster left the game or changed map).
    public void CancelBalls(int attacker)
    {
        foreach (var p in _casts.Live<CastWait>().Where(p => p.Attacker == attacker).ToList()) _casts.Remove(p);
        foreach (var p in _casts.Live<OrbPerch>().Where(p => p.Attacker == attacker).ToList()) _casts.Remove(p); // and so do its orbs that wait for a mob
        foreach (var m in _meteors.Live<MeteorFall>().Where(m => m.Attacker == attacker).ToList()) _meteors.Remove(m); // and so do its meteors that are still falling
        foreach (var p in _casts.Live<ChainPoison>().Where(p => p.Attacker == attacker).ToList()) p.Cancel(); // and the poison of its Poison Chain goes off the mobs
    }

    // The zones of one caster vanish with the caster too (it left the game or the map): every client on the map is told to take them away.
    public void CancelZones(int attacker)
    {
        var live = _zones.Live<LiveZone>().ToList();
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var z = live[i].Zone;
            if (z.Attacker != attacker) continue;
            Events.Raise(new ZoneEvent(z.Uid, live[i].Cast.Wz.SkillId, z.Map, z.FullLeft, z.FullRight, z.OriginY, 0, 0, true));
            _zones.Remove(live[i]);
        }
    }

    // The summons of one caster vanish with the caster too (and the pools they made): every client on the map is told to take them away. keepFollowers: the summons that follow their owner stay
    // (the owner changed map: they come after him, see IfritBrain); the others (the totem) still go.
    public void CancelSummons(int attacker, bool keepFollowers = false)
    {
        foreach (var s in _summons.Live<LiveSummon>().Reverse().ToList())
            if (s.Unit.Attacker == attacker && !(keepFollowers && s.Wz.Follows)) RemoveSummon(s);
    }

    // The player died (or lives again). Dead: the summons that stand on the map (the totem and its pools) are taken away for good (they never come back), and the ones that follow the player (Ifrit)
    // hide on their next step (their time runs on: they come back when the player lives again, if the time has not run out).
    public void SetDead(int attacker, bool dead)
    {
        Players.SetDead(attacker, dead);
        if (dead)
        {
            Players.SetPierreHat(attacker, BossRules.HatNone);
            CancelSummons(attacker, keepFollowers: true);
        }
    }

    // The owner of a summon that follows him went into another world (into a boss room or out of it): the summon goes over with the time it has left, and its next step there
    // takes it to his map (IfritBrain). Call it after CancelSummons(keepFollowers: true): what is left of his are the followers.
    public void HandOverFollowers(int attacker, MobWorld to)
    {
        foreach (var s in _summons.Live<LiveSummon>().Where(s => s.Unit.Attacker == attacker).ToList())
        {
            Events.Raise(new SummonEvent(s.Unit.Uid, s.Unit.Skill, s.Unit.Map, s.Unit.X, s.Unit.Y, 0, 0, true));
            _summons.Remove(s);
            s.Owner.Dead = false;
            s.Ended = to.SummonEnds;
            s.Owner.Get<IfritBrain>()!.World = to;
            to._summons.Add(s.Owner);
        }
    }

    private void RemoveSummon(LiveSummon s)
    {
        foreach (var part in s.Owner.Components.OfType<ISummonPart>()) part.Leaves(false);
        Events.Raise(new SummonEvent(s.Unit.Uid, s.Unit.Skill, s.Unit.Map, s.Unit.X, s.Unit.Y, 0, 0, true));
        _summons.Remove(s);
    }

    // The summons that stand on one map, for clients entering it (the time they have left; one still waiting keeps its wait; a hidden one is not shown).
    public List<SummonEvent> SummonsOn(int map) =>
        _summons.Live<LiveSummon>().Where(s => s.Unit.Map == map && !s.Unit.Hidden).Select(s => new SummonEvent(s.Unit.Uid, s.Unit.Skill, map, s.Unit.X, s.Unit.Y, s.Unit.MsLeft, s.Unit.WaitMs, false, s.Unit.Attacker, s.Unit.AgeMs)).ToList();

    // Pools that blew up since the last call (the caller broadcasts them to the map).
    public List<PoolBlastEvent> TakePoolBlasts() => Events.Take<PoolBlastEvent>();

    // Where Ifrit is and what it does, since the last call (the caller broadcasts them to the map).
    public List<SummonActEvent> TakeSummonActs() => Events.Take<SummonActEvent>();

    // Summons started or taken away since the last call (the caller broadcasts them to the map).
    public List<SummonEvent> TakeSummons() => Events.Take<SummonEvent>();

    // The zones that run on one map, for clients entering it (the time they have left; one still waiting keeps its wait).
    public List<ZoneEvent> ZonesOn(int map)
    {
        var list = new List<ZoneEvent>();
        foreach (var z in _zones.Live<LiveZone>())
            if (z.Zone.Map == map)
                list.Add(new ZoneEvent(z.Zone.Uid, z.Cast.Wz.SkillId, map, z.Zone.FullLeft, z.Zone.FullRight, z.Zone.OriginY, z.Zone.MsLeft, z.Zone.WaitMs, false, z.Zone.OriginX, z.Zone.StepMs, z.Zone.AgeMs, z.Cast.Attacker));
        return list;
    }

    // Zones started or taken away since the last call (the caller broadcasts them to the map).
    public List<ZoneEvent> TakeZones() => Events.Take<ZoneEvent>();

    // The mists a Mist Eruption cast will blow up and their middles, since the last call (the caller broadcasts them to the map).
    public List<ZoneBlastEvent> TakeZoneBlasts() => Events.Take<ZoneBlastEvent>();

    // The meteors of Meteor Shower's passive that started to fall since the last call (the caller broadcasts them to the map).
    public List<MeteorDropEvent> TakeMeteorDrops() => Events.Take<MeteorDropEvent>();

    // The cooldowns a cast ended early since the last call, with the player each belongs to (the caller tells only that player).
    public List<(int attacker, int skill)> TakeCooldownResets() => Events.Take<CooldownResetEvent>().ConvertAll(e => (e.Owner, e.Skill));

    // The cooldown cuts a cast ended early since the last call, with the player each belongs to (the caller tells only that player).
    public List<(int attacker, int skill, int ms)> TakeCooldownCuts() => Events.Take<CooldownCutEvent>().ConvertAll(e => (e.Owner, e.Skill, e.Ms));

    // The DoTs of one caster vanish with the caster: a disconnect, a map change or a cash-shop entry removes every
    // effect he put on a mob. It walks every live mob and removes the ones this source owns (a source stands on one map,
    // so only that map's mobs hold his DoTs, but the loop does not filter by map). His Empirical Knowledge marks go the
    // same way (he only ever sees his own).
    public void CancelDoTs(int attacker)
    {
        foreach (var m in _lives)
        {
            m.Statuses.RemoveDotsOf(attacker);
            m.Statuses.RemoveMarksOf(attacker);
            FlushMarks(m);
        }
    }

    // Elemental Drain: how many layers count near one point (the pipeline counts them for a hit; the server also asks once a tick,
    // to tell each caster the layers it displays). 0 when not learned (max 0).
    public int DrainLayers(int map, float x, float y, int max, int attacker) => _pipeline.DrainLayers(map, x, y, max, attacker);

    // The Empirical Knowledge stacks one attacker has on one mob (0 = none), for the client's own view and the shot staging.
    public int MarkStacks(int uid, int attacker)
    {
        foreach (var m in _lives)
            if (m.Uid == uid) return m.Statuses.MarkStacks(attacker);
        return 0;
    }

    // Every live mob has this many times its HP (shot staging: a pose that runs long needs mobs that live).
    public void MultiplyHp(int times)
    {
        foreach (var m in _lives)
        {
            m.MaxHp *= times;
            m.Hp *= times;
        }
    }

    // Every live mob of the map dies at once, with no drops and no grave (shot staging only: a pose that needs a kill; it sends no death event, so no network path may call it). Returns their uids.
    public List<int> Slay(int map)
    {
        var dead = _lives.Where(m => m.Map == map).ToList();
        foreach (var m in dead)
        {
            m.Hp = 0;
            _mobs.Remove(m);
        }
        return dead.Select(m => m.Uid).ToList();
    }

    // The running fight's planted body dies outright, with what its death does (shot staging).
    public void SlayBossBody(int map)
    {
        var body = _lives.Single(m => m.Uid == FightOf(map)!.BodyUid);
        _mobs.Remove(body);
        Bury(body, new Random(7), 0, Progression.Beginner);
    }

    // The running fight's standing arms die outright, with what their death does: the next tick clicks stage 2 (shot staging). Returns the arms' uids.
    public List<int> ForceBossStage2(int map)
    {
        var fight = FightOf(map)!;
        var arms = _lives.Where(m => m.Map == map && fight.ArmSlotOf(m.Uid) >= 0).ToList();
        foreach (var arm in arms)
        {
            _mobs.Remove(arm);
            Bury(arm, new Random(7), 0, Progression.Beginner);
        }
        return arms.Select(a => a.Uid).ToList();
    }

    // The running fight's body drops to the HP that clicks stage 3, on the next tick (shot staging).
    public void ForceBossStage3(int map)
    {
        var body = LiveByUid(FightOf(map)!.BodyUid)!;
        body.Hp = body.MaxHp / 5;
    }

    // Set one attacker's stacks on one mob outright (shot staging and tests): 0 clears them.
    public void SetMarkStacks(int uid, int attacker, int stacks, int timeMs)
    {
        foreach (var m in _lives)
            if (m.Uid == uid) { m.Statuses.SetMark(attacker, stacks, timeMs); FlushMarks(m); return; }
    }

    // The mark changes since the last call, to send to the owning client only (attack, uid, new stacks).
    public IReadOnlyList<(int attacker, int uid, int stacks)> TakeMarkChanges() => Events.Take<MarkEvent>().ConvertAll(e => (e.Owner, e.Uid, e.Stacks));

    // The DoT skills that came on a mob or left it since the last call (uid, skill, on), to send to everyone.
    public IReadOnlyList<(int uid, int skill, bool on)> TakeDotChanges() => Events.Take<MobDotEvent>().ConvertAll(e => (e.Uid, e.Skill, e.On));

    // The DoT skills on each live mob of a map (uid, skill), for a client that enters it.
    public List<(int uid, int skill)> DotsOn(int map)
    {
        var list = new List<(int, int)>();
        foreach (var m in _lives)
            if (m.Map == map)
                foreach (int skill in m.Statuses.DotSkills()) list.Add((m.Uid, skill));
        return list;
    }

    // The skills that have a DoT on one mob now, for the client's own view of a local world and the shot staging.
    public IReadOnlyList<int> DotSkills(int uid)
    {
        foreach (var m in _lives)
            if (m.Uid == uid) return m.Statuses.DotSkills();
        return Array.Empty<int>();
    }

    // The number of one status on one mob (0 when it does not have it), for the unit tests: a stun's value is the skill, a slow's the cut percent.
    public double StatusValue(int uid, MobStatusKind kind)
    {
        foreach (var m in _lives)
            if (m.Uid == uid) return m.Statuses.Value(kind);
        return 0;
    }

    // Drops the mark and DoT changes nobody reads (a local world, a shot, the cash shop: the client shows its own stacks and the DoT icons from the world
    // directly, so the queues would only grow).
    public void DiscardChangeQueues()
    {
        Events.Discard<MarkEvent>();
        Events.Discard<MobDotEvent>();
    }

    // Balls thrown by the casts since the last call (the caller broadcasts them to the map).
    public List<BallEvent> TakeLaunches() => Events.Take<BallEvent>();

    // The orbs sent off by the casts since the last call (one event for the orbs of a cast).
    public List<OrbEvent> TakeOrbs() => Events.Take<OrbEvent>();

    // The orbs that came up and wait for a mob, since the last call (one event for the orbs of a cast).
    public List<OrbSpawnEvent> TakeOrbSpawns() => Events.Take<OrbSpawnEvent>();

    // The events of these types raised since the last call, type by type in the order given, oldest first inside a type (a local world and the shots apply them through the client's EventRouter; the
    // server takes them in the GameServer).
    public List<IWorldEvent> TakeEvents(IEnumerable<Type> order) => order.SelectMany(type => Events.Take(type)).ToList();

    // Kill drops waiting for broadcast (the judge fills it, the caller drains it).
    public List<Drop> TakeDrops() => Events.Take<Drop>();

    // One pickup: the drop must exist, sit on the taker's map, and be near.
    // Null means no (gone, far, or another map): the client just misses.
    public Drop? Pickup(int uid, int map, float x, float y)
    {
        foreach (var d in _drops.Live<GroundDrop>())
        {
            if (d.Uid != uid) continue;
            if (d.Map != map || Math.Abs(x - d.X) > PickDx || Math.Abs(y - d.Y) > PickDy)
                return null;
            _drops.Remove(d);
            return new Drop(d.Uid, d.Map, d.X, d.Y, d.Kind, d.Id, d.Count, d.Amount, d.FromX, d.FromY, true, d.Tab, d.State, d.OwnerId);
        }
        return null;
    }

    // One pet's pickup: the same check with the pet's view as the centre and its own (widest legal) box, and only for a monster drop
    // owned by that player. The server is told no set or pet slot, so it judges the largest box the client may use.
    public Drop? PickupPet(int uid, int map, float petX, float petY, int owner)
    {
        foreach (var d in _drops.Live<GroundDrop>())
        {
            if (d.Uid != uid) continue;
            if (PapulatusData.IsInstantPickupItem(d.Id) || d.Map != map || !PetPickup.Mine(d.OwnerId, owner) || !PetPickup.Inside(petX, petY, d.X, d.Y, true))
                return null;
            _drops.Remove(d);
            return new Drop(d.Uid, d.Map, d.X, d.Y, d.Kind, d.Id, d.Count, d.Amount, d.FromX, d.FromY, true, d.Tab, d.State, d.OwnerId);
        }
        return null;
    }

    // One player-dropped item or meso pile at the player's feet. The map must
    // already be loaded (a State entered it); tab is the bag it came from
    // ("" for mesos), the icon pops from the feet and lands on the ground below.
    // The caller broadcasts the returned Drop.
    public Drop DropItem(int map, float x, float y, string tab, int kind, int id, int count, long amount = 0, byte[]? state = null)
    {
        var data = _maps[map];
        return AddDrop(data, map, x, y, x, y, tab, kind, id, count, amount, state);
    }

    // The altar sacrifice (today only the Chaos Zakum altar): a drop of the reactor's own
    // item out of the ETC bag, exactly the event count, with the sender's feet inside the
    // event box, on a map whose altar has not fired yet, is consumed and fires the altar.
    // Anything else is an ordinary drop and nothing is eaten. Firing only marks the map:
    // bringing the boss in is the boss fight's job, which reads the mark. The net caller
    // holds its lock across this call, so two drops in one beat cannot both fire it. The
    // mark is cleared at exactly one place: when the map's boss room closes (TickRooms) —
    // one boss per room (user 2026-12-23), so after the fight the altar stays used. Three
    // preconditions keep a hit from locking the altar forever (without them the body could
    // never stand, so never die): the map must carry a BossMobId; the
    // body's fixedPos must have ground below it — the same GroundBelow check
    // BossArrives makes before planting (there it throws; here a hit with no ground
    // is refused before the mark is written, and the drop lands ordinary); and the boss's
    // mob data must read — trial _assets.Mob calls, the same ones the fight plants
    // from: the body, the eight arms, each arm's petrified revive target, and the
    // five statue ids (T-20261220213447's review: a fight-set file missing later
    // must not eat the Eye now and then throw mid-fight; cached, so a good read
    // costs nothing at summon time; Mob() only throws for data-file trouble:
    // missing file, broken JSON, bad numbers, so those failures refuse the hit
    // too, while the fight's own plants keep throwing for direct callers).
    public bool TryAltarSacrifice(int map, float x, float y, string tab, int itemId, int count)
    {
        if (map == PapulatusData.BattleMap)
            return TryTriggerPapulatusReactor(map, x, y, tab, itemId, count);
        if (map == GolluxData.HeadMap || _altarSummoned.Contains(map) || _maps[map].Info.BossMobId == 0) return false;
        foreach (var r in _maps[map].Reactors)
        {
            if (tab != "etc" || itemId != r.ItemId || count != r.Count || !r.Contains(x, y)) continue;
            if (SceneMath.GroundBelow(_maps[map].Footholds, BodyFixedX, BodyFixedY) == null) return false;
            try
            {
                _assets.Mob(_maps[map].Info.BossMobId);
                foreach (int id in ArmMobIds)
                {
                    var arm = _assets.Mob(id);
                    _assets.Mob(arm.Revive); // its petrified regen mob (Mob(0) throws when the arm names none)
                }
                foreach (int id in StatueMobIds)
                {
                    var statue = _assets.Mob(id);
                    _assets.Minion(id);
                    if (statue.ReviveCount > 0) // what it splits into (8800115 -> 8800116)
                    {
                        _assets.Mob(statue.Revive);
                        _assets.Minion(statue.Revive);
                    }
                }
                _assets.Mob(BossFight.FlameMobId);
                _assets.Mob(_assets.Mob(BossFight.FlameMobId).Revive); // the flame's second stage (8800120)
                _assets.Mob(StoneWallMobId);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException) { return false; }
            _altarSummoned.Add(map);
            return true;
        }
        return false;
    }

    // Whether this map's altar sacrifice already fired (the trigger point the boss fight reads).
    // Callers must read it under the same lock OnDropItem holds while calling
    // TryAltarSacrifice: the set is written under that lock, so a read racing a write
    // without it is undefined behaviour.
    public bool AltarSummoned(int map) => _altarSummoned.Contains(map);

    // How long the altar waits before the body is planted (user decision 2026-12-21,
    // shortened to 1 s 2026-12-21 by T-20261221230603: the Eye fades on the ground 1 s,
    // then the boss fades in; WZ has no delay field, so this is an implementation
    // value, not a WZ number. The clients run the same 1 s fades from the same beat.)
    private const int BossAppearMs = 1000;

    // Chaos Zakum's fight set (T-20261220213447): the eight arms 8800103..8800110 and
    // the body's MobSkill 201/172 statue list (8800111..8800115, twice each). WZ gives
    // no spawn points for either (201/172 has no fixedPos): the statues appear at the
    // offsets below from the body — the project's places, not WZ's.
    private static readonly int[] ArmMobIds = { 8800103, 8800104, 8800105, 8800106, 8800107, 8800108, 8800109, 8800110 };
    // Where the body and its eight arms are planted: WZ MobSkill 201/164..171's fixedPos, a map-absolute point (the video's body stands there too). The body
    // lands on the ground under it; the altar reactor itself is at x 10.
    private const int BodyFixedX = -10;
    private const int BodyFixedY = 60;

    // The arms' places (T-20261222174839, replacing the T-20261222101454 offsets):
    // per arm, the origin's offset from the body origin and the way its feet
    // face. All eight offsets are ZERO — that is the WZ reading, not a computed
    // value: MobSkill 201/164..171 all carry fixedPos (-10, 60), a MAP-ABSOLUTE
    // summon point (user-verified 2026-12-22 against Siwu P1's four-corner
    // absolute positions), so the eight arms and the body are planted at the
    // one origin (BodyFixedX/Y) and land on the same ground. Every visible
    // difference between the arms (left/right mirroring through the rig roots'
    // flipX groups, the four shoulder tiers) is baked into each arm's Spine
    // rig, so the server only records the facing group: left 8800103-106
    // false, right 8800107-110 true (the Spawn facing is which way the feet
    // point — see GameMobs.ApplySpawn).
    private static readonly (float Dx, float Up, bool FacingRight)[] ArmPlaces =
    {
        (0, 0, false), (0, 0, false), (0, 0, false), (0, 0, false),
        (0, 0, true), (0, 0, true), (0, 0, true), (0, 0, true),
    };
    private static readonly int[] StatueMobIds = { 8800111, 8800111, 8800112, 8800112, 8800113, 8800113, 8800114, 8800114, 8800115, 8800115 };
    // Where each summon appears, x from the body: a cluster in front of it (they draw over it). The flyers hang StatueFlyUp over
    // the ground, the walking Chaos Boogie stands on it. Placed by eye from the video (user 2026-12-23): WZ lists no fixedPos for 201/172.
    // In StatueMobIds' order: the two big blue Opachu in the middle, the brown ones in pairs on both sides of them (as in the video).
    private static readonly float[] StatueOffsets = { -100, 100, -175, 175, -125, 125, -75, 75, -25, 25 };
    private const float StatueFlyUp = 100;

    // The altar's boss body (the mark's reader, T-20261220213446): registers the fight
    // as awaiting its body (T-20261221213322: planted 1 s later, in Tick, so the Eye's
    // ground fade plays first and nobody can hit a body that is not on screen yet). On the
    // arrival tick Tick plants the map's BossMobId body at full HP on the ground under
    // the arms' fixedPos (BodyFixedX/Y), raises the stage-1 BossStateEvent and
    // puts the Spawn in that tick's spawns. The body does not walk: its Speed is 0, so
    // it neither wanders nor chases (its touch hurts nobody: its WZ bodyAttack is off). One fight
    // per map: while one runs — awaiting or arrived — this does nothing and returns
    // null. The eight arms arrive with the body on the arrival tick, at the body's
    // own origin (ArmPlaces, T-20261222174839).
    public Spawn? SummonBossBody(int map)
    {
        if (map == PapulatusData.BattleMap) return null; // Reactor 2201004 already spawned 8500020 orb
        if (_bossFights.ContainsKey(map)) return null;
        var data = _maps[map];
        int mobId = data.Info.BossMobId;
        if (mobId == 0 || data.Reactors.Count == 0) return null;
        _bossFights[map] = new BossFight(map, mobId, bodyUid: 0, armsAlive: 8, bodyMaxHp: 0, pendingMs: BossAppearMs);
        return null;
    }

    // The arrival tick of a pending fight: plant its body (the steps the summon used
    // to do at once), tell stage 1, and put the spawn in this tick's stream. The altar
    // judge already proved the ground and the mob data readable before the mark was
    // written; a direct caller who skipped the judge still hears it throw here.
    private void BossArrives(BossFight fight, List<Spawn> spawns)
    {
        var data = _maps[fight.Map];
        var ground = SceneMath.GroundBelow(data.Footholds, BodyFixedX, BodyFixedY)
            ?? throw new InvalidDataException($"map {fight.Map}: no ground under the fixedPos ({BodyFixedX},{BodyFixedY}) for the boss body");
        float y = SceneMath.FootholdY(ground, BodyFixedX);
        var body = Plant(_uids.NextMob(), fight.MobId, fight.Map, BodyFixedX, y, _assets.Mob(fight.MobId));
        body.Speed = 0;
        AddMob(body);
        fight.BodyArrives(body.Uid, body.MaxHp);
        Events.Raise(new BossStateEvent(fight.Map, fight.MobId, 1));
        spawns.Add(new Spawn(body.Uid, fight.MobId, fight.Map, body.X, body.Y, body.MaxHp, body.Hp));
        // The eight arms arrive with the body, on the same tick, at the body's
        // own origin (ArmPlaces all-zero, T-20261222174839): the rigs carry each
        // arm's place. Like the body they never walk (Speed 0; their data speed
        // is for the walk graph these statue arms never join). The opening spawn
        // plays no create (whether the original plays arm_create at the opening
        // is unverified, U5 — only the regeneration does, RegenArm).
        for (int i = 0; i < ArmMobIds.Length; i++)
        {
            var (dx, up, facing) = ArmPlaces[i];
            float ax = BodyFixedX + dx;
            float ay = y - up;
            var arm = Plant(_uids.NextMob(), ArmMobIds[i], fight.Map, ax, ay, _assets.Mob(ArmMobIds[i]));
            arm.Exp = 0; // a Chaos arm gives no EXP (wiki)
            arm.Speed = 0;
            arm.Rooted = true; // grounded now, but Rooted stays: Move's wander would flip FacingRight even at Speed 0, and the snapshot facing must stay the table facing (T-20261222174839)
            arm.FacingRight = facing;
            AddMob(arm);
            fight.ArmPlanted(i, arm.Uid, ax, ay);
            spawns.Add(new Spawn(arm.Uid, ArmMobIds[i], fight.Map, ax, ay, arm.MaxHp, arm.Hp, facing));
        }
    }

    // The running fight of a map, if any (the entry snapshot that tells a newcomer
    // the body's phase; the arms ticket reads Stage here too).
    public BossFight? FightOf(int map) => _bossFights.GetValueOrDefault(map);
    public GolluxFight? GolluxOf(int map) => _golluxFights.GetValueOrDefault(map);
    public GolluxJawAi? GolluxJawOf(int map) => _golluxJawAis.GetValueOrDefault(map);
    public GolluxEyeAi? GolluxEyeOf(int map) => _golluxEyeAis.GetValueOrDefault(map);
    public GolluxJewelAi? GolluxJewelOf(int map) => _golluxJewelAis.GetValueOrDefault(map);

    public void ClearGolluxBomb(int playerId, int map)
    {
        if (_golluxEyeAis.TryGetValue(map, out var eye) && eye.ClearPlayerBomb(map, playerId) is { } ev)
            Events.Raise(ev);
        if (CygnusFightOf(CygnusData.BattleMap) is { } cf && cf.Bombs.Remove(playerId))
            Events.Raise(new GolluxBombEvent(map, 0, playerId));
    }

    private byte GolluxBossFlags(GolluxFight g)
    {
        var boss = LiveByUid(g.BossUid);
        if (boss == null) return 0;
        byte flags = 0;
        if (boss.Statuses.Has(MobStatusKind.Reflect)) flags |= GolluxData.FlagReflect;
        if (boss.Statuses.Has(MobStatusKind.HardSkin)) flags |= GolluxData.FlagHardSkin;
        return flags;
    }

    private static int RoomKey(int map) => map switch
    {
        GolluxData.HeartMap => GolluxData.HeadMap,
        CraData.VonBonRealmMap => CraData.VonBonMap,
        CygnusData.BanishMap => CygnusData.BattleMap,
        PrincessNoData.WaitingMap => PrincessNoData.BattleMap,
        PinkBeanData.BanishMap => PinkBeanData.BattleMap,
        _ => map,
    };

    // The map is a boss battle map (info/BossMobId, Gollux heart transition 863010500, CRA battle/realm maps, Cygnus battle/banish maps, Princess No waiting/battle maps, or Chaos Pink Bean battle/banish maps): in a net game each entry runs in a room of its own.
    public bool IsBossBattleMap(int map)
    {
        if (map == GolluxData.HeartMap || map == CraData.VonBonRealmMap || CraData.IsBattleMap(map) || CygnusData.IsBattleOrBanishMap(map) || PrincessNoData.IsWaitingOrBattleMap(map) || PinkBeanData.IsBattleOrBanishMap(map) || map == PapulatusData.BattleMap) return true;
        EnterMap(map);
        return _maps[map].Info.BossMobId != 0;
    }

    // A player is on this map. On a boss battle map (info/BossMobId, Gollux heart 863010500, CRA battle/realm maps, Cygnus battle/banish maps, Princess No waiting/battle maps, or Chaos Pink Bean battle/banish maps) he is in its room, which the first one opens; null on any other map.
    // Heart 863010500 and Head 863010600 share one room keyed by HeadMap; Von Bon Realm 105200520 and Arena 105200510 share one room keyed by VonBonMap; Cygnus Banish 271040300 and Battle 271040100 share one room keyed by BattleMap; Princess No Waiting 811002000 and Battle 811000500 share one room keyed by BattleMap; Chaos Pink Bean Banish 270051200 and Battle 270051100 share one room keyed by BattleMap.
    public BossRoomState? JoinRoom(int map, int player)
    {
        if (map != GolluxData.HeartMap && map != CraData.VonBonRealmMap && !CraData.IsBattleMap(map) && !CygnusData.IsBattleOrBanishMap(map) && !PrincessNoData.IsWaitingOrBattleMap(map) && !PinkBeanData.IsBattleOrBanishMap(map) && map != PapulatusData.BattleMap && (!_maps.IsSpawned(map) || _maps[map].Info.BossMobId == 0)) return null;
        int key = RoomKey(map);
        if (!_rooms.TryGetValue(key, out var room))
        {
            int limit = key == GolluxData.HeadMap ? GolluxData.TotalTimeLimitMs
                : CraData.IsBattleMap(key) ? CraData.TimeLimitMs(key)
                : key == CygnusData.BattleMap ? CygnusData.TimeLimitMs
                : map == PrincessNoData.WaitingMap ? PrincessNoData.WaitingTimeLimitMs
                : key == PrincessNoData.BattleMap ? PrincessNoData.TimeLimitMs
                : key == PinkBeanData.BattleMap ? PinkBeanData.TimeLimitMs
                : key == PapulatusData.BattleMap ? PapulatusData.TimeLimitMs
                : BossRoomState.TimeLimitMs;
            _rooms[key] = room = new BossRoomState(limit, started: !RequireBossReady);
            if (map == GolluxData.HeadMap && !_golluxFights.ContainsKey(GolluxData.HeadMap))
                StartGolluxFight(GolluxData.HeadMap);
            else if (map == CraData.PierreMap && _maps.IsSpawned(map) && !_pierreFights.ContainsKey(CraData.PierreMap))
                StartPierreFight(CraData.PierreMap);
            else if (map == CygnusData.BattleMap && _maps.IsSpawned(map))
                StartCygnusFight(CygnusData.BattleMap);
            else if (map == PrincessNoData.BattleMap && _maps.IsSpawned(map))
                StartPrincessNoFight(PrincessNoData.BattleMap);
            else if (map == PinkBeanData.BattleMap && _maps.IsSpawned(map))
                StartPinkBeanFight(PinkBeanData.BattleMap);
            else if (map == PapulatusData.BattleMap)
                EnsurePapulatusFight(PapulatusData.BattleMap);
        }
        else if (room.Ended)
        {
            // Room already wiped or cleared: never respawn bosses while corpses/players wait to exit.
        }
        else if (map == GolluxData.HeadMap && !_golluxFights.ContainsKey(GolluxData.HeadMap))
        {
            room.ReadyWaitMs = 0;
            room.Started = !RequireBossReady;
            StartGolluxFight(GolluxData.HeadMap);
        }
        else if (map == CraData.PierreMap && _maps.IsSpawned(map) && !_pierreFights.ContainsKey(CraData.PierreMap))
        {
            room.ReadyWaitMs = 0;
            room.Started = !RequireBossReady;
            StartPierreFight(CraData.PierreMap);
        }
        else if (map == CygnusData.BattleMap && _maps.IsSpawned(map) && _cygnusBossUid == 0)
        {
            room.ReadyWaitMs = 0;
            room.Started = !RequireBossReady;
            StartCygnusFight(CygnusData.BattleMap);
        }
        else if (map == PrincessNoData.BattleMap && _maps.IsSpawned(map) && !_pnoFights.ContainsKey(PrincessNoData.BattleMap))
        {
            // Entering 5th floor from waiting room: reset timer to the full 30m battle clock and require fresh BossReady handshake.
            room.LeftMs = PrincessNoData.TimeLimitMs;
            room.ReadyWaitMs = 0;
            room.ReadyPlayers.Clear();
            room.Started = !RequireBossReady;
            StartPrincessNoFight(PrincessNoData.BattleMap);
        }
        else if (map == PinkBeanData.BattleMap && _maps.IsSpawned(map) && !_cpbFights.ContainsKey(PinkBeanData.BattleMap))
        {
            room.ReadyWaitMs = 0;
            room.Started = !RequireBossReady;
            StartPinkBeanFight(PinkBeanData.BattleMap);
        }
        else if (map == PapulatusData.BattleMap && !_cpapFights.ContainsKey(PapulatusData.BattleMap))
        {
            EnsurePapulatusFight(PapulatusData.BattleMap);
        }
        room.Deaths.TryAdd(player, key == CygnusData.BattleMap ? CygnusData.MaxDeaths : key == PrincessNoData.BattleMap ? PrincessNoData.MaxDeaths : key == PinkBeanData.BattleMap ? PinkBeanData.MaxDeaths : key == PapulatusData.BattleMap ? PapulatusData.MaxDeaths : BossRoomState.StartDeaths);
        return room;
    }

    public void MarkBossReady(int map, int player)
    {
        if (!_rooms.TryGetValue(RoomKey(map), out var room)) return;
        room.MarkReady(player);
    }

    public bool HasRoomMap(int map) => _rooms.ContainsKey(RoomKey(map));

    public void ExpectBossCallInRoom(int player)
    {
        foreach (var (map, room) in _rooms)
        {
            if (room.Started) continue;
            // Heart-only Gollux staging and Princess No waiting room have no fight yet; do not hold BossReady before battle entry.
            if (map == GolluxData.HeadMap && !_golluxFights.ContainsKey(map)) continue;
            if (map == PrincessNoData.BattleMap && !_pnoFights.ContainsKey(map)) continue;
            room.AwaitingCall.Add(player);
        }
    }

    public void DropAwaitingPlayer(int player)
    {
        foreach (var room in _rooms.Values)
            room.AwaitingCall.Remove(player);
    }

    public void ClearGolluxRoom()
    {
        int map = GolluxData.HeadMap;
        if (_golluxFights.Remove(map, out var g))
        {
            ClearGolluxVeilstones(g);
            var boss = LiveByUid(g.BossUid);
            if (boss != null) RemoveFightMob(boss);
        }
        _rooms.Remove(map);
        _golluxJawAis.Remove(map);
        _golluxEyeAis.Remove(map);
        _golluxJewelAis.Remove(map);
        foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map is GolluxData.HeartMap or GolluxData.HeadMap).ToList()) _drops.Remove(drop);
    }

    // A player died on this map. On a boss battle map that costs him one of his death counts, and the count is told at once (his popup goes by it).
    public void CountDeath(int map, int player)
    {
        int key = RoomKey(map);
        if (!_rooms.TryGetValue(key, out var room) || !room.Deaths.TryGetValue(player, out int left)) return;
        room.Deaths[player] = Math.Max(0, left - 1);
        var state = RoomState(key);
        Events.Raise(state);
        if (map != key)
            Events.Raise(state with { Map = map });
    }

    // The map's fight as a state event (stage 0 and no mob = none running).
    private BossStateEvent RoomState(int map)
    {
        if (_golluxFights.TryGetValue(map, out var g))
            return new(map, g.BossMobId, g.Phase, Stacks: g.Stacks, PhaseLeftMs: g.Phase == 3 ? g.P3LeftMs : 0, BossFlags: GolluxBossFlags(g));
        if (_pierreFights.TryGetValue(map, out var p))
            return new(map, p.PrimaryMobId, p.Phase);
        if (_vonBonFights.TryGetValue(RoomKey(map), out var vb))
            return new(map, CraData.VonBonBossMob, vb.Phase, BossFlags: vb.BossFlags);
        if (_queenFights.TryGetValue(map, out var q))
            return new(map, q.FaceMobId, q.Phase, BossFlags: CraData.QueenFlagReactorHidden);
        if (map == CraData.QueenMap && _queenReactorHits.TryGetValue(map, out int qHits) && qHits > 0)
            return new(map, 0, 0, BossFlags: CraData.QueenReactorFlags(hidden: false, state: qHits));
        if (_vellumFights.TryGetValue(map, out var v))
            return new(map, CraData.VellumBossMob, v.Phase, BossFlags: v.BossFlags);
        if (map == CygnusData.BattleMap && IsCygnusBossAlive)
            return new(map, CygnusData.BossMob, 1, BossFlags: _cygnusFights.TryGetValue(map, out var cf) ? cf.BossFlags : (byte)0);
        if (map == PrincessNoData.BattleMap && IsPrincessNoBossAlive)
            return new(map, PrincessNoData.BossMob, 1);
        if (PinkBeanData.IsBattleOrBanishMap(map) && _cpbFights.TryGetValue(RoomKey(map), out var cpbf) && cpbf.BossMobId != 0)
            return new(map, cpbf.BossMobId, cpbf.BossStage, BossFlags: cpbf.BossFlags);
        if (map == PapulatusData.BattleMap && _cpapFights.TryGetValue(map, out var cpapf))
            return new(map, cpapf.BossMobId, cpapf.BossStage, BossFlags: cpapf.BossFlags);
        return new(map, FightOf(map)?.MobId ?? 0, FightOf(map)?.Stage ?? 0);
    }

    // The map's state as this player is told it: with the room's time left, his own death count, and Gollux stacks / P3 timer.
    public BossStateEvent StateFor(BossStateEvent e, int player)
    {
        int key = RoomKey(e.Map);
        var room = _rooms.GetValueOrDefault(key);
        var gollux = _golluxFights.GetValueOrDefault(key);
        var vonBon = _vonBonFights.GetValueOrDefault(key);
        var queen = _queenFights.GetValueOrDefault(key);
        var vellum = _vellumFights.GetValueOrDefault(key);
        var cygnus = _cygnusFights.GetValueOrDefault(key);
        var cpb = _cpbFights.GetValueOrDefault(key);
        var cpap = _cpapFights.GetValueOrDefault(key);
        return e with
        {
            LeftMs = room?.LeftMs ?? 0,
            Deaths = room?.Deaths.GetValueOrDefault(player) ?? 0,
            Stacks = gollux?.Stacks ?? 0,
            PhaseLeftMs = gollux is { Phase: 3 } ? gollux.P3LeftMs : 0,
            BossFlags = gollux != null ? GolluxBossFlags(gollux) : vonBon != null ? vonBon.BossFlags : queen != null ? CraData.QueenFlagReactorHidden : key == CraData.QueenMap && _queenReactorHits.TryGetValue(key, out int qh) ? CraData.QueenReactorFlags(false, qh) : vellum != null ? vellum.BossFlags : cygnus != null ? cygnus.BossFlags : cpb != null ? cpb.BossFlags : cpap != null ? cpap.BossFlags : e.BossFlags,
        };
    }

    private void StartGolluxFight(int map)
    {
        var g = new GolluxFight(map);
        _golluxFights[map] = g;
        var boss = PlantGolluxPhaseMob(g, GolluxData.P1JawMob);
        g.BossUid = boss.Uid;
        _golluxJawAis[map] = new GolluxJawAi(_assets.MobData(GolluxData.P1JawMob), TryLoadMobSkills());
        FightSpawn(boss);
        Events.Raise(new BossStateEvent(map, g.BossMobId, g.Phase, Stacks: g.Stacks, PhaseLeftMs: 0));
    }

    private MobSkillTable? TryLoadMobSkills()
    {
        try { return _assets.MobSkills(); }
        catch (FileNotFoundException) { return null; }
    }

    private Mob PlantGolluxPhaseMob(GolluxFight g, int mobId)
    {
        var m = Plant(_uids.NextMob(), mobId, g.Map, GolluxData.BossX, GolluxData.BossY, _assets.Mob(mobId));
        m.Exp = 0;
        m.Speed = 0;
        m.Rooted = true;
        m.FacingRight = false;
        AddMob(m);
        return m;
    }

    private void ClearGolluxVeilstones(GolluxFight g)
    {
        foreach (int uid in g.VeilstoneUids.ToList())
        {
            var v = LiveByUid(uid);
            if (v != null) RemoveFightMob(v);
        }
        g.VeilstoneUids.Clear();
    }

    private void EndGolluxFight(GolluxFight g, bool failed)
    {
        if (_rooms.TryGetValue(g.Map, out var room)) room.Ended = true;
        ClearHazards(g.Map);
        if (failed) g.Fail();
        ClearGolluxVeilstones(g);
        var boss = LiveByUid(g.BossUid);
        if (boss != null) RemoveFightMob(boss);
        g.BossUid = 0;
        _golluxJawAis.Remove(g.Map);
        _golluxEyeAis.Remove(g.Map);
        _golluxJewelAis.Remove(g.Map);
        Events.Raise(new BossStateEvent(g.Map, 0, 0, Stacks: g.Stacks, PhaseLeftMs: 0));
    }

    public int RoomLeftMs(int map) => _rooms.TryGetValue(RoomKey(map), out var r) ? r.LeftMs : 0;

    private void RaiseGolluxRoomState(int headMap, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(headMap);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == GolluxData.HeartMap))
            Events.Raise(state with { Map = GolluxData.HeartMap });
    }

    private void RaiseCygnusRoomState(int battleMap, List<(int id, int map, float x, float y)> roomPlayers)
    {
        var state = RoomState(battleMap);
        Events.Raise(state);
        if (roomPlayers.Any(p => p.map == CygnusData.BanishMap))
            Events.Raise(state with { Map = CygnusData.BanishMap });
    }

    private void TickGollux(GolluxFight g, int ms, List<(int id, int map, float x, float y)> players, List<Move> moves, List<(Hit hit, int attacker)> strikes)
    {
        if (g.Phase is < 1 or > 3) return;
        if (RequireBossReady && (!_rooms.TryGetValue(g.Map, out var room) || !room.Started)) return;
        var here = players.Where(p => p.map == g.Map).ToList();
        var roomPlayers = _tickPlayers.Where(p => p.map is GolluxData.HeartMap or GolluxData.HeadMap).ToList();

        // P3 90-second timer always ticks once entered (even if players stepped back to Heart).
        if (g.Phase == 3)
        {
            int prevSec = g.P3LeftMs / 1000;
            if (g.TickP3(ms))
            {
                EndGolluxFight(g, failed: true);
                foreach (var p in roomPlayers) Events.Raise(new BossLeaveEvent(p.map, p.id));
                return;
            }
            if (g.P3LeftMs / 1000 != prevSec)
                RaiseGolluxRoomState(g.Map, roomPlayers);
        }

        if (!_onMap.Contains(g.Map)) return;

        // P1 Jaw (9390600) full WZ attack kit (purple gas, orange inhale+pull, Exclude, left/right hand smacks).
        if (g.Phase == 1 && _golluxJawAis.TryGetValue(g.Map, out var jawAi))
        {
            var boss = LiveByUid(g.BossUid);
            if (boss?.Statuses.Has(MobStatusKind.Bind) != true)
            {
                var res = jawAi.Tick(g.Map, g.BossUid, GolluxData.BossX, GolluxData.BossY, ms, here, bossAlive: boss != null,
                    isImmune: id => Players.IsDead(id) || Players.IsInvincible(id));
                if (res.StartedAction is { } act) Events.Raise(act);
                foreach (var h in res.Hits) Events.Raise(h);
                if (res.HealPct > 0 && boss != null)
                {
                    long heal = boss.MaxHp * res.HealPct / 100;
                    boss.Hp = Math.Min(boss.MaxHp, boss.Hp + heal);
                    strikes.Add((new Hit(boss.Uid, boss.Map, 0, boss.Hp, 0, 0, boss.MobId, false, Settle: true, MpGain: 0, Dot: true), -1));
                }
            }
        }
        // P2 Eyes (9390601) full WZ attack/skill kit (shockwave, Poison Gas FSM, ground explosions, ground shaker, upper/lower hands, 145/26 Reflect, 171/7 3s bomb).
        else if (g.Phase == 2 && _golluxEyeAis.TryGetValue(g.Map, out var eyeAi))
        {
            var boss = LiveByUid(g.BossUid);
            if (boss?.Statuses.Has(MobStatusKind.Bind) != true)
            {
                bool hadReflect = boss?.Statuses.Has(MobStatusKind.Reflect) == true;
                var res = eyeAi.Tick(g.Map, g.BossUid, GolluxData.BossX, GolluxData.BossY, boss?.Hp ?? 0, boss?.MaxHp ?? 0, ms, here,
                    bossAlive: boss != null, isImmune: id => Players.IsDead(id) || Players.IsInvincible(id));
                if (res.ReflectActivated && boss != null)
                    boss.Statuses.Add(MobStatusKind.Reflect, GolluxData.ReflectDamagePct, GolluxData.ReflectDurationMs);
                if (boss != null && hadReflect != boss.Statuses.Has(MobStatusKind.Reflect))
                    Events.Raise(RoomState(g.Map));
                if (res.StartedAction is { } act) Events.Raise(act);
                foreach (var w in res.Warnings) Events.Raise(w);
                foreach (var b in res.Bombs) Events.Raise(b);
                foreach (var h in res.Hits) Events.Raise(h);
            }
        }
        // P3 Jewel (9390602) full WZ attack/skill kit (weak shockwave PADamage=8500, 142/8 HARDSKIN at HP <= 10%).
        else if (g.Phase == 3 && _golluxJewelAis.TryGetValue(g.Map, out var jewelAi))
        {
            var boss = LiveByUid(g.BossUid);
            if (boss?.Statuses.Has(MobStatusKind.Bind) != true)
            {
                bool hadHardSkin = boss?.Statuses.Has(MobStatusKind.HardSkin) == true;
                var res = jewelAi.Tick(g.Map, g.BossUid, GolluxData.BossX, GolluxData.BossY, boss?.Hp ?? 0, boss?.MaxHp ?? 0, ms, here,
                    bossAlive: boss != null, hadHardSkin: hadHardSkin);
                if (res.HardSkinActivated && boss != null)
                    boss.Statuses.Add(MobStatusKind.HardSkin, GolluxData.HardSkinNonCritFactor, GolluxData.HardSkinDurationMs);
                if (boss != null && hadHardSkin != boss.Statuses.Has(MobStatusKind.HardSkin))
                    Events.Raise(RoomState(g.Map));
                if (res.StartedAction is { } act) Events.Raise(act);
                foreach (var h in res.Hits) Events.Raise(h);
            }
        }

        // Spawn Corrupted Veilstone Delta (9390623) on alternating sides toward x=0.
        if (g.TickSpawn(ms) is { } spawnX)
        {
            var v = Plant(_uids.NextMob(), GolluxData.VeilstoneHardMob, g.Map, spawnX, GolluxData.GroundY, _assets.Mob(GolluxData.VeilstoneHardMob));
            v.FacingRight = spawnX < 0;
            AddMob(v);
            g.VeilstoneUids.Add(v.Uid);
            FightSpawn(v, v.FacingRight);
        }

        // Drive live Veilstones toward center (x=0) at Mob.Speed px/s.
        foreach (int uid in g.VeilstoneUids.ToList())
        {
            var v = LiveByUid(uid);
            if (v == null) { g.VeilstoneUids.Remove(uid); continue; }
            if (v.Statuses.Has(MobStatusKind.Bind)) continue;
            float step = Math.Max(1f, v.Speed) * (ms / 1000f);
            int dir = v.X < 0 ? 1 : -1;
            v.FacingRight = dir > 0;
            v.X = Math.Abs(v.X) <= step ? 0 : v.X + dir * step;
            v.Y = GolluxData.GroundY;
            moves.Add(new Move(v.Uid, g.Map, v.X, v.Y, v.FacingRight));
            if (Math.Abs(v.X) <= GolluxData.CenterAbsorbHalfWidth)
            {
                g.VeilstoneUids.Remove(uid);
                RemoveFightMob(v);
                bool wipe = g.RecordCenterHit();
                Events.Raise(RoomState(g.Map));
                if (wipe)
                {
                    EndGolluxFight(g, failed: true);
                    foreach (var p in here)
                        Events.Raise(new FixedHurtEvent(g.Map, 100, p.id, IgnoreInvincible: true));
                    foreach (var p in roomPlayers)
                        Events.Raise(new BossLeaveEvent(p.map, p.id));
                    break;
                }
            }
        }
    }

    // The rooms, once a step. A room with no player on its map closes: the fight, the time, the death counts and what lies on the ground go, and the next one in finds a new room (user
    // decision 2026-12-23). Dead players still occupy the room until they leave. The time left is told each time it passes a whole second (the clients show
    // it as told). Who has to go back to the lobby is told each step until he has left: everyone when the time is up, and a player with no death left who is not
    // lying dead (he came back into the room that banished him).
    private void TickRooms(int ms, List<(int id, int map, float x, float y)> players)
    {
        foreach (var (map, room) in _rooms.ToList())
        {
            bool isGollux = map == GolluxData.HeadMap;
            bool isVonBon = map == CraData.VonBonMap;
            bool isCygnus = map == CygnusData.BattleMap;
            bool isPno = map == PrincessNoData.BattleMap;
            bool isCpb = map == PinkBeanData.BattleMap;
            bool isCpap = map == PapulatusData.BattleMap;
            var here = isGollux
                ? players.Where(p => p.map is GolluxData.HeartMap or GolluxData.HeadMap).ToList()
                : isVonBon
                    ? players.Where(p => p.map is CraData.VonBonMap or CraData.VonBonRealmMap).ToList()
                    : isCygnus
                        ? players.Where(p => p.map is CygnusData.BattleMap or CygnusData.BanishMap).ToList()
                        : isPno
                            ? players.Where(p => p.map is PrincessNoData.WaitingMap or PrincessNoData.BattleMap).ToList()
                            : isCpb
                                ? players.Where(p => p.map is PinkBeanData.BattleMap or PinkBeanData.BanishMap).ToList()
                                : players.Where(p => p.map == map).ToList();
            var battleHere = players.Where(p => p.map == map).ToList();
            if (here.Count == 0)
            {
                StopFight(map);
                if (isGollux)
                {
                    ClearGolluxRoom();
                }
                else
                {
                    if (_pierreFights.TryGetValue(map, out var deadP))
                        EndPierreFight(deadP, failed: true);
                    if (_vonBonFights.TryGetValue(map, out var deadVb))
                        EndVonBonFight(deadVb, failed: true);
                    if (_queenFights.TryGetValue(map, out var deadQ))
                        EndQueenFight(deadQ, failed: true);
                    if (_vellumFights.TryGetValue(map, out var deadV))
                        EndVellumFight(deadV, failed: true);
                    if (_cygnusFights.TryGetValue(map, out var deadC))
                        EndCygnusFight(deadC, failed: true);
                    if (_pnoFights.TryGetValue(map, out var deadPno))
                        EndPrincessNoFight(deadPno, failed: true);
                    if (isCygnus)
                    {
                        ClearHazards(CygnusData.BanishMap);
                        if (_cygnusBossUid != 0 && LiveByUid(_cygnusBossUid) is { } cyg) RemoveFightMob(cyg);
                        _cygnusBossUid = 0;
                    }
                    if (isPno)
                    {
                        ClearHazards(PrincessNoData.WaitingMap);
                        if (_pnoBossUid != 0 && LiveByUid(_pnoBossUid) is { } pno) RemoveFightMob(pno);
                        _pnoBossUid = 0;
                    }
                    if (isCpb)
                    {
                        if (_cpbFights.TryGetValue(map, out var deadCpb))
                            EndPinkBeanFight(deadCpb, failed: true);
                        else
                        {
                            ClearHazards(PinkBeanData.BanishMap);
                            ClearPinkBeanMobs();
                            Events.Raise(new BossStateEvent(map, 0, 0, BossFlags: 0));
                            Events.Raise(new BossStateEvent(PinkBeanData.BanishMap, 0, 0, BossFlags: 0));
                        }
                    }
                    if (isCpap && _cpapFights.TryGetValue(map, out var deadCpap))
                        EndPapulatusFight(deadCpap, failed: true);
                    _queenReactorHits.Remove(map);
                    _rooms.Remove(map);
                    _altarSummoned.Remove(map); // the next room may summon again
                    foreach (var drop in _drops.Live<GroundDrop>().Where(d => d.Map == map || (isCygnus && d.Map == CygnusData.BanishMap) || (isPno && d.Map == PrincessNoData.WaitingMap) || (isCpb && d.Map == PinkBeanData.BanishMap)).ToList()) _drops.Remove(drop); // nobody is there to be told
                }
                continue;
            }
            // Gollux heart-only staging: fight has not started until someone enters 863010600 (timer paused).
            if (isGollux && !_golluxFights.ContainsKey(map)) continue;
            // Princess No waiting room: 10m countdown ticks without waiting for BossReady handshake.
            bool skipReadyWait = isPno && !_pnoFights.ContainsKey(map);
            if (!room.Started && !skipReadyWait)
            {
                if (!RequireBossReady)
                {
                    room.Started = true;
                }
                else
                {
                    bool allReady = battleHere.Count > 0
                        && battleHere.All(p => room.ReadyPlayers.Contains(p.id))
                        && room.AwaitingCall.Count == 0;
                    if (allReady)
                    {
                        room.Started = true;
                    }
                    else
                    {
                        if (battleHere.Count > 0)
                        {
                            room.ReadyWaitMs += ms;
                            if (room.ReadyWaitMs >= BossRoomState.ReadyTimeoutMs)
                                room.Started = true;
                        }
                        if (!room.Started) continue;
                    }
                }
            }
            int second = room.LeftMs / 1000;
            room.LeftMs = Math.Max(0, room.LeftMs - ms);
            if (room.LeftMs / 1000 != second)
            {
                if (isGollux) RaiseGolluxRoomState(map, here);
                else if (isVonBon && _vonBonFights.TryGetValue(map, out var vbState)) RaiseVonBonState(vbState, here);
                else if (isCygnus) RaiseCygnusRoomState(map, here);
                else if (isPno) RaisePrincessNoRoomState(map, here);
                else if (isCpb) RaisePinkBeanRoomState(map, here);
                else Events.Raise(RoomState(map));
            }
            if ((isPno || isCpb || isCpap) && room.LeftMs == 0)
                room.Ended = true;
            foreach (var p in here)
                if (room.LeftMs == 0 || (room.Deaths.TryGetValue(p.id, out int d) && d == 0 && !Players.IsDead(p.id)))
                    Events.Raise(new BossLeaveEvent(p.map, p.id));
        }
    }

    // A map's running fight ends with its body still standing: the body goes too.
    private void StopFight(int map)
    {
        ClearHazards(map);
        if (FightOf(map) is not { } fight) return;
        var body = _lives.FirstOrDefault(m => m.Uid == fight.BodyUid); // none while the body is still awaited
        EndFight(fight);
        if (body != null) RemoveFightMob(body);
    }

    // A fight is over (its body died or its room closed). The altar stays used: only a new room summons again (TickRooms).
    // Stage 0 is told, the side platforms go down, and the fight's arms, regens, statues, flame and wall go. The body is the caller's.
    private void EndFight(BossFight fight)
    {
        if (_rooms.TryGetValue(fight.Map, out var room)) room.Ended = true;
        ClearHazards(fight.Map);
        _bossFights.Remove(fight.Map);
        Events.Raise(new BossStateEvent(fight.Map, fight.MobId, 0));
        Events.Raise(new BossPlatformsEvent(fight.Map, false));
        DropsFall(fight.Map);
        foreach (int uid in fight.FightUids())
        {
            var owned = LiveByUid(uid);
            if (owned != null) RemoveFightMob(owned);
        }
    }

    // One mob plays one of its actions once on every screen (T-20261222220524: the Zakum arms' slam "skill1" and clap "skill3"; the effects come with the action's
    // events). Picture only: what an attack does is judged apart (TickArmAttacks).
    public void PlayMobAction(int uid, string action, sbyte facing = 0)
    {
        LiveByUid(uid)?.Pose?.Play(action); // its box follows what the views will play
        Events.Raise(new MobActionEvent(uid, action, facing));
    }

    // A normal mob's blow that landed: the victim's client folds DEF and drains HP (and takes the slot's status, if any).
    internal void MobHurt(Mob m, int victim, long damage, PlayerStatus? status = null, int statusMs = 0) => _hurts.Add(new Hurt(victim, m.Uid, m.MobId, m.Map, damage, status, statusMs));

    // The picture of that action on the ground at (x, y), on every screen (T-20261222220533: the Zakum body's box and rocks). Picture only, as above.
    public void PlayAreaWarning(int uid, string action, float x, float y) => Events.Raise(new AreaWarningEvent(uid, action, x, y));

    // The hit box of a player standing at (x, y): every hurt is judged by it.
    internal CharaBox BoxOf(int id, float x, float y) => CharaBox.At(x, y, Players.IsProne(id));

    // The arms' grab, slam and clap (BossFight): the grabs go first; then the slams and claps that land now hit the players in their circles or rows, then a due wave or row starts.
    private void TickArmAttacks(BossFight fight)
    {
        bool Bound(int uid) => LiveByUid(uid)!.Statuses.Has(MobStatusKind.Bind);
        var living = _tickTargets.Where(p => p.map == fight.Map && !Players.IsDead(p.id)).Select(p => (p.id, BoxOf(p.id, p.x, p.y))).ToList();
        foreach (var step in fight.TickGrabs(living, Players.IsInvincible, Bound, Random.Shared))
        {
            if (step.Action != null) PlayMobAction(step.ArmUid, step.Action);
            if (step.Player == 0) continue;
            Events.Raise(new GrabEvent(fight.Map, step.Held ? step.ArmUid : 0, step.Player));
            if (step.Dies) Events.Raise(new FixedHurtEvent(fight.Map, 100, step.Player));
        }
        void Hit(Func<CharaBox, bool> inBox, int pct)
        {
            foreach (var p in _tickTargets)
                if (p.map == fight.Map && inBox(BoxOf(p.id, p.x, p.y)))
                    Events.Raise(new FixedHurtEvent(fight.Map, pct, p.id));
        }
        // The one in an arm's hand is judged like everyone else: a slam whose box does not reach his does not hurt him (user 2026-12-24).
        foreach (var (cx, cy) in fight.SlamHitsDue(Bound)) Hit(who => BossFight.InSlamBox(cx, cy, who), BossFight.SlamDamagePct);
        foreach (var (ax, ry) in fight.ClapHitsDue(Bound)) Hit(who => BossFight.InClapBox(ax, ry, who), BossFight.ClapDamagePct);
        foreach (int uid in fight.SlamWaveDue(Bound, Random.Shared)) PlayMobAction(uid, "skill1");
        if (fight.ClapDue(Bound, Random.Shared) is var arm and not 0) PlayMobAction(arm, "skill3");
    }

    // Stage 3's body moves (BossFight): the jump and its box, the dive, the falling rocks.
    private void TickBody(BossFight fight, int ms)
    {
        if (fight.Stage != 3) return;
        var body = LiveByUid(fight.BodyUid)!;
        var info = _maps[fight.Map].Info;
        var living = _tickTargets.Where(p => p.map == fight.Map && !Players.IsDead(p.id)).Select(p => p.x).ToList();
        void Hit(Func<CharaBox, bool> hit, int pct, PlayerStatus? status = null)
        {
            foreach (var p in _tickTargets)
                if (p.map == fight.Map && hit(BoxOf(p.id, p.x, p.y)))
                    Events.Raise(new FixedHurtEvent(fight.Map, pct, p.id, Status: status));
        }
        foreach (var step in fight.TickBody(ms, body.Statuses.Has(MobStatusKind.Bind), body.X, living, info.VrLeft, info.VrRight, Random.Shared))
        {
            switch (step.Kind)
            {
                case BossFight.BodyMoveKind.Jump:
                    PlayMobAction(body.Uid, "attack7");
                    PlayAreaWarning(body.Uid, "attack7", step.X, body.Y);
                    break;
                case BossFight.BodyMoveKind.Land: PlayMobAction(body.Uid, "attackAfter7"); break;
                case BossFight.BodyMoveKind.SlamHit:
                    Hit(who => !BossFight.InBodySlamBox(step.X, body.Y, who), BossFight.SlamBodyDamagePct); // safe with any part of him in the box (user 2026-12-24)
                    break;
                case BossFight.BodyMoveKind.JumpGivenUp: PlayMobAction(body.Uid, "stand"); break;
                case BossFight.BodyMoveKind.Dive: PlayMobAction(body.Uid, "attack9"); break;
                case BossFight.BodyMoveKind.Emerge:
                    body.X = step.X;
                    _moves.Add(new Move(body.Uid, body.Map, body.X, body.Y, body.FacingRight)); // the views hear the new place with the coming out
                    PlayMobAction(body.Uid, "skillAfter7");
                    break;
                case BossFight.BodyMoveKind.RockStart: PlayAreaWarning(body.Uid, "attack8", step.X, body.Y); break;
                case BossFight.BodyMoveKind.RockHit:
                    Hit(who => BossFight.InRockBox(step.X, body.Y, who), BossFight.RockDamagePct, PlayerStatus.Slow);
                    break;
            }
        }
        body.Untouchable = fight.BodyGone; // it never bumps (no WZ bodyAttack), under ground or not
    }

    // The ground flame burns everyone standing in it, not just one: each is told like of a touch of it (the client takes the share: MushTownGame.ApplyHurt).
    private void TickFlame(BossFight fight)
    {
        if (!fight.FlameJudgeDue()) return;
        var flame = LiveByUid(fight.FlameUid)!;
        foreach (var p in _tickTargets)
            if (p.map == fight.Map && BossFight.InFlameBox(flame.X, flame.Y, BoxOf(p.id, p.x, p.y)))
                _hurts.Add(new Hurt(p.id, flame.Uid, flame.MobId, flame.Map, flame.Touch));
    }

    // A fight mob's spawn/take rides this tick's stream inside Tick; between ticks
    // (a death can land outside one: a basic-attack strike) it rides the pending
    // lists the next Tick hands out (the _pendingSpawns pattern). A mob take is not a
    // drop take: it rides MobTakes (T-20261222110325), so a drop sharing the uid survives.
    private void FightSpawn(Mob m, bool facingRight = false, string firstAction = "", int elapsedMs = 0) =>
        (_inTick ? _spawns : _pendingSpawns).Add(new Spawn(m.Uid, m.MobId, m.Map, m.X, m.Y, m.MaxHp, m.Hp, facingRight, firstAction, elapsedMs));
    private void FightTake(Mob m) => (_inTick ? _mobTakes : _pendingMobTakes).Add((m.Uid, m.Map));

    private Mob? LiveByUid(int uid) => _lives.FirstOrDefault(m => m.Uid == uid);
    internal Mob? FindMob(int uid) => LiveByUid(uid);

    // One fight-owned mob leaves the world; the clients hear its take.
    private void RemoveFightMob(Mob m)
    {
        _mobs.Remove(m);
        FightTake(m);
    }

    // Stage 3 takes the arms (and their petrified regens) off the map. The statues
    // stay: only the arms let go at 20%.
    private void DespawnFightArms(BossFight fight)
    {
        for (int i = 0; i < fight.SlotCount; i++)
        {
            var arm = LiveByUid(fight.ArmUidOf(i));
            if (arm != null) RemoveFightMob(arm);
            var petrified = LiveByUid(fight.PetrifiedUidOf(i));
            if (petrified != null) RemoveFightMob(petrified);
        }
        fight.ClearArms();
    }

    // A downed arm's regen time came, or a charge brings it back (half HP): its petrified mob goes
    // and the arm stands again where it fell. The regeneration opens with the rig's regen
    // action (arm_create: the 2 s white-flash shaping) instead of the idle fade-in —
    // the Spawn's FirstAction carries it to every client (T-20261222101454).
    private void RegenArm(BossFight fight, int slot, int hpDivisor = 1)
    {
        var petrified = LiveByUid(fight.PetrifiedUidOf(slot));
        if (petrified != null) RemoveFightMob(petrified);
        var (x, y) = fight.ArmPlace(slot);
        var arm = Plant(_uids.NextMob(), ArmMobIds[slot], fight.Map, x, y, _assets.Mob(ArmMobIds[slot]));
        arm.Exp = 0;
        arm.Speed = 0;
        arm.Rooted = true;
        arm.FacingRight = ArmPlaces[slot].FacingRight;
        AddMob(arm);
        arm.MaxHp /= hpDivisor;
        arm.Hp = arm.MaxHp;
        fight.ArmRegenerated(slot, arm.Uid);
        arm.Pose?.Play("regen");
        FightSpawn(arm, arm.FacingRight, "regen");
    }

    // A charge starts (BossFight): the ten statues of MobSkill 201/172 (twice each)
    // appear in front of the body. The next charge brings ten more.
    private void SummonStatues(BossFight fight)
    {
        var data = _maps[fight.Map];
        var body = LiveByUid(fight.BodyUid) ?? throw new InvalidDataException("the statues' summon lost its body");
        for (int i = 0; i < StatueMobIds.Length; i++)
        {
            float sx = body.X + StatueOffsets[i];
            var ground = SceneMath.GroundBelow(data.Footholds, (int)sx, (int)body.Y)
                ?? throw new InvalidDataException($"map {fight.Map}: no ground under statue {StatueMobIds[i]} at x {sx}");
            float sy = SceneMath.FootholdY(ground, (int)sx);
            if (_assets.Mob(StatueMobIds[i]).Flies) sy -= StatueFlyUp;
            PlantStatue(fight, StatueMobIds[i], sx, sy);
        }
    }

    // One summon of the fight joins the world: it has no left-right chase limit (a walker still only hunts within ChaseDy in height), and the fight's end takes it.
    private void PlantStatue(BossFight fight, int mobId, float x, float y)
    {
        var statue = Plant(_uids.NextMob(), mobId, fight.Map, x, y, _assets.Mob(mobId));
        statue.Aggro = int.MaxValue;
        statue.FacingRight = false; // the frames face left; snapshots carry this facing
        AddMob(statue);
        var kit = _assets.Minion(mobId);
        if (kit.Moves.Count > 0) statue.Owner.Add(new MinionBrain { World = this, Mob = statue, Moves = kit.Moves });
        statue.SelfDestructHp = kit.Blast?.Hp ?? 0;
        fight.AddStatue(statue.Uid);
        FightSpawn(statue);
    }

    // Stage 2's Area Explosion (BossFight): a charge starts, its platforms go, it explodes.
    private void TickCharge(BossFight fight)
    {
        if (fight.ChargeDue())
        {
            foreach (int slot in fight.ChargeArmSlots(Random.Shared)) RegenArm(fight, slot, hpDivisor: 2);
            SummonStatues(fight);
            Events.Raise(new BossPlatformsEvent(fight.Map, true));
            PlayMobAction(fight.BodyUid, "attack4"); // the body's charge picture: its own events show the explosion
        }
        else if (fight.ChargePlatformsOver()) LowerPlatforms(fight.Map);
        else if (fight.ExplosionDue())
        {
            var body = LiveByUid(fight.BodyUid)!;
            foreach (var p in _tickTargets)
                if (p.map == fight.Map && BossFight.InExplosionBox(body.X, body.Y, BoxOf(p.id, p.x, p.y)))
                    Events.Raise(new FixedHurtEvent(fight.Map, BossFight.ExplosionDamagePct, p.id, Stun: true));
        }
    }

    // The Pachus that died (MinionKit): the blows that land now take their share from the players they reach and blind them.
    private void TickBlasts(BossFight fight)
    {
        foreach (var (blast, x, y, facingRight) in fight.BlastsDue())
            foreach (var p in _tickTargets)
                if (p.map == fight.Map && blast.Reaches(MinionKit.Seen(BoxOf(p.id, p.x, p.y), x, y, facingRight)))
                    Events.Raise(new FixedHurtEvent(fight.Map, blast.Pct, p.id, Status: Random.Shared.Next(100) < blast.Prop ? blast.Status : null, NormalMob: blast.NormalMob));
    }

    // MobSkill 110 (a Boogie's cast): every summon of its fight in the box, the caster too, does more body damage for a while; the body and the arms do not
    // (user 2026-12-25).
    internal void PowerUp(Mob caster, MobPowerUp power)
    {
        var fight = _bossFights[caster.Map];
        foreach (var m in _lives)
            if (m.Map == caster.Map && m.Hp > 0 && fight.IsStatue(m.Uid)
                && m.Overlaps(caster.X + power.LtX, caster.Y + power.LtY, caster.X + power.RbX, caster.Y + power.RbY))
            {
                m.PowerPct = power.Pct;
                m.PowerMs = power.Ms;
                Events.Raise(new MobPowerEvent(m.Uid, power.Ms, m == caster));
            }
    }

    // Stage 3 came during a charge: the body lets it go.
    private void CancelCharge(BossFight fight)
    {
        bool up = fight.PlatformsUp;
        fight.CancelCharge(); // first: the drops fall only once the fight's platforms are down
        if (up) LowerPlatforms(fight.Map);
        PlayMobAction(fight.BodyUid, "stand");
    }

    // The side platforms go, and the drops on them fall.
    private void LowerPlatforms(int map)
    {
        Events.Raise(new BossPlatformsEvent(map, false));
        DropsFall(map);
    }

    // The flame's and the wall's mobs: 201/162 summons 8800117 at its fixedPos
    // (-60, 70), a map-absolute point (the arms' reading), so the flame plants on the
    // ground under it; 201/175 has no fixedPos, so its wall plants at the summoning
    // body's ground spot (the engine's no-fixedPos place; where the official wall
    // stands is unverified — no WZ field says). Both never walk (Speed 0, like the
    // arms; their data speed is for a walk graph they never join) and no attack
    // can pick them, and none hurts by its own touch: the flame burns by TickFlame,
    // the invisible ones (the wall, 8800120) hurt nobody. The map's side platforms
    // stand while 8800117 stands, and in stage 2's charges.
    private const int FlameFixedX = -60;
    private const int FlameFixedY = 70;
    private const int StoneWallMobId = 8800118;

    private void SummonFlame(BossFight fight)
    {
        if (LiveByUid(fight.RevivedFlameUid) is { } old) RemoveFightMob(old); // the last flame's remnant makes way
        var data = _maps[fight.Map];
        var ground = SceneMath.GroundBelow(data.Footholds, FlameFixedX, FlameFixedY)
            ?? throw new InvalidDataException($"map {fight.Map}: no ground under the flame's fixedPos ({FlameFixedX},{FlameFixedY})");
        float y = SceneMath.FootholdY(ground, FlameFixedX);
        var flame = Plant(_uids.NextMob(), BossFight.FlameMobId, fight.Map, FlameFixedX, y, _assets.Mob(BossFight.FlameMobId));
        flame.Speed = 0;
        flame.Untouchable = true;
        flame.Harmless = true;
        flame.FacingRight = false; // as the views draw it, like the statues
        AddMob(flame);
        fight.FlamePlanted(flame.Uid);
        Events.Raise(new BossPlatformsEvent(fight.Map, true)); // the flame stands: the side platforms stand with it
        FightSpawn(flame);
    }

    // The flame goes (its time is over, or stage 1 is): the platforms go with it (but not into
    // stage 2, whose charge keeps them) and its WZ revive target takes its place.
    private void EndFlame(BossFight fight)
    {
        var flame = LiveByUid(fight.FlameUid) ?? throw new InvalidDataException("the standing flame is not in the world");
        RemoveFightMob(flame);
        int reviveId = _assets.Mob(flame.MobId).Revive;
        var revived = Plant(_uids.NextMob(), reviveId, flame.Map, flame.X, flame.Y, _assets.Mob(reviveId));
        revived.Speed = 0;
        revived.Untouchable = true;
        revived.Harmless = true;
        revived.FacingRight = false;
        AddMob(revived);
        fight.FlameEnded(revived.Uid);
        if (fight.Stage != 2) LowerPlatforms(fight.Map); // into stage 2 they stay up: its first charge starts on this same tick
        FightSpawn(revived);
    }

    private void SummonStoneWall(BossFight fight)
    {
        var body = LiveByUid(fight.BodyUid) ?? throw new InvalidDataException("the stone wall's summon lost its body");
        var wall = Plant(_uids.NextMob(), StoneWallMobId, fight.Map, body.X, body.Y, _assets.Mob(StoneWallMobId));
        wall.Speed = 0;
        wall.Untouchable = true;
        wall.Harmless = true;
        wall.FacingRight = false;
        AddMob(wall);
        fight.StoneWallPlanted(wall.Uid);
        FightSpawn(wall);
    }

    // One of the fight body's arms died: no grave, no ordinary drops — the arm's WZ
    // revive target (its petrified regen mob) takes its place at full HP, and the
    // fight starts the arm's way back (ArmDown here, settled after the HP sighting).
    private void ArmDownAndPetrify(BossFight fight, int slot, Mob arm)
    {
        fight.ArmDown(slot);
        int reviveId = _assets.Mob(arm.MobId).Revive;
        if (reviveId == 0)
            throw new InvalidDataException($"mob {arm.MobId} has no revive target for its petrified regen");
        var petrified = Plant(_uids.NextMob(), reviveId, arm.Map, arm.X, arm.Y, _assets.Mob(reviveId));
        petrified.Speed = 0;
        petrified.Untouchable = true; // an invisible placeholder for the regen
        petrified.Harmless = true;
        petrified.Rooted = true; // it waits at the shared origin until the regen brings the arm back (Rooted keeps its facing: see BossArrives)
        AddMob(petrified);
        fight.PetrifiedPlanted(slot, petrified.Uid);
        FightSpawn(petrified);
    }

    // Quest-scripted bonus lines per kill: (mob, attacker) -> extra payouts
    // (kind/id/count/amount, placed in the same row as table rolls). Null in
    // v1 (the bag holds no quest items yet); the hook stays so the first
    // scripted drop needs no rewire. attacker 0 is the local player.
    public Func<int, int, List<(int kind, int id, int count, long amount)>>? BonusDrops { get; set; }

    // One basic-attack swing at (x, y): every mob in reach takes one damage
    // roll, and the dead are removed. rng comes from the caller (tests pass a seed).
    // build is the attacker's combat stats (the server stores one per client). The swing is one attack of the hit pipeline (physical, one segment).
    public List<Hit> Strike(int map, float x, float y, bool facingRight, Random rng, Build build, int attacker = 0)
    {
        TryTriggerVonBonReactor(map, x, y);
        TryTriggerQueenReactor(map, x, y);
        TryTriggerVellumReactor(map, x, y);
        _pipeline.Prepare(build); // read the status numbers now, in the cast
        var targets = new List<Mob>();
        float left = facingRight ? x - BehindX : x - ReachX, right = facingRight ? x + ReachX : x + BehindX;
        foreach (var m in _targets.Reverse())
            if (m.Map == map && m.OverlapsFeet(left, y - ReachY, right, y + ReachY)) targets.Add(m);
        return _pipeline.Resolve(targets, new HitPipeline.Attack { Build = build, Rng = rng, Attacker = attacker, Map = map, CasterX = x, CasterY = y });
    }

    // Cast routing: damaging actives are judged, everything else (buffs) only relays its effect. Unknown ids
    // mean a foreign client. Files load once and cache like mob stats. A skill is a WZ skill (skill/wz/<id>.json);
    // it is a damage skill when its common has a damage line.
    public bool IsDamageSkill(int skill)
    {
        return IsWzDamage(_assets.KnownWz(skill));
    }

    // A passive that the client casts and the server judges like an active (SkillTraits.JudgedLikeActive: Teleport Mastery) is a damage skill too.
    private static bool IsWzDamage(WzSkillData wz) => (wz.Kind == WzSkillData.KindActive || Has(wz, SkillTraits.JudgedLikeActive)) && wz.Common.ContainsKey("damage");

    internal WzSkillData Wz(int skill) => _assets.Wz(skill);

    // One damaging skill cast at (x, y). pct is the cast-time damage pct (skill level folded in by the
    // caster); the attacker's +damage% adds on top.
    public List<Hit> SkillStrike(int map, float x, float y, bool facingRight, Random rng, Build build, int skill, int pct, int attacker = 0)
    {
        TryTriggerVonBonReactor(map, x, y);
        TryTriggerQueenReactor(map, x, y);
        TryTriggerVellumReactor(map, x, y);
        IsDamageSkill(skill); // loads and caches
        build = BoostSkill.Expand(build, Wz); // the numbers of the boost nodes, from the levels in the Build (the ticks and landings of this cast keep this Build)
        _pipeline.Prepare(build); // the status numbers are read now, in the cast (a ball lands later, in the tick loop)
        foreach (int id in ServerSkills.Default.Needs(build, skill)) Wz(id); // the nodes that a hit or a landing in the tick loop will use (the wall, the meteor, a mist): it must not read files
        return WzStrike(map, x, y, facingRight, rng, build, Wz(skill), pct, attacker);
    }

    // One WZ damage skill cast at (x, y). A skill with a ball (BallFrames) throws it: the ball appears at the body
    // action's attack frame, then flies to the end of the range ahead, or to the nearest mob ahead within range (its
    // body overlapping the box height) when the skill is rectBasedOnTarget (Energy Bolt). The damage lands only after
    // the attack-frame delay and the flight (the first tick after both, so a client never sees a number before the
    // explosion). The target is picked at the cast: the box stays where the ball was sent even if that mob moves or
    // dies on the way. The cast returns no hits for a ball; they come out of Tick. A skill with no ball judges with the
    // full lt..rb box on the caster (Flame Orb, Poison Breath), so it can hit a mob behind the caster: no target is picked
    // and no range is read, whatever the file's rectBasedOnTarget says. A skill with no
    // ball and a body action (AttackDelayMs) judges at the action's attack frame, on the first tick after it, from Tick like a ball
    // (the box stays where the caster cast it): the cast effect has reached its main part by then. A skill with no action judges at once.
    // A single-target skill (no lt/rb box in WZ, Flame Haze) throws a ball at the nearest mob ahead within its range at the cast and hits that one
    // when the ball arrives; with no mob ahead the ball flies the whole range and hits nothing (the range is horizontal, +-SingleTargetDy tall).
    private List<Hit> WzStrike(int map, float x, float y, bool facingRight, Random rng, Build build, WzSkillData wz, int pct, int attacker)
    {
        // Every number the damage needs is read here, in the cast, where a bad skill file fails the caster's call. A ball
        // lands later in the tick loop, which must not throw (it would end the loop for everyone).
        var element = wz.Element();
        // The DoT of the cast (dot, dotInterval, dotTime at max level), read here too: Tick must not read the WZ numbers.
        Dot? dot = MakeDot(wz, element, build, rng, map, attacker, x, y);
        // A skill with a rule of its own for the cast (a zone, a summon) takes it here and judges no box.
        var cast = new CastContext
        {
            World = this,
            Map = map,
            X = x,
            Y = y,
            FacingRight = facingRight,
            Rng = rng,
            Build = build,
            Wz = wz,
            Element = element,
            Pct = pct,
            Attacker = attacker,
            Dot = dot,
        };
        if (ServerSkills.Default.Find(wz.SkillId)?.OnCast(cast) == true)
            return new List<Hit>();
        int mobCount = wz.IsSingleTarget ? 1 : SkillBoost.TargetCount(build, wz.SkillId, (int)wz.Value("mobCount", build)); // a single-target skill (no lt/rb, Flame Haze) has no mobCount; a boost node and the Inner Ability add mobs
        int segments = (wz.Common.ContainsKey("attackCount") ? (int)wz.Value("attackCount", build) : 1) + SkillBoost.Get(build, wz.SkillId, SkillBoost.AttackCount); // no attackCount: one hit (Teleport Mastery); a hyper passive adds hits (Flame Sweep - Extra Strike)
        bool ball = wz.BallFrames.Count > 0; // a ball skill throws its art (Flame Haze too, once the exporter saves its ball)
        int attackDelay = wz.AttackDelayMs; // the ball appears when the body action reaches its attack frame
        // A skill with no ball judges with the full lt..rb box on the caster (Flame Orb, Poison Breath), on both sides: the
        // box is not moved onto a target and no range is read, so a mob behind the caster is hit too.
        if (!ball)
        {
            if (attackDelay <= 0) return WzHits(map, x, y, facingRight, rng, build, wz, element, mobCount, segments, pct, attacker, dot, x, y, cast.Picked);
            Wait(x, y, attackDelay + TickMs, cast.Picked);
            return new List<Hit>();
        }
        bool onTarget = wz.Info.GetValueOrDefault("rectBasedOnTarget") == "1";
        float range = wz.Reach(); // a ball reads the range: the end of the flight, or the search for a target
        Mob? first = null;
        if (wz.IsSingleTarget) // Flame Haze: no box, the nearest mob ahead within the range (picked at the cast, like the ball skills' onTarget)
            first = SingleTargetTargets(map, x, y, facingRight, wz).FirstOrDefault();
        else if (onTarget)
        {
            float left = facingRight ? x - BehindX : x - range, right = facingRight ? x + range : x + BehindX;
            foreach (var m in _targets)
            {
                if (m.Map != map || !m.Overlaps(left, y + wz.Vectors["lt"][1], right, y + wz.Vectors["rb"][1])) continue;
                if (first == null || Math.Abs(m.X - x) < Math.Abs(first.X - x)) first = m;
            }
        }
        // The explosion is at the mob body: the box's origin is under the middle of its hit box, at the box's bottom (without boxes: at its feet on the floor).
        float boxX = x + (facingRight ? range : -range), boxY = y, toX = boxX, toY = y - LaunchDy;
        if (first != null)
        {
            (toX, toY) = first.Aim;
            boxX = toX;
            boxY = first.AimBounds?.Bottom ?? FeetOnFloor(first);
        }
        float fromX = facingRight ? Math.Min(x + LaunchDx, toX) : Math.Max(x - LaunchDx, toX); // a mob right in front: the ball does not fly back
        float fromY = y - LaunchDy;
        Events.Raise(new BallEvent(wz.SkillId, map, fromX, fromY, toX, toY, attackDelay, attacker)); // the flight time is Projectile.FlightMs of the four numbers, the same rule on the client
        Wait(boxX, boxY, attackDelay + Projectile.FlightMs(fromX, fromY, toX, toY) + TickMs, targetUid: first?.Uid ?? -1); // -1: a single-target ball with no mob hit nothing
        return new List<Hit>();

        // The box (center bx, by) judges after msLeft, in Tick, with the numbers read above.
        void Wait(float bx, float by, int msLeft, List<LiveZone>? picked = null, int targetUid = 0) => _casts.Add(new CastWait
        {
            Map = map,
            X = bx,
            Y = by,
            CasterX = x,
            CasterY = y,
            FacingRight = facingRight,
            MsLeft = msLeft,
            Rng = rng,
            Build = build,
            Wz = wz,
            Element = element,
            MobCount = mobCount,
            Segments = segments,
            Pct = pct,
            Attacker = attacker,
            Dot = dot,
            Picked = picked,
            TargetUid = targetUid,
            Due = CastLands,
        });
    }

    // The DoT a cast of this skill puts on each mob it leaves alive (null: the skill has none): the WZ numbers at max level, the caster's snapshot, and the
    // place (x, y) it was cast at. The skills that name this skill in Modifies change its percent (Poison Mist's is the Mist Eruption passive's when the caster learned it).
    internal static Dot? MakeDot(WzSkillData wz, AttackElement element, Build build, Random rng, int map, int attacker, float x, float y) =>
        !wz.Common.ContainsKey("dot") ? null : new Dot
        {
            Skill = wz.SkillId,
            Attacker = attacker,
            Build = build,
            Pct = ServerSkills.Default.Modifiers(wz.SkillId).Aggregate((int)wz.Value("dot", build), (pct, m) => m.DotPct(build, pct)) + SkillBoost.Get(build, wz.SkillId, SkillBoost.Dot), // then the hyper passives' percent points
            NormalPct = NormalPctOf(wz, build),
            SkillList = wz.SkillList,
            Element = element,
            Rng = rng,
            Map = map,
            CasterX = x,
            CasterY = y,
            IntervalMs = (int)(wz.Value("dotInterval", build) * 1000),
            MsLeft = (int)((wz.Value("dotTime", build) + SkillBoost.Get(build, wz.SkillId, SkillBoost.DotTime)) * 1000 * (100 + build.DotTimePct) / 100), // the hyper passives' seconds first, then Burning Magic: a longer DoT
        };

    // The damage of one WZ cast whose box has its origin at (ox, oy): the mobs whose body overlaps the box lt..rb,
    // mirrored by facing (WzSkillData.Hits), taken nearest first, at most mobCount. Each takes attackCount separate rolls
    // (a hit each, so the numbers equal the segments). The mob loses the TOTAL of its segments once, and that total
    // decides its death (a drop and EXP once): a segment never kills the mob in the middle, so every segment keeps its
    // number. The first hit of the mob settles (Hit.Settle), the others only show.
    // The cast is one attack of the hit pipeline (HitPipeline, five steps, statuses first): the element comes from the skill; the mark of
    // Elemental Weakness, the Empirical Knowledge stack and the DoT of the skill (common dot, dotInterval, dotTime at max level; DotTick does the ticks)
    // are on the mob before the first segment is rolled. Elemental Drain, MP Eater, Element Amplification and Burning Magic are in HitPipeline too.
    // The WZ fields u, x and w of Energy Bolt are not read (their meaning is not known).
    private List<Hit> WzHits(int map, float ox, float oy, bool facingRight, Random rng, Build build, WzSkillData wz,
        AttackElement element, int mobCount, int segments, int pct, int attacker, Dot? dot, float casterX, float casterY, List<LiveZone>? picked = null, int targetUid = 0)
    {
        // A skill that judges its own way (Mist Eruption blows up its mists) takes the judge here: no box, no listeners.
        var behavior = ServerSkills.Default.Find(wz.SkillId);
        var own = behavior?.OnJudge(new CastContext
        {
            World = this,
            Map = map,
            X = casterX,
            Y = casterY,
            FacingRight = facingRight,
            Rng = rng,
            Build = build,
            Wz = wz,
            Element = element,
            Pct = pct,
            Attacker = attacker,
            Dot = dot,
            Picked = picked,
        });
        if (own != null) return own;
        List<Mob> chosen;
        List<Hit> hits;
        HitContext Ctx() => new HitContext
        {
            World = this,
            Wz = wz,
            NoHitTriggers = NoHitTriggers(wz),
            Element = element,
            Build = build,
            Rng = rng,
            Attacker = attacker,
            Map = map,
            CasterX = casterX,
            CasterY = casterY,
            Targets = chosen,
            OriginX = ox,
            OriginY = oy,
            FacingRight = facingRight,
            Hits = hits,
        };
        if (wz.IsSingleTarget) // no box (Flame Haze): the mob locked at the cast (TargetUid; -1 = no mob, so the filter is empty and nothing is hit)
        {
            chosen = _targets.Where(m => m.Uid == targetUid && m.Map == map).ToList(); // one that dived away since the cast is not hit
            hits = ResolveWz(chosen, map, rng, build, wz, element, segments, pct, attacker, dot, casterX, casterY);
        }
        else
        {
            bool wholeMap = Has(wz, SkillTraits.WholeMap); // a full-screen skill (Meteor Shower): every mob of the map is a candidate, not only the ones in lt..rb
            var candidates = new List<(float dist2, Mob m)>();
            foreach (var m in _targets)
            {
                float dx = m.X - ox, dy = m.Y - oy;
                if (m.Map == map && (wholeMap || wz.Hits(m, ox, oy, facingRight))) candidates.Add((dx * dx + dy * dy, m));
            }
            candidates.Sort((a, b) => a.dist2.CompareTo(b.dist2));
            chosen = candidates.Take(mobCount).Select(t => t.m).ToList();
            hits = ResolveWz(chosen, map, rng, build, wz, element, segments, pct, attacker, dot, casterX, casterY);
            // Here, not in ResolveWz: the box exists with no mob in it. The listeners of this stage (Creeping Toxin's pool blast) add their hits.
            Notify(HitStage.Judged, Ctx());
        }
        behavior?.AfterJudge(Ctx());
        return hits;
    }

    // The one mob a single-target skill hits (Flame Haze): the nearest ahead within the skill's range (WZ range at max level) on the map, at most
    // SingleTargetDy above or below the cast's feet (未核实: the leader's call on 2026-11-29), or none. WZ gives Flame Haze no lt/rb box.
    internal List<Mob> SingleTargetTargets(int map, float ox, float oy, bool facingRight, WzSkillData wz)
    {
        float range = wz.Reach();
        // -BehindX's 10px tolerance is the same rule as the ball skills' onTarget search: a mob on the caster or just behind still counts as ahead.
        float left = facingRight ? ox - BehindX : ox - range, right = facingRight ? ox + range : ox + BehindX;
        Mob? best = null;
        foreach (var m in _targets)
        {
            if (m.Map != map || !m.OverlapsFeet(left, oy - SingleTargetDy, right, oy + SingleTargetDy)) continue;
            if (best == null || Math.Abs(m.X - ox) < Math.Abs(best.X - ox)) best = m;
        }
        return best == null ? new List<Mob>() : new List<Mob> { best };
    }

    // One WZ cast on the chosen mobs: one attack of the hit pipeline (a skill hit and, with a dot, the DoT put on the mobs it leaves alive). A skill may stun or bind the mobs it hits (SkillBehavior.Stun, SkillBehavior.Bind).
    // A fire hit may start Ignite's wall (IgniteServer, a hit listener).
    internal List<Hit> ResolveWz(List<Mob> targets, int map, Random rng, Build build, WzSkillData wz, AttackElement element, int segments, int pct,
        int attacker, Dot? dot, float casterX, float casterY, Func<Mob, double>? finalPctOf = null, bool onItsOwn = false)
    {
        onItsOwn |= Has(wz, SkillTraits.SummonDamage) || Has(wz, SkillTraits.Toggle); // a switched-on skill (Inferno Aura) pulses by itself too
        var behavior = ServerSkills.Default.Find(wz.SkillId);
        var (stunProp, stunMs) = behavior?.Stun(wz) ?? (0, 0);
        var (bindProp, bindMs) = behavior?.Bind(wz) ?? (0, 0);
        var hits = _pipeline.Resolve(targets, new HitPipeline.Attack
        {
            Build = build,
            Rng = rng,
            Attacker = attacker,
            Skill = wz.SkillId,
            Pct = pct,
            Element = element,
            Segments = segments,
            Magic = true,
            Dot = dot,
            StunProp = stunProp,
            StunMs = stunMs,
            BindProp = bindProp,
            BindMs = bindMs,
            IedPct = wz.Common.ContainsKey("ignoreMobpdpR") ? (int)wz.Value("ignoreMobpdpR", build) : 0,
            SkillList = wz.SkillList,
            OnItsOwn = onItsOwn,
            FinalPctOf = finalPctOf,
            Map = map,
            CasterX = casterX,
            CasterY = casterY,
        });
        // What a hit sets off: the Resolved listeners in their fixed order (Ignite's wall, then Meteor Shower's passive). A skill with NoHitTriggers (Ifrit) sets off no meteor (see IfritTriggersIgnite for the wall).
        Notify(HitStage.Resolved, new HitContext
        {
            World = this,
            Wz = wz,
            NoHitTriggers = NoHitTriggers(wz),
            Element = element,
            Build = build,
            Rng = rng,
            Attacker = attacker,
            Map = map,
            CasterX = casterX,
            CasterY = casterY,
            Targets = targets,
            Hits = hits,
            OnItsOwn = onItsOwn,
        });
        return hits;
    }

    // Whether the skill has this trait in its main class.
    private static bool Has(WzSkillData wz, SkillTraits trait) => SkillRegistry.Default.Find(wz.SkillId)?.Traits.HasFlag(trait) == true;

    // Whether the hits of this skill set nothing off (SkillTraits.NoHitTriggers of its main class).
    private static bool NoHitTriggers(WzSkillData wz) => Has(wz, SkillTraits.NoHitTriggers);

    // The hit listeners of one stage run in their fixed order (ServerSkills).
    private static void Notify(HitStage stage, HitContext h)
    {
        foreach (var listener in ServerSkills.Default.Listeners(stage)) listener.OnHit(h);
    }

    // The damage % a skill adds against a mob that is not a boss (WZ nbdR, "Normal Enemy Damage"); 0 for a skill that has none.
    internal static int NormalPctOf(WzSkillData wz, Build build) => wz.Common.ContainsKey("nbdR") ? (int)wz.Value("nbdR", build) : 0;

    // A ground zone cast at the caster's feet (x, y): the WZ box lt..rb (mirrored by facing, like every box) with its origin on the caster's feet (not
    // on the ground below: a caster in the air has the box around him), fixed there for `time` seconds at max level, starting at the body action's attack
    // frame (the first tick after it, like a ball's landing). It is judged every tick: see ZoneTick. The clients get the zone as one event.
    // lifeMs is how long it stays and waitMs the time before it starts; mobCount caps the mobs it works on (0 = no cap).
    // A zone that spreads (stepMs > 0) starts as a line at x and widens to its box in steps (GroundZone.Spread: the caller sets StepPx and FirstMs); clipLeft and clipRight cut that box (the edges of a platform).
    // box: the lt and rb of the zone when the skill's WZ has none of its own (Poison Nova's clouds: NovaFlight.Bounds); it is mirrored by facing like the WZ one.
    // Returns the zone that was made.
    internal LiveZone StartZone(int map, float x, float y, bool facingRight, Random rng, Build build, WzSkillData wz, AttackElement element, int pct, int attacker, Dot? dot,
        int lifeMs, int waitMs, int mobCount, float clipLeft = float.NegativeInfinity, float clipRight = float.PositiveInfinity, int stepMs = 0, float reach = 0, (int[] Lt, int[] Rb)? box = null)
    {
        var lt = box?.Lt ?? wz.Vectors["lt"];
        var rb = box?.Rb ?? wz.Vectors["rb"];
        var zone = new GroundZone
        {
            Uid = _uids.NextZone(),
            Map = map,
            Attacker = attacker,
            Left = Math.Max(clipLeft, reach > 0 ? x - reach : facingRight ? x - rb[0] : x + lt[0]), // reach: a zone that spreads over this far to each side (instead of the box lt/rb)
            Right = Math.Min(clipRight, reach > 0 ? x + reach : facingRight ? x - lt[0] : x + rb[0]),
            Top = y + lt[1],
            Bottom = y + rb[1],
            OriginY = y,
            LifeMs = lifeMs,
            WaitMs = waitMs,
            OriginX = x,
            StepMs = stepMs,
        };
        zone.FullLeft = zone.Left;
        zone.FullRight = zone.Right;
        if (stepMs > 0) zone.Left = zone.Right = x;
        var live = _zones.Add(new LiveZone
        {
            Zone = zone,
            Cast = new CastWait { Wz = wz, Rng = rng, Build = build, Element = element, Pct = pct, Attacker = attacker, Dot = dot, MobCount = mobCount, CasterX = x, CasterY = y, Map = map },
            Judge = ZoneJudges,
        });
        Events.Raise(new ZoneEvent(zone.Uid, wz.SkillId, map, zone.FullLeft, zone.FullRight, y, zone.LifeMs, zone.WaitMs, false, x, stepMs, 0, attacker));
        return live;
    }

    // The zone with this uid that still runs (null when it ended or was taken away).
    internal LiveZone? FindZone(int uid) => _zones.Live<LiveZone>().FirstOrDefault(z => z.Zone.Uid == uid);

    // Whether Ifrit's hits may start Ignite's wall: off. The user's call (2026-11-29): a summon (Ifrit) does not start Ignite's wall, does not blow up Creeping Toxin's pools and does not roll Meteor Shower's passive. This is the one place that decides the Ignite part; Ifrit's hits go through
    // ResolveWz like every WZ skill's, so turning it on is all it takes (the tests do).
    public bool IfritTriggersIgnite { get; set; }

    // One tick of a zone that is up. Every mob in the box is poisoned: one that has no DoT of this skill from this caster gets the cast's DoT, one that has it only
    // gets it refreshed (its time starts again, the beat of its ticks stays). So a mob that walks in is poisoned in that very tick, and many zones of one caster
    // give a mob one DoT between them (Dot.Source 0), except a zone that gives its DoT a Source of its own (Ignite's wall: each wall beats on its own clock); a DoT of another skill or of another caster does not count. In the tick the zone starts, the cast also hits every mob in the box
    // once (the cast's damage %, one segment, no mob cap: WZ has no mobCount); the mist itself does no damage, only its poison does, through the pipeline in DotTick.
    // A zone with a mob cap (Ignite's wall, which has no cast hit) works on the nearest mobs of its box only. The pool of Creeping Toxin has no cast hit and no mob cap: it poisons every mob in it.
    private List<Hit> ZoneTick(LiveZone z)
    {
        var c = z.Cast;
        var mobs = _targets.Where(m => m.Map == z.Zone.Map && z.Zone.Contains(m)).ToList();
        var inBox = c.MobCount <= 0 || mobs.Count <= c.MobCount ? mobs : mobs.OrderBy(m => Math.Abs(m.X - (z.Zone.Left + z.Zone.Right) / 2)).Take(c.MobCount).ToList(); // the nearest to the middle of the box
        foreach (var m in inBox)
        {
            if (MobElemAttr.Multiplier(m.ElemAttr, c.Dot!.Element) <= 0) continue; // immune to the element of the DoT: it is neither put on nor refreshed (as in HitPipeline.Collect)
            if (m.Statuses.HasDot(c.Attacker, c.Wz.SkillId, c.Dot!.Source)) m.Statuses.RefreshDot(c.Attacker, c.Wz.SkillId, c.Dot!.Source, c.Dot!.MsLeft);
            else m.Statuses.AddDot(c.Dot!.Clone());
        }
        if (!z.Zone.JustStarted || !c.Wz.Traits.HasFlag(SkillTraits.GroundZone)) return new List<Hit>(); // the pool of a summon (Creeping Toxin) has no cast hit: its damage is its poison and its blasts
        return ResolveWz(inBox, c.Map, c.Rng, c.Build, c.Wz, c.Element, 1, c.Pct, c.Attacker, null, c.CasterX, c.CasterY);
    }

    // One tick of a DoT: one attack of the hit pipeline with the caster's snapshot (Build), the DoT's damage % and element (the mob already has
    // the DoT, so Burning Magic counts; a tick takes every bonus a hit takes, Elemental Drain read around the place where the DoT was cast). The tick is one hit per segment of the DoT (Ignite: 3), the first settled, all flagged Dot: HP and death are set, the client skips the flinch and the spark (Ignite's hit art excepted).
    // A kill buries the mob and its statuses go with it, and the kill is credited to the DoT's own source (Attacker). A DoT is removed when its
    // source disconnects or leaves the map (CancelDoTs), so a tick never belongs to a source that is gone.
    private List<Hit> DotTick(Mob m, Dot dot) =>
        _pipeline.Resolve(new[] { m }, new HitPipeline.Attack
        {
            Build = dot.Build,
            Rng = dot.Rng,
            Attacker = dot.Attacker,
            Skill = dot.Skill,
            Pct = dot.Pct,
            Element = dot.Element,
            Magic = true,
            NormalPct = dot.NormalPct,
            SkillList = dot.SkillList,
            Segments = dot.Segments,
            Tick = true,
            Direct = dot.Direct,
            Map = dot.Map,
            CasterX = dot.CasterX,
            CasterY = dot.CasterY,
        });

    // One mob's DoT skill changes gathered into the broadcast queue (everyone draws the icons).
    private void FlushDots(Mob m)
    {
        foreach (var (skill, on) in m.Statuses.TakeDotChanges()) Events.Raise(new MobDotEvent(m.Uid, skill, on));
    }

    // One mob's mark changes gathered into the broadcast queue (the caller sends each to its own attacker's client).
    private void FlushMarks(Mob m)
    {
        var changes = m.Statuses.TakeMarkChanges();
        if (changes.Count == 0) return;
        foreach (var (attacker, stacks) in changes) Events.Raise(new MarkEvent(m.Uid, stacks, attacker));
    }

    public long KillExp(long baseExp, Build build) => ExpWithBonus(WorldExp(baseExp), build);

    internal decimal WorldExp(long baseExp) => (decimal)baseExp * Rates.Exp;

    internal static long ExpWithBonus(decimal worldExp, Build build) =>
        RewardStats.Amount(worldExp * RewardStats.Factor(build, RewardStats.ExpPct));

    // One death's aftermath (swings and skills share it): a grave at home
    // for the respawn timer, plus the kill's drops. A normal mob re-plants
    // after 2 s; a boss after 5 min.
    private void Bury(Mob m, Random rng, int attacker, Build build)
    {
        if (_bossFights.TryGetValue(m.Map, out var fight))
        {
            if (fight.BodyUid == m.Uid)
            {
                // The boss body's death ends the fight (T-20261220213446): no grave (no
                // five-minute rest and no replant — the body only ever comes back through
                // the altar). Its table rolls once, after the side platforms are down.
                EndFight(fight);
                if (_rooms.TryGetValue(m.Map, out var room)) room.LeftMs = BossRoomState.ClearedMs; // the boxes count the way out down
                DropKill(m, rng, attacker, build);
                return;
            }
            int armSlot = fight.ArmSlotOf(m.Uid);
            if (armSlot >= 0) { ArmDownAndPetrify(fight, armSlot, m); return; } // no grave, no ordinary drops: the petrified regen takes its place
            if (fight.IsStatue(m.Uid))
            {
                fight.RemoveStatue(m.Uid); // a slain statue stays slain: the next attack2 summon brings fresh ones (repeatable, not one-shot)
                if (_assets.Minion(m.MobId).Blast is { } blast) fight.AddBlast(blast, m.X, m.Y, m.FacingRight); // the Pachu's blow, as it dies
                var stats = _assets.Mob(m.MobId);
                for (int i = 0; i < stats.ReviveCount; i++) PlantStatue(fight, stats.Revive, m.X, m.Y); // WZ info/revive: it splits where it died
                return;
            }
        }
        if (_golluxFights.TryGetValue(m.Map, out var g))
        {
            if (g.BossUid == m.Uid)
            {
                int nextPhase = g.AdvancePhase();
                _golluxJawAis.Remove(m.Map);
                if (_golluxEyeAis.Remove(m.Map, out var oldEye))
                    foreach (int pid in oldEye.Bombs.Keys.ToList()) Events.Raise(new GolluxBombEvent(m.Map, 0, pid));
                _golluxJewelAis.Remove(m.Map);
                if (nextPhase > 0)
                {
                    int nextMobId = GolluxData.MobForPhase(nextPhase);
                    var nextMob = PlantGolluxPhaseMob(g, nextMobId);
                    g.BossUid = nextMob.Uid;
                    if (nextPhase == 2) _golluxEyeAis[m.Map] = new GolluxEyeAi(_assets.MobData(nextMobId), TryLoadMobSkills());
                    else if (nextPhase == 3) _golluxJewelAis[m.Map] = new GolluxJewelAi(_assets.MobData(nextMobId));
                    FightSpawn(nextMob);
                    Events.Raise(RoomState(m.Map));
                }
                else
                {
                    ClearGolluxVeilstones(g);
                    if (_rooms.TryGetValue(m.Map, out var room)) { room.LeftMs = BossRoomState.ClearedMs; room.Ended = true; }
                    Events.Raise(RoomState(m.Map));
                    // P3 Jewel cleared: send players in Heart/Head directly to the reward map 863010700 (using each player's current map).
                    var recipients = _tickPlayers.Where(p => p.map is GolluxData.HeartMap or GolluxData.HeadMap)
                        .Concat(Players.Snapshot().Where(p => p.map is GolluxData.HeartMap or GolluxData.HeadMap))
                        .GroupBy(p => p.id)
                        .Select(grp => (Id: grp.Key, Map: grp.First().map))
                        .ToList();
                    if (recipients.Count == 0 && attacker >= 0) recipients.Add((attacker, m.Map));
                    foreach (var (pid, pmap) in recipients)
                        Events.Raise(new BossLeaveEvent(pmap, pid, GolluxData.RewardMap));
                }
                return;
            }
            if (g.VeilstoneUids.Remove(m.Uid)) return; // no grave, no respawn
        }
        if (_pierreFights.TryGetValue(m.Map, out var pf))
        {
            if (pf.Phase == 1 && pf.SingleUid == m.Uid)
            {
                // Burst straight to 0 HP skipping split -> spawn reward chest 8900003.
                SpawnPierreChest(pf, m.X);
                return;
            }
            if (pf.Phase == 2 && pf.IsBossUid(m.Uid))
            {
                if (pf.OnTwinDied(m.Uid, m.MobId))
                    SpawnPierreChest(pf, m.X);
                return;
            }
            if (pf.Phase == 3 && pf.SingleUid == m.Uid)
            {
                DropKill(m, rng, attacker, build);
                ClearHazards(m.Map);
                pf.Clear();
                if (_rooms.TryGetValue(m.Map, out var proom)) { proom.LeftMs = BossRoomState.ClearedMs; proom.Ended = true; }
                Events.Raise(new BossStateEvent(m.Map, 0, 0));
                _pierreFights.Remove(m.Map);
                return;
            }
        }
        if (_vonBonFights.TryGetValue(RoomKey(m.Map), out var vb))
        {
            if (vb.SoulUid == m.Uid)
            {
                var roomPlayers = Players.Snapshot()
                    .Concat(_tickPlayers)
                    .Where(p => p.map is CraData.VonBonMap or CraData.VonBonRealmMap)
                    .GroupBy(p => p.id)
                    .Select(grp => grp.First())
                    .ToList();
                if (attacker >= 0 && !roomPlayers.Any(p => p.id == attacker && p.map == CraData.VonBonRealmMap))
                {
                    roomPlayers.RemoveAll(p => p.id == attacker);
                    roomPlayers.Add((attacker, CraData.VonBonRealmMap, 0f, 0f));
                }
                EndVonBonCollapse(vb, killedSoul: true, roomPlayers);
                return;
            }
            if (vb.BossUid == m.Uid)
            {
                DropKill(m, rng, attacker, build);
                EndVonBonFight(vb, failed: false);
                if (_rooms.TryGetValue(vb.Map, out var vroom)) { vroom.LeftMs = BossRoomState.ClearedMs; vroom.Ended = true; }
                return;
            }
        }
        if (_queenFights.TryGetValue(m.Map, out var qf))
        {
            if (qf.Phase == 1 && qf.MirrorUid == m.Uid)
            {
                ClearQueenMirror(qf);
                return;
            }
            if (qf.Phase == 1 && qf.BossUid == m.Uid)
            {
                SpawnQueenChest(qf, m.X);
                return;
            }
            if (qf.Phase == 2 && qf.BossUid == m.Uid)
            {
                DropKill(m, rng, attacker, build);
                ClearQueenHearts(qf);
                ClearQueenMirror(qf);
                ClearQueenBlackHoles(qf);
                ClearHazards(m.Map);
                ClearRoomBurns(m.Map);
                qf.Clear();
                if (_rooms.TryGetValue(m.Map, out var qroom)) { qroom.LeftMs = BossRoomState.ClearedMs; qroom.Ended = true; }
                Events.Raise(new BossStateEvent(m.Map, 0, 0, BossFlags: 0));
                _queenFights.Remove(m.Map);
                return;
            }
        }
        if (_vellumFights.TryGetValue(m.Map, out var vf))
        {
            if (vf.BossUid == m.Uid)
            {
                DropKill(m, rng, attacker, build);
                if (_rooms.TryGetValue(m.Map, out var vroom)) { vroom.LeftMs = BossRoomState.ClearedMs; vroom.Ended = true; }
                EndVellumFight(vf, failed: false);
                return;
            }
            if (vf.Tails.RemoveAll(t => t.Uid == m.Uid) > 0) return;
        }
        if (_cygnusFights.TryGetValue(RoomKey(m.Map), out var cf))
        {
            if (cf.IsBossUid(m.Uid))
            {
                DropKill(m, rng, attacker, build);
                if (_rooms.TryGetValue(cf.Map, out var croom)) { croom.LeftMs = BossRoomState.ClearedMs; croom.Ended = true; }
                EndCygnusFight(cf, failed: false);
                return;
            }
            if (cf.BanishKnightUids.Remove(m.Uid))
            {
                // Banished knight kill: never respawn a Grave; unlock out00 immediately when the last knight dies.
                if (cf.BanishKnightUids.Count == 0)
                    RaiseCygnusRoomState(cf.Map, Players.Snapshot().Concat(_tickPlayers).Where(p => p.map is CygnusData.BattleMap or CygnusData.BanishMap).DistinctBy(p => p.id).ToList());
                return;
            }
            if (cf.ShinsooUid == m.Uid)
            {
                cf.ShinsooUid = 0;
                ClearCygnusShinsooShield(cf);
                return;
            }
            if (cf.SingleKnightUids.Remove(m.Uid))
            {
                // Defeating a single-summon Chief Knight triggers 90% Dark Genesis (attack5) if Cygnus is alive and not bound.
                var boss = LiveByUid(cf.BossUid);
                if (boss != null && !boss.Statuses.Has(MobStatusKind.Bind))
                    StartCygnusGenesis(cf, boss);
                return;
            }
            if (cf.GroupKnightUids.Remove(m.Uid))
            {
                if (cf.GroupMihileUid == m.Uid)
                {
                    cf.GroupMihileUid = 0;
                    if (cf.MihileReflectLeftMs > 0)
                    {
                        cf.MihileReflectLeftMs = 0;
                        RaiseCygnusRoomState(cf.Map, Players.Snapshot().Concat(_tickPlayers).Where(p => p.map is CygnusData.BattleMap or CygnusData.BanishMap).DistinctBy(p => p.id).ToList());
                    }
                }
                return;
            }
            if (cf.BattleKnightUids.Remove(m.Uid)) return;
        }
        if (_pnoFights.TryGetValue(RoomKey(m.Map), out var pnf))
        {
            if (pnf.IsBossUid(m.Uid))
            {
                DropKill(m, rng, attacker, build);
                if (_rooms.TryGetValue(pnf.Map, out var proom)) { proom.LeftMs = BossRoomState.ClearedMs; proom.Ended = true; }
                EndPrincessNoFight(pnf, failed: false);
                RaisePrincessNoRoomState(pnf.Map, Players.Snapshot().Concat(_tickPlayers).Where(p => p.map is PrincessNoData.WaitingMap or PrincessNoData.BattleMap).DistinctBy(p => p.id).ToList());
                return;
            }
            if (pnf.RemoveSummon(m.Uid)) return;
        }
        if (_cpbFights.TryGetValue(RoomKey(m.Map), out var cpbBury))
        {
            if (cpbBury.IsStatueUid(m.Uid))
            {
                OnPinkBeanStatueDied(cpbBury, m.Uid);
                return;
            }
            if (cpbBury.IsBodyUid(m.Uid))
            {
                OnPinkBeanBodyDied(cpbBury, m, rng, attacker, build);
                return;
            }
            if (cpbBury.RemoveMiniBean(m.Uid)) return;
        }
        if (_cpapFights.TryGetValue(m.Map, out var cpapBury))
        {
            if (cpapBury.IsOrbUid(m.Uid))
            {
                OnPapulatusOrbDied(cpapBury, m.Uid);
                return;
            }
            if (cpapBury.IsPhase1Uid(m.Uid))
            {
                OnPapulatusPhase1Died(cpapBury, m);
                return;
            }
            if (cpapBury.IsPhase2Uid(m.Uid))
            {
                OnPapulatusPhase2Died(cpapBury, m, rng, attacker, build);
                return;
            }
            if (cpapBury.IsCrackUid(m.Uid))
            {
                cpapBury.Cracks.RemoveAll(c => c.Uid == m.Uid);
                return;
            }
            if (cpapBury.IsCurseMobUid(m.Uid))
            {
                OnPapulatusCurseMobDied(cpapBury, m, attacker);
                return;
            }
            if (cpapBury.IsRouletteMobUid(m.Uid))
            {
                OnPapulatusRouletteMobDied(cpapBury, m, attacker);
                return;
            }
            if (cpapBury.IsMirrorUid(m.Uid))
            {
                cpapBury.MirrorImageUids.Remove(m.Uid);
                cpapBury.MirrorAttackCds.Remove(m.Uid);
                return;
            }
        }
        if (m.MobId == GolluxData.RewardHeartMob)
        {
            // Corrupted Heart (9601462): no grave, revive invincible purified heart (9601463) and burst Hellux rewards.
            int reviveId = _assets.Mob(m.MobId).Revive is > 0 and var r ? r : GolluxData.RewardHeartDoneMob;
            var done = Plant(_uids.NextMob(), reviveId, m.Map, m.X, m.Y, _assets.Mob(reviveId));
            done.Speed = 0;
            done.Rooted = true;
            done.Untouchable = true;
            done.Harmless = true;
            done.Invincible = true;
            done.FacingRight = m.FacingRight;
            AddMob(done);
            FightSpawn(done, done.FacingRight);
            DropKill(m, rng, attacker, build);
            return;
        }
        if (m.MobId == GolluxData.RewardHeartDoneMob) return;
        if (m.MobId == TranquilErdaMob)
        {
            // WZ info/revive 8641008: one child where the parent died. It takes no
            // spawn point and leaves no grave (NoGrave), so the map's spawn count
            // stays at the CSV count while each parent death makes one child.
            int childId = _assets.Mob(m.MobId).Revive;
            if (childId > 0)
            {
                var child = Plant(_uids.NextMob(), childId, m.Map, m.X, m.Y, _assets.Mob(childId));
                child.NoGrave = true;
                child.FacingRight = m.FacingRight;
                AddMob(child);
                FightSpawn(child, child.FacingRight);
            }
        }
        int ms = m.Boss ? BossRespawnMs : RespawnMs;
        if (!m.NoGrave)
            _graves.Add(new Grave { Map = m.Map, Mob = m.MobId, X = m.HomeX, Y = m.HomeY, MsLeft = ms, Due = GraveReplants });
        DropKill(m, rng, attacker, build);
    }

    // One kill's loot (the Loot act): the table rolls once, bonus lines
    // append, then the whole payout lays out as one row around the corpse
    // (EnterMap loads every spawned mob's table; lives only exist after it).
    private void DropKill(Mob m, Random rng, int attacker, Build build)
    {
        const int heroicMeso = 6;
        if (Players.TryGetBuild(attacker, out var latest)) build = latest;
        var rates = Rates;
        decimal mesoFactor = rates.Meso * RewardStats.Factor(build, RewardStats.MesoPct) * heroicMeso;
        double dropFactor = rates.Drop * (double)RewardStats.Factor(build, RewardStats.DropPct);
        // The players in the map, one job each: a boss table drops by the room (DropItem.Job, OtherJobs, SplitPrice).
        var jobs = new List<int>();
        foreach (var p in _tickPlayers)
            if (p.map == m.Map) jobs.Add(p.id == attacker ? build.Job : Players.TryGetBuild(p.id, out var member) ? member.Job : 0);
        var payouts = _assets.DropTable(m.MobId).Roll(rng, mesoFactor, dropFactor, jobs); // the Nodestone is not judged here; the curve below judges it (T-20261229213208)
        if (BonusDrops != null) payouts.AddRange(BonusDrops(m.MobId, attacker));
        // The Arcane Symbol of the map's area (T-20261114000523), under the same drop rule and drop multiplier as every item
        // (T-20261221002830); a kill can pay more than one, on the areas that drop a symbol only. A kill below level 200
        // judges no symbol either, the same gate as the stone curve below (T-20261229213208 r3).
        var (symbol, symbolCount) = m.Level >= 200 ? _symbols.Roll(m.Map, rng, dropFactor) : (0, 0);
        for (int i = 0; i < symbolCount; i++) payouts.Add((DropKind.Item, symbol, 1, 0));
        // The Nodestone is judged by the level curve below, once per kill, never by a table row: after every append,
        // strip any stone row the table or BonusDrops still carries so the paths cannot stack (T-20261229213208).
        payouts.RemoveAll(p => p.id == ItemData.Nodestone);
        // The Nodestone of a river kill: the curve of the mob's level, judged once at the same drop factor
        // (260+ stays at the 250 rate). Off-river maps never judge it, whatever mob died there.
        if (_symbols.IsRiverMap(m.Map))
        {
            int stones = DropTable.Copies((decimal)DropTable.NodestoneChance(m.Level) * (decimal)dropFactor, rng);
            for (int i = 0; i < stones; i++) payouts.Add((DropKind.Item, ItemData.Nodestone, 1, 0));
        }
        PlacePayouts(m, payouts, rng, attacker);
    }

    // One kill's payouts: icons left-to-right with no gap, the row centred on
    // the corpse. A row wider than the map VR puts every icon at a random x
    // inside the VR (overlap allowed). Each icon lands on the ground below.
    // The killer (0 = local play) owns every monster drop.
    private void PlacePayouts(Mob m, List<(int kind, int id, int count, long amount)> payouts, Random rng, int attacker)
    {
        var data = _maps[m.Map];
        float width = 0;
        foreach (var p in payouts) width += DropWidth(p.kind, p.id, p.amount);
        float vrLeft = data.Info.VrLeft, vrRight = data.Info.VrRight;
        // The first meso's art hangs left of its anchor by its WZ origin.
        float overhang = payouts.Count > 0 && payouts[0].kind == DropKind.Mesos
            ? -MesoOriginX(payouts[0].amount) : 0f;
        if (width + overhang > vrRight - vrLeft)
        {
            foreach (var p in payouts)
            {
                float x = vrLeft + (float)rng.NextDouble() * (vrRight - vrLeft);
                AddDrop(data, m.Map, x, FeetOnFloor(m), m.X, m.Y - m.BodyH / 2f, DropBag(p.kind, p.id), p.kind, p.id, p.count, p.amount, owner: attacker);
            }
            return;
        }
        float left = Math.Clamp(m.X - width / 2f, vrLeft + overhang, vrRight - width);
        float cursor = left;
        foreach (var p in payouts)
        {
            float w = DropWidth(p.kind, p.id, p.amount);
            // Meso art is placed by its WZ origin; shift its anchor so the art
            // fills its slot and the next item starts after the picture.
            float x = p.kind == DropKind.Mesos ? cursor + MesoOriginX(p.amount) : cursor + w / 2f;
            AddDrop(data, m.Map, x, FeetOnFloor(m), m.X, m.Y - m.BodyH / 2f, DropBag(p.kind, p.id), p.kind, p.id, p.count, p.amount, owner: attacker);
            cursor += w;
        }
    }

    private float DropWidth(int kind, int id, long amount) => kind == DropKind.Mesos
        ? MesoArt.Widths[MesoArt.Tier(amount)]
        : IconWidth(id);

    // The WZ origin x of the meso picture of this amount.
    private static int MesoOriginX(long amount) => MesoArt.Origins[MesoArt.Tier(amount)].X;

    private string DropBag(int kind, int id) =>
        kind == DropKind.Mesos ? "" : DropBagRule.ForMonster(_assets.ItemDef(id));

    private int IconWidth(int id) => _assets.ItemDef(id).IconW;

    // One loot drop at (x, y): clamped inside the VR, lands on the ground
    // below. Meso art hangs right of its anchor by the WZ origin, so its
    // picture edge is clamped too. FromX/FromY is the pop-out source; tab is
    // the bag it returns to.
    private Drop AddDrop(MapData data, int map, float x, float y, float fromX, float fromY, string tab,
        int kind, int id, int count, long amount, byte[]? state = null, int owner = -1)
    {
        float cx;
        if (kind == DropKind.Mesos)
        {
            float w = DropWidth(kind, id, amount);
            float ox = MesoOriginX(amount);
            float maxLeft = Math.Max(data.Info.VrLeft, data.Info.VrRight - w);
            float artLeft = Math.Clamp(x - ox, data.Info.VrLeft, maxLeft);
            cx = Math.Clamp(artLeft + ox, data.Info.VrLeft, data.Info.VrRight);
        }
        else
        {
            cx = Math.Clamp(x, data.Info.VrLeft, data.Info.VrRight);
        }
        var d = new GroundDrop
        {
            Uid = _uids.NextDrop(),
            Map = map,
            X = cx,
            Y = SceneMath.LandY(DropGround(map), cx, y),
            Kind = kind,
            Id = id,
            Count = count,
            Amount = amount,
            Tab = tab,
            State = state,
            OwnerId = owner,
            FromX = fromX,
            FromY = fromY,
            MsLeft = DropMs,
            Due = DropExpires,
        };
        _drops.Add(d);
        var drop = new Drop(d.Uid, d.Map, d.X, d.Y, d.Kind, d.Id, d.Count, d.Amount, d.FromX, d.FromY, true, d.Tab, d.State, d.OwnerId);
        Events.Raise(drop);
        return drop;
    }

    // The height at a mob's feet for what is put there (a wall of fire, a mist, a box centred on it, its drops). A flying mob that chases hangs with its feet
    // under the floor (T-20261224152013): what is put at them goes on the floor, not under it.
    internal float FeetOnFloor(Mob m) => SceneMath.NotUnderFloor(_maps[m.Map].Footholds, m.X, m.Y);

    // The ground a drop can rest on: the Zakum side platforms are there only while the fight has them up.
    private List<FootholdItem> DropGround(int map)
    {
        if (map == GolluxData.HeadMap)
        {
            int phase = GolluxOf(map)?.Phase ?? 1;
            return _maps[map].Footholds.Where(f => GolluxData.FootholdEnabledForPhase(f, phase)).ToList();
        }
        return map == ZakumPlatforms.Map && FightOf(map)?.PlatformsUp != true
            ? _maps[map].Footholds.Where(f => f.Layer != ZakumPlatforms.Layer).ToList()
            : _maps[map].Footholds;
    }

    // The side platforms are gone: the drops that lay on them fall to the ground below. The clients move their own
    // views by the same rule when the BossPlatformsEvent arrives (GameMobs.SyncPlatforms).
    private void DropsFall(int map)
    {
        var ground = DropGround(map);
        foreach (var d in _drops.Live<GroundDrop>())
            if (d.Map == map) d.Y = SceneMath.LandY(ground, d.X, d.Y);
    }
}
