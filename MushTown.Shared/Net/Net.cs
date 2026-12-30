namespace MushTown.Shared;

// W5 net protocol (extended through W13): TCP, one 4-byte little-endian length header, then a payload
// of type byte + body. Both ends run the same build, so no versioning yet.
public static class Net
{
    public const int Port = 16631;

    public const byte Welcome = 2; // server -> client: int id ("you are N")
    public const byte State = 3;   // both ways: int id, int map, float x, float y, byte action, byte frame, byte flags (StateFacing, StateFaded, StateDead, StateStun, StateSlow, StateBlast, StateInvincible, StateReverse), byte more (StatePoison, StateBlind, and from StateHitShift up whose summon hit plays)
    public const byte StateDead = 4; // a State flag: the character is dead; each observer starts its own tombstone animation
    public const byte StateFacing = 1; // a State flag: the character faces right
    public const byte StateStun = 8;   // a State flag: the Stun animation turns on the character's head
    public const byte StateSlow = 16;  // a State flag: the Slow animation is on the character's head
    public const byte StateBlast = 32; // a State flag: the Zakum explosion or a falling rock hit him, on while the hit picture plays; each observer starts its own (a stun alone does not tell: the hit that kills, and one whose stun is resisted, show it too)
    public const byte StateInvincible = 64; // a State flag, for the server: nothing that skips an invincible character takes him (the Zakum arms' grab)
    public const byte StateReverse = 128; // a State flag: the Reverse animation is on the character's head
    public const byte StatePoison = 1; // a flag of the State's second byte: the Poison animation is on the character's head
    public const byte StateBlind = 2;  // a flag of the second byte: the Blind animation (the cloth over the eyes) is on the character
    // Third state byte (Extra, optional for backward compat with 21-byte frames):
    public const byte StateSeal = 1;
    public const byte StateSeduce = 2;
    public const byte StatePetrify = 4;
    public const int StateBurnShift = 3; // bits 3..4: burn stacks (0..3)
    public const byte StateBurnMask = 3;
    public const int StateHatShift = 5; // bits 5..6: Pierre hat (0 = none, 1 = red, 2 = blue)
    public const byte StateHatMask = 3;
    public const byte StatePig = 128; // bit 7: Cygnus 172/1 Ribbon Pig morph
    public const int StateHitShift = 2; // the rest of the second byte: whose hit picture plays on him, as mob id - StateHitBase (0: none); each observer starts its own
    public const int StateHitBase = 8800112;
    public const byte StateFaded = 2;  // a State flag: the character is drawn see-through (Ethereal Form: Fighter.BuffInvincible). The State is sent every frame, so a peer that enters later, or changes map, gets it with the next one
    public const byte Leave = 4;   // server -> client: int id (a peer is gone)
    public const byte Attack = 5;  // client -> server: no body (server judges from the last State)
    public const byte MobSpawn = 6; // server -> client: int uid, int mob, int map, float x, float y, long maxHp, long hp, byte facing (1 = faces right), string firstAction (the opening action; "" = none, e.g. "regen" on a regenerated arm), int regenElapsedMs (ms of the opening already played, T-20261222174839; absent in older hosts' frames)
    public const byte MobHit = 7;  // server -> client: int uid, int map, long damage, long hpLeft (0 = dead), int attacker, long exp, int skill (0 = basic), byte crit, byte settle, int mpGain (MP Eater: MP absorbed from the mob, the attacker's client adds it), byte dot (1 = a tick of a damage-over-time effect: it sets HP and death but plays no flinch and no spark)
    public const byte Build = 8;   // client -> server: Build fields (resent on level-up/learn/buff)
    public const byte SkillCast = 9; // client -> server: int skill, int pct (cast-time damage pct; buffs send 0; Rope Lift sends its target height)
    public const int BlockPct = 1;   // the pct a non-damage SkillCast carries when it reports a blocked status (Elemental Adaptation); a plain cast sends 0
    public const byte SkillFx = 10;  // server -> client: int attacker, int skill, int map, float x, float y, byte facing, byte block (1 = a status was blocked: play the block art, not the cast), int arg (the pct of the SkillCast; Rope Lift sends its target height there)
    public const byte MobMove = 11;  // server -> client: int uid, int map, float x, float y, byte facing (10Hz, occupied maps only)
    public const byte Hurt = 12;     // server -> client: int uid, int mob, int map, long damage, byte status (0 = none, enum + 1), int statusMs (26 bytes; sent to the victim only, so no victim id rides along)
    public const byte DropSpawn = 13; // server -> client: int uid, int map, float x, float y, float fromX, float fromY, int kind, int id, int count, long amount, byte fresh, byte tab, int owner, byte stateLen, stateLen bytes (the dropped piece's EquipEnhance.Encode; 0 = none), owner = -1 for a player's drop
    public const byte DropTake = 14; // server -> client: int uid, int map, int taker, int kind, int id, int count, long amount (taker 0 = expired)
    public const byte Pickup = 15;   // client -> server: int uid (the drop to grab; server checks map + reach)
    public const byte Name = 16;     // client -> server: string name, int plate; relay adds int id first
    public const byte QuestSync = 17; // client -> server: int level, int n + n quest ids, int n + n done ids, int n + n (string key, int count) kills
    public const byte QuestAccept = 18; // client -> server: int quest (accept intent; server confirms with QuestOk)
    public const byte QuestComplete = 19; // client -> server: int quest (turn-in intent; server confirms with QuestOk)
    public const byte QuestOk = 20;  // server -> client: int quest, byte completed (the intent passed on the server's copy)
    public const byte QuestKill = 21; // server -> client: int quest, int index, int count (authoritative counter)
    public const byte Chat = 22; // client -> server: string text; the server relays int id, string name, string text

    public const byte PartyMake = 23;   // client -> server: make a party (the sender leads it)
    public const byte PartyInvite = 24; // client -> server: int target (the target gets the ask)
    public const byte PartyAsk = 25;    // server -> client: int from, string name (the invite)
    public const byte PartyAnswer = 26; // client -> server: byte accept
    public const byte PartyInfo = 27;   // server -> client: int n + n * (int id, string name, int level, int hpPct)
    public const byte PartyLeave = 28;  // client -> server: leave the party
    public const byte PartyChat = 29;   // client -> server: string text; the server relays string name, string text to the party
    public const byte PartyList = 30;   // client -> server: the players of my map (the invite list)
    public const byte PartyPlayers = 31; // server -> client: int n + n * (int id, string name, int level, int hpPct)

    public const byte ExpShare = 32; // server -> client: long exp (a party member's share of a kill)
    public const byte QuestAbandon = 33; // client -> server: int quest (forfeit intent; server confirms with QuestGone)
    public const byte QuestGone = 34; // server -> client: int quest (the forfeit landed on the server's copy)
    public const byte PartyHp = 35; // client -> server: byte HP percent (0..100)
    public const byte CashShop = 36; // client -> server: no body (the player stepped out of the map; the next State returns)
    public const byte DropItem = 37; // client -> server: int itemId, int count, byte tab, byte stateLen, stateLen bytes, byte sacrificeFlag (drop at the last State's map/x/y; tab 4 = mesos, the two ints are a long amount; state = the dropped piece's EquipEnhance.Encode, 0 bytes for none; sacrificeFlag 1 = the player's own bag drop, 0 = a put-back or mesos drop: only 1 may feed the altar judge)
    public const byte Appearance = 38; // client -> server: appearance body; the server relays int id + body to the same map
    public const byte Ball = 39; // server -> client: int skill, int map, float fromX, fromY, toX, toY, int delayMs, int attacker (the attack-frame delay before the ball; its damage comes as MobHit when it arrives; attacker is whose effect it is, for the effect opacity of the settings, here and in the other skill effect messages)
    public const byte MarkStack = 40; // server -> client (the owner only): int uid, int stacks (Empirical Knowledge on that mob; 0 = gone)
    public const byte DrainStacks = 41; // server -> client (the owner only): byte layers (Elemental Drain layers near the player; 0 = none)
    public const byte Zone = 42; // server -> client: int uid, int skill, int map, float left, float right, float y (the caster's feet), int lifeMs, int delayMs, byte gone, float originX, int stepMs, int ageMs, int attacker (a ground zone appears: lifeMs of it left after delayMs of waiting; gone 1 = take it away now)
    public const byte Summon = 44; // server -> client: int uid, int skill, int map, float x, float y (the feet), int lifeMs, int delayMs, byte gone, int attacker, int ageMs (a summon stands there for lifeMs after delayMs of waiting; gone 1 = take it away now; attacker is its owner, ageMs the time it has been up)
    public const byte PoolBlast = 45; // server -> client: int zone, byte index, int map, int attacker, byte paid (a pool of a zone blew up, see PoolBlastEvent)
    public const byte ZoneBlast = 46; // server -> client: int skill, int map, float x, float y, int zone, byte index, int attacker (Mist Eruption: burst number `index` of that zone blows up at X/Y; the blast art starts now, its blank lead-in plays as the wind-up, see ZoneBlastEvent)
    public const byte MeteorDrop = 47; // server -> client (everyone): int map, float x, float y, byte variant, int attacker (Meteor Shower's passive: a meteor starts to fall on that point of a mob; its damage comes as MobHit when it lands, see MeteorDropEvent)
    public const byte CooldownReset = 48; // server -> client (the owner only): int skill (that skill's cooldown is over now: Mist Eruption reset Flame Haze's)
    public const byte CooldownCut = 56;   // server -> client (the owner only): int skill, int ms (that skill's cooldown is shorter by ms: Erda Shower cuts its own cooldown for every mob it hits)
    public const byte SummonAct = 49; // server -> client (everyone): int uid, float x, float y, byte facingRight, byte mode (a summon that moves (Ifrit) is there now, doing this: see SummonActEvent)
    public const byte OrbSpawn = 53; // server -> client (everyone): int skill, int map, int count, then per orb int id, float x, float y, int readyMs, int lifeMs, then int attacker (the orbs of one cast that have come up and wait for a mob: see OrbSpawnEvent)
    public const byte Orb = 52; // server -> client (everyone): int skill, int map, int count, then per orb float fromX, fromY, toX, toY, int seed, int delayMs, int targetUid, int id, then int attacker (the orbs of one cast: each comes up at from and flies to to by the AtomFlight of its seed after delayMs, see OrbEvent; its damage comes as MobHit when it lands)
    public const byte Died = 50; // client -> server: no body (the player died: a summon that stands on the map (the totem) is taken away for good, and a summon that follows its owner (Ifrit) is hidden, each with a gone event to everyone; its time runs on; see Revived)
    public const byte Revived = 51; // client -> server: no body (the player lives again: the hidden summons that follow it come back with the time they have left, if it has not run out). There is no protocol version: a new message needs the host and the clients to be upgraded together
    public const byte PoisonChain = 54; // server -> client (everyone): int uid, byte layers, byte blast, int attacker (Poison Chain's poison on that mob has this many layers now, 0 = it is gone; blast 1 = it just exploded, 2 = the additional explosion when the explosions are used up, 3 = the poison just spread to it: see ChainPoisonEvent)
    public const byte PoisonCrystal = 55; // server -> client (everyone): int uid, int map, float x, float y, byte state, int attacker (a Poison Chain crystal: 1 = it comes up there, 2 = it spread to a mob and goes, 0 = its time is over or the poison was wiped and it goes: see ChainCrystalEvent)
    public const byte MobDot = 43; // server -> client (everyone): int uid, int skill, byte on (a skill's DoT is on that mob = 1, or has left it = 0: the client draws that skill's own head icon)
    // 57 and 58 were SymbolUpgrade and SymbolOk (an Arcane Symbol upgrade the server judged, T-20261114000522). The upgrade is
    // the client's now, so both numbers are free on the wire and must stay unused.
    public const byte WorldRates = 59; // server -> client: byte meso, byte exp, byte drop
    public const byte PetPickup = 60; // client -> server: int uid, float petX, float petY (the pet's view; server checks the drop and the widest legal box)
    // PetState (T-20261212142743), client -> server: byte warp, byte count (0..3), then count * (int petItemId, int gearItemId). The server adds int id first and relays it to the
    // same map, and stores nothing. It says which pets the player has out and what they wear. Where they stand and how they move is not sent: every client that sees the owner
    // runs the pets' follow rules on his State (PetFollow).
    // The owner sends it when the list changes, and again every PetStateSync.KeepAliveMs while he has a pet (a newcomer, or a peer back from another map, gets the list within
    // that time). Count 0 = all taken back, sent once.
    // warp counts the owner's teleports of his pets (a new map, a respawn): the other end puts the pets beside him with the burst when it changes.
    public const byte PetState = 61;
    public const byte BossState = 62; // server -> client: int map, int mobId, byte stage (0 = no fight on the map, else the boss body's phase 1/2/3), int leftMs, byte deaths, byte stacks, int phaseLeftMs, byte bossFlags (see BossStateEvent)
    public const byte BossPlatforms = 64; // server -> client (everyone): int map, byte shown (1 = the Zakum side platforms stand, 0 = they are gone: see BossPlatformsEvent)
    public const byte MobAction = 65; // server -> client (everyone): int uid, string action, sbyte facing (0 = keep, -1 = left, +1 = right: see MobActionEvent)
    public const byte FixedHurt = 66; // server -> client (the one hit): int map, byte pct, bool stun, byte status, int normalMob, bool ignoreInvincible, int mpBurn, sbyte knockDir, int shakeForce, bool ignoreResist, int statusMs, int pullToX, int pullMs, int flatDamage (see FixedHurtEvent)
    public const byte BossLeave = 67; // server -> client (the one sent out): int map (leave that boss battle map for its lobby: see BossLeaveEvent)
    public const byte AreaWarning = 68; // server -> client (everyone): int uid, string action, float x, float y (the picture that mob's action shows on the ground: see AreaWarningEvent)
    public const byte Grab = 69; // server -> client (the one grabbed or let go): int map, int armUid (0 = let go: see GrabEvent)
    public const byte MobPower = 70; // server -> client (everyone): int uid, int ms, bool cast (that mob's body damage is up for ms: see MobPowerEvent)
    // A mob leaves the map without dying (Zakum stage 3 clears its arms, a regen takes its petrified mob away, the body's death clears the statues): int uid, int map. The mob-take rides its
    // own frame, never the drop-take: mob uids and drop uids are separate counters, so one number can be both a live drop and a leaving mob (T-20261222110325).
    public const byte MobTake = 63; // server -> client (everyone): int uid, int map
    public const byte BossCall = 71; // server -> client (a party member in the lobby): int map, int room (the leader went into a new boss room on that map: go in with him, see BossJoin)
    public const byte BossJoin = 72; // client -> server: int room (the called member goes: sent right before the first State on the room's map)
    public const byte GolluxBomb = 73; // server -> client (the one bombed): int map, int leftMs (0 = cleared: see GolluxBombEvent)
    public const byte BossReady = 74;  // client -> server: int map (first real game frame rendered on a boss battle map)
    public const byte HazardSpawn = 75; // server -> client (everyone): falling ObtacleAtom or DebuffEffect hazard
    public const byte HazardClear = 76; // server -> client (everyone): clear one hazard (Uid) or all on map (Uid=0)
    public const byte PlayerDebuff = 77; // server -> client (victim): Seal/Seduce/Petrify/Burn/PierreHat/Pull
    public const byte ReactorClick = 78; // client -> server: int reactorId (double-click summon reactor, e.g. Von Bon 1058017)
    public const byte UserEffect = 79;   // client -> server: byte kind; server -> world (everyone): int playerId, int map, byte kind
    public const byte Chair = 80;        // client -> server: int chairId (0 = stand up); server -> map: int playerId, int chairId
    public const byte PnoTrigram = 81;   // server -> client (everyone): Princess No Eight Trigrams state + hold progress + notice
    public const byte PnoHold = 82;      // client -> server: byte holding (1 = hold Space/Interact on Stopable trigram)
    public const byte PapulatusRoom = 83; // server -> client (everyone): Chaos Papulatus cranes, lasers, alarm, curse, roulette & explosion flash
    public const byte PapulatusSeal = 84; // client -> server: no payload (press Up at timeGate00 to seal current roulette sector)

    public const byte EffectLevelUp = 1;
    public const byte EffectEnchantSuccess = 2;
    public const byte EffectEnchantFailure = 3;

    public const byte HazardAtom = 0;
    public const byte HazardDebuff = 1;
    public const byte HazardGround = 2; // persistent ground hazard (e.g. Pierre blue fire trail 131/16, Von Bon cracks/shadow)
    public const byte HazardOrb = 3;    // horizontal projectile (StartY holds target X, FallSpeed holds horizontal speed px/s)

    public const byte DebuffSeal = 1;
    public const byte DebuffSeduce = 2;
    public const byte DebuffPetrify = 3;
    public const byte DebuffBurnAdd = 4;
    public const byte DebuffBurnClear = 5;
    public const byte DebuffPierreHat = 6;
    public const byte DebuffPull = 7;
    public const byte DebuffZombify = 8; // Cygnus 133/8: potion efficiency -50%, 10s
    public const byte DebuffPig = 9;     // Cygnus 172/1: Ribbon Pig morph, 5s (move/jump only)
    public const byte DebuffTornado = 10; // Cygnus 173/1: Black Tornado trap, 4s (immobilized + 2000/s DoT)
    public const byte DebuffWeakness = 11; // Princess No Renka 122/27: Weakness, 4s (blocks jumping)
    public const byte DebuffTeleport = 12; // Chaos Papulatus P2 bomb fail: teleport player to (TargetX, Value) with skill_241_4 FX

    // A meso drop rides DropItem with tab 4: itemId holds the high 32 bits and
    // count the low 32, so the amount stays one long without a new command.
    public static (int High, int Low) SplitDropAmount(long amount) =>
        ((int)(amount >> 32), (int)(uint)amount);

    public static long JoinDropAmount(int high, int low) => ((long)high << 32) | (uint)low;

    public const byte ActStand = 0;
    public const byte ActWalk = 1;
    public const byte ActJump = 2;
    public const byte ActLadder = 3;
    public const byte ActRope = 4;
    public const byte ActProne = 5;
    public const byte ActSwing = 6;
    public const byte ActSwingT = 7;
    public const byte ActSwingP = 8;
    public const byte ActStabO = 9;
    public const byte ActStabT = 10;
    public const byte ActShoot = 11;
    public const byte ActAlert = 12;
    public const byte ActGhostStand = 13; // the dead character
    public const byte ActSwingO2 = 14;
    public const byte ActSwingO3 = 15;
    public const byte ActFly = 16; // the floating pose (Mana Wave's slow fall: WZ manaWaveFloat is fly, frame 0)
    public const byte ActStabO2 = 17; // the last step of the Flame Orb and Explosion scripts (WZ stabO2: two frames); a State with this action byte is dropped whole by a client without it
    public const byte ActSit = 18; // sitting pose on a chair (T-20261227160007)

    // Every character action, in load order. Exporter and client init reuse
    // this so a new action needs one list edit (plus its code switch arms).
    // 18 actions: the six body poses (stand1 to prone), the six attack
    // motions (swingO1, swingT1, swingP1, stabO1, stabT1, shoot1), alert (the
    // hit pose), ghoststand (the dead character), swingO2 and swingO3
    // (the other two swings of the wand and staff pool), then fly (the pose
    // of a float), then stabO2 (the stab of the Flame Orb and Explosion body scripts). The code of each action is its index here.
    // A new action is a new State action byte value: NetClient.Enqueue only queues a State whose action byte is below Actions.Length, so a client without the new action
    // silently drops that whole State (the player's place is not updated either). Host and joiners must run the same build.
    public static readonly string[] Actions =
    {
        "stand1", "walk1", "jump", "ladder", "rope", "prone",
        "swingO1", "swingT1", "swingP1", "stabO1", "stabT1", "shoot1",
        "alert", "ghoststand", "swingO2", "swingO3", "fly", "stabO2", "sit",
    };

    // Action name <-> code. Both throw on bad input (fail loud, never guess).
    public static byte ActionCode(string action) => action switch
    {
        "stand1" => ActStand,
        "walk1" => ActWalk,
        "jump" => ActJump,
        "ladder" => ActLadder,
        "rope" => ActRope,
        "prone" => ActProne,
        "swingO1" => ActSwing,
        "swingT1" => ActSwingT,
        "swingP1" => ActSwingP,
        "stabO1" => ActStabO,
        "stabT1" => ActStabT,
        "shoot1" => ActShoot,
        "alert" => ActAlert,
        "ghoststand" => ActGhostStand,
        "swingO2" => ActSwingO2,
        "swingO3" => ActSwingO3,
        "fly" => ActFly,
        "stabO2" => ActStabO2,
        "sit" => ActSit,
        _ => throw new InvalidDataException($"bad action name {action}"),
    };

    public static string ActionName(byte action) => action switch
    {
        ActStand => "stand1",
        ActWalk => "walk1",
        ActJump => "jump",
        ActLadder => "ladder",
        ActRope => "rope",
        ActProne => "prone",
        ActSwing => "swingO1",
        ActSwingT => "swingT1",
        ActSwingP => "swingP1",
        ActStabO => "stabO1",
        ActStabT => "stabT1",
        ActShoot => "shoot1",
        ActAlert => "alert",
        ActGhostStand => "ghoststand",
        ActSwingO2 => "swingO2",
        ActSwingO3 => "swingO3",
        ActFly => "fly",
        ActStabO2 => "stabO2",
        ActSit => "sit",
        _ => throw new InvalidDataException($"bad action code {action}"),
    };

    // One send-ready frame: length header + type byte + body.
    public static byte[] Encode(byte type, Action<BinaryWriter> writeBody)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(type);
        writeBody(w);
        return Frame(ms.ToArray());
    }

    // The send-ready frame of a world event.
    public static byte[] Frame(IWorldEvent e) => Encode(e.Type, e.Encode);

    // Wrap a bare payload (type byte + body) with the length header.
    public static byte[] Frame(byte[] payload)
    {
        byte[] frame = new byte[4 + payload.Length];
        BitConverter.GetBytes(payload.Length).CopyTo(frame, 0);
        payload.CopyTo(frame, 4);
        return frame;
    }

    // The appearance body, without a player id: the sender writes it, the
    // server reads it, prepends the id, and relays it.
    public static void WriteAppearance(BinaryWriter w, int skin, int hair, int face,
        IReadOnlyList<int> cashWorn, IReadOnlyList<int> equips)
    {
        w.Write((byte)skin);
        w.Write(hair);
        w.Write(face);
        w.Write(cashWorn.Count);
        foreach (int id in cashWorn) w.Write(id);
        w.Write(equips.Count);
        foreach (int id in equips) w.Write(id);
    }

    public static AppearanceEvent ReadAppearance(BinaryReader r, int id)
    {
        int skin = r.ReadByte();
        int hair = r.ReadInt32();
        int face = r.ReadInt32();
        int cashCount = ReadCount(r, "cash worn");
        var cashWorn = new int[cashCount];
        for (int i = 0; i < cashCount; i++) cashWorn[i] = r.ReadInt32();
        int equipCount = ReadCount(r, "equips");
        var equips = new int[equipCount];
        for (int i = 0; i < equipCount; i++) equips[i] = r.ReadInt32();
        return new AppearanceEvent(id, skin, hair, face, cashWorn, equips);
    }

    // A bad count must fail before anything allocates: a 1KB frame can hold
    // hundreds of ids, but a doll has at most two dozen pieces.
    private static int ReadCount(BinaryReader r, string name)
    {
        int count = r.ReadInt32();
        if (count is < 0 or > 64) throw new FormatException($"bad appearance {name} count {count}");
        return count;
    }

    // The Build body: the stats (five 8 byte numbers and 13 ints), then the passive numbers as a count and that many (skill, name, value). The client writes it, the server reads it.
    // The two sides must be the same version: there is no field list to match, the layout is the code of these two methods.
    // A Build is held to NetReader.MaxFrame (2048 bytes). The V skills and the boost skills put their levels in it (a number each, 14 bytes), not the numbers they give: those are worked out from the levels by the judge (BoostSkill.Expand).
    // The worst Fire/Poison Build (a real export: 20 own passive numbers, the 23 V skills at max level, the 14 boost skills at 60) is 959 bytes: it fits 1024 with 65 bytes to spare only, and the margin line is two thirds of the limit (682 of 1024 is too low), so the limit is 2048 (a test keeps the Build under two thirds of it).
    public static void WriteBuild(BinaryWriter w, Build build)
    {
        w.Write(build.Str);
        w.Write(build.Dex);
        w.Write(build.WeaponAtk);
        w.Write(build.DmgPct);
        w.Write(build.CritPct);
        w.Write(build.BossPct);
        w.Write(build.NormalPct);
        w.Write(build.FinalDamagePct);
        w.Write(build.CritDamage);
        w.Write(build.IedPct);
        w.Write(build.Level);
        w.Write(build.WeaponType);
        w.Write(build.SkillMasteryPct);
        w.Write(build.IgnoreElemPct);
        w.Write(build.MagicDmgPct);
        w.Write(build.DotTimePct);
        w.Write(build.DotFinalPct);
        w.Write(build.Arc);
        w.Write(build.Passives.Items.Count);
        foreach (var (key, value) in build.Passives.Items)
        {
            w.Write(key.Skill);
            w.Write(key.Name);
            w.Write(value);
        }
        w.Write(build.Job);
    }

    public static Build ReadBuild(BinaryReader r)
    {
        long str = r.ReadInt64(), dex = r.ReadInt64(), weaponAtk = r.ReadInt64();
        int dmgPct = r.ReadInt32(), critPct = r.ReadInt32(), bossPct = r.ReadInt32(), normalPct = r.ReadInt32();
        double finalDamagePct = r.ReadDouble();
        int critDamage = r.ReadInt32();
        double iedPct = r.ReadDouble();
        int level = r.ReadInt32(), weaponType = r.ReadInt32(), skillMasteryPct = r.ReadInt32(), ignoreElemPct = r.ReadInt32(), magicDmgPct = r.ReadInt32(), dotTimePct = r.ReadInt32(), dotFinalPct = r.ReadInt32();
        int arc = r.ReadInt32();
        int count = r.ReadInt32();
        var items = new List<(PassiveKey, int)>();
        for (int i = 0; i < count; i++)
        {
            int skill = r.ReadInt32();
            string name = r.ReadString();
            items.Add((new PassiveKey(skill, name), r.ReadInt32()));
        }
        int job = r.ReadInt32();
        return new Build(str, dex, weaponAtk, dmgPct, critPct, bossPct, normalPct, finalDamagePct, critDamage, iedPct, level, weaponType, skillMasteryPct, ignoreElemPct, magicDmgPct, dotTimePct, dotFinalPct, arc,
            PassiveValues.From(items), job);
    }

    // The PetState body, without a player id: the owner writes it, the server reads it, prepends the id and relays it. Pet ids are item ids (the pet), gear 0 = none.
    public static void WritePetState(BinaryWriter w, int warp, IReadOnlyList<PetStateEntry> pets)
    {
        w.Write((byte)warp);
        w.Write((byte)pets.Count);
        foreach (var pet in pets)
        {
            w.Write(pet.Pet);
            w.Write(pet.Gear);
        }
    }

    // The body must be read to its end: the caller checks the reader has no bytes left. A count over PetEquipment.Capacity fails before anything allocates.
    public static PetStateEvent ReadPetState(BinaryReader r, int id)
    {
        int warp = r.ReadByte();
        int count = r.ReadByte();
        if (count > PetEquipment.Capacity) throw new FormatException($"bad pet count {count}");
        var pets = new PetStateEntry[count];
        for (int i = 0; i < count; i++) pets[i] = new PetStateEntry(r.ReadInt32(), r.ReadInt32());
        return new PetStateEvent(id, warp, pets);
    }

    // The frame as the server relays it: the owner's id, then the body. (The client sends the body alone: NetClient.SendPetState.)
    public static byte[] PetStateFrame(PetStateEvent e) =>
        Encode(PetState, w =>
        {
            w.Write(e.Id);
            WritePetState(w, e.Warp, e.Pets);
        });

    // The relayed frame: the sender id, then the same body.
    public static byte[] AppearanceFrame(AppearanceEvent a) =>
        Encode(Appearance, w =>
        {
            w.Write(a.Id);
            WriteAppearance(w, a.Skin, a.Hair, a.Face, a.CashWorn, a.Equips);
        });

    public static byte[] ChairFrame(int id, int chairId) =>
        Encode(Chair, w => { w.Write(id); w.Write(chairId); });
}

public readonly record struct ChairEvent(int Id, int ChairId);

// One event from the network for the game loop: a peer's fresh state,
// or Gone when a peer left (then only Id means anything).
public readonly record struct RemoteEvent(
    bool Gone, int Id, int Map, float X, float Y, byte Action, byte Frame, bool FacingRight, bool Faded = false, bool Dead = false, bool Stunned = false, bool Slowed = false, bool Blasted = false, bool Reversed = false, bool Poisoned = false, bool Blinded = false, int MinionHit = 0, byte Extra = 0);

// One peer's name for the game loop: sent on connect and re-sent when the
// plate changes (ring worn or taken off). Plate is the NameTag node (0 = plain).
public readonly record struct NameEvent(int Id, string Name, int Plate);

// One peer's look: skin, hair, face and the two worn lists. The client sends
// it on connect and after every look change; the server relays it with the
// sender id. Missing lists are empty, never null.
public readonly record struct AppearanceEvent(int Id, int Skin, int Hair, int Face, int[] CashWorn, int[] Equips);

// One pet an owner has out: its item id and the pet equipment it wears (0 = none).
public readonly record struct PetStateEntry(int Pet, int Gear);

// One peer's pets for the game loop (T-20261212142743): in the order they went on beside him, and the warp count of his teleports of them. Missing = no pets.
public readonly record struct PetStateEvent(int Id, int Warp, PetStateEntry[] Pets);

// One mob event from the server: a spawn (Spawn true, Mob/MaxHp set, HpLeft
// is the live HP) or a hit (Spawn false, Damage/HpLeft set, HpLeft 0 means dead).
// A hit also carries its Attacker id (kill credit goes to that client only),
// the mob's Exp (awarded on the killing blow), the Skill id (0 = basic swing,
// else the skill whose hit spark each client plays on the mob), and whether
// the roll critted (the critical damage-number art). Settle: the hit carries the mob's HP, death and EXP (a
// multi-segment cast settles on its first segment only; the rest are numbers). Dot: a tick of a DoT (a settled hit with no flinch and no spark).
// A spawn also carries the mob's facing at spawn and its authored first action (""
// = the idle, the usual spawn; "regen" = the arm_create shaping on a Zakum arm's
// regeneration, T-20261222101454). Both default so hit constructions stay untouched.
// Take is a mob leaving without dying (its own MobTake frame, T-20261222110325): the client
// drops the mob's view at once, no death anim, no exp. RegenElapsedMs is how many ms
// of the first action have already played when a snapshot catches the mob mid-shaping
// (T-20261222174839): the view poses at that progress, then runs on and ends at the idle.
public readonly record struct MobEvent(
    bool Spawn, int Uid, int Mob, int Map, float X, float Y, long MaxHp, long Damage, long HpLeft,
    int Attacker, long Exp, int Skill, bool Crit = false, bool Settle = true, int MpGain = 0, bool Dot = false,
    bool FacingRight = false, string FirstAction = "", bool Take = false, int RegenElapsedMs = 0);

// One skill effect from the server: Attacker cast Skill at X/Y facing right
// or left (Block: a blocked status, Elemental Adaptation's block art, not its cast; Arg: the pct the caster sent, Rope Lift's target height). The caster plays its own effect live and never gets this echo.
// Clients drop effects for other maps, like states.
public readonly record struct SkillFxEvent(int Attacker, int Skill, int Map, float X, float Y, bool FacingRight, bool Block = false, int Arg = 0);

// An event of the world that the server tells the clients (one skill's effect, a DoT icon, a stack count): the message number, who gets it, and the bytes. The server's WorldEvents holds them until the
// GameServer sends them; the client decodes each by its message number (NetClient's table: the Decode of the type). Audience -1 (Everyone) is every client (the ones on other maps drop it); any other number is the
// id of the one player it is for (nobody gets it if that player is not connected).
public interface IWorldEvent
{
    byte Type { get; }

    const int Everyone = -1;

    int Audience { get; }

    void Encode(BinaryWriter w);
}

// One ball thrown by a cast (Energy Bolt, Flame Haze): Skill's art flies from From to To on Map after DelayMs, the body
// action's attack-frame delay. Every client on the map gets it, the caster too. The flight time is
// Projectile.FlightMs of the four numbers.
public readonly record struct BallEvent(int Skill, int Map, float FromX, float FromY, float ToX, float ToY, int DelayMs = 0, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.Ball;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Skill);
        w.Write(Map);
        w.Write(FromX);
        w.Write(FromY);
        w.Write(ToX);
        w.Write(ToY);
        w.Write(DelayMs);
        w.Write(Attacker);
    }

    public static BallEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32());
}

// The orbs a cast (or an orb whose mob died, on to another) sends off, all in one packet (DoT Punisher, Megiddo Flame): each orb of Skill's art comes up at From on Map and flies to To after DelayMs (the wait before it goes; a client that
// is told later has less), on the path AtomFlight.Path makes of the skill's Motion, the From, the To and the Seed. The path is not sent, so it is the same on every client and on the server, which lands the damage at AtomFlight.LandMs. A skill with a curve (SkillDef.CurveOf: Megiddo Flame) flies BezierFlight of the Seed instead and its end follows the mob TargetUid (0: none); the server lands the damage
// the time BezierFlight.FlightMs says after it went. Id is the orb that came up with an OrbSpawnEvent (the client takes that parked orb off and sets it going); 0: an orb that was not parked (it flies on from where its mob died).
// Every client on the map gets it, the caster too.
public readonly record struct OrbEvent(int Skill, int Map, OrbEvent.Orb[] Orbs, int Attacker = 0) : IWorldEvent
{
    public readonly record struct Orb(float FromX, float FromY, float ToX, float ToY, int Seed, int DelayMs, int TargetUid = 0, int Id = 0);

    byte IWorldEvent.Type => Net.Orb;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Skill);
        w.Write(Map);
        w.Write(Orbs.Length);
        foreach (var o in Orbs)
        {
            w.Write(o.FromX);
            w.Write(o.FromY);
            w.Write(o.ToX);
            w.Write(o.ToY);
            w.Write(o.Seed);
            w.Write(o.DelayMs);
            w.Write(o.TargetUid);
            w.Write(o.Id);
        }
        w.Write(Attacker);
    }

    public static OrbEvent Decode(BinaryReader r)
    {
        int skill = r.ReadInt32(), map = r.ReadInt32(), count = r.ReadInt32();
        var orbs = Enumerable.Range(0, count).Select(_ => new Orb(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32())).ToArray();
        return new OrbEvent(skill, map, orbs, r.ReadInt32());
    }
}

// The orbs of one cast that have come up at a place and wait there (DoT Punisher, Megiddo Flame): every client draws them standing still. Each orb is told once, with its Id (an OrbEvent with the same Id sets it going when a mob comes
// into its search range). It may leave ReadyMs after this event (the body action's wind-up and the wait before it flies); a client shows it from then (a skill with a curve a little before: CurveFlight.HoverMs) and takes it away
// LifeMs after this event if no OrbEvent has set it going by then. Every client on the map gets it, the caster too.
public readonly record struct OrbSpawnEvent(int Skill, int Map, OrbSpawnEvent.Spawn[] Orbs, int Attacker = 0) : IWorldEvent
{
    public readonly record struct Spawn(int Id, float X, float Y, int ReadyMs, int LifeMs);

    byte IWorldEvent.Type => Net.OrbSpawn;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Skill);
        w.Write(Map);
        w.Write(Orbs.Length);
        foreach (var o in Orbs)
        {
            w.Write(o.Id);
            w.Write(o.X);
            w.Write(o.Y);
            w.Write(o.ReadyMs);
            w.Write(o.LifeMs);
        }
        w.Write(Attacker);
    }

    public static OrbSpawnEvent Decode(BinaryReader r)
    {
        int skill = r.ReadInt32(), map = r.ReadInt32(), count = r.ReadInt32();
        var orbs = Enumerable.Range(0, count).Select(_ => new Spawn(r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32())).ToArray();
        return new OrbSpawnEvent(skill, map, orbs, r.ReadInt32());
    }
}

// One ground zone (Poison Mist): Skill's art fills the box Left..Right (the vertical size is the skill's lt/rb) round Y of Map (the caster's feet at the cast) for LifeMs after DelayMs (the body action's attack frame;
// a client that enters later gets the time that is left). Gone: take the zone away now (the caster left, recast it, or a cast blew it up: the explosion came earlier as a ZoneBlast). Every client on the map gets it, the caster too.
// A zone that spreads (Creeping Toxin's pool) also carries the place it starts from (OriginX), the time between two steps of its widening (StepMs) and how long it has already
// spread (AgeMs: not 0 for a client that enters later): the edge is GroundZone.Spread of those (the step width and the first step come from WZ and WzSkillData). A zone that does not spread has StepMs 0.
public readonly record struct ZoneEvent(int Uid, int Skill, int Map, float Left, float Right, float Y, int LifeMs, int DelayMs, bool Gone = false, float OriginX = 0, int StepMs = 0, int AgeMs = 0, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.Zone;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Skill);
        w.Write(Map);
        w.Write(Left);
        w.Write(Right);
        w.Write(Y);
        w.Write(LifeMs);
        w.Write(DelayMs);
        w.Write(Gone);
        w.Write(OriginX);
        w.Write(StepMs);
        w.Write(AgeMs);
        w.Write(Attacker);
    }

    public static ZoneEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
}

// One summon (Creeping Toxin's totem): Skill's summon art stands at X, Y (its feet) on Map for LifeMs after DelayMs; a client that enters later gets the time that is left.
// Gone: the summon was taken away (its caster left or cast it again, or its time ran out), take it away now. Every client on the map gets it, the caster too.
// Attacker is the player whose cast it is (the buff bar of that player shows it). AgeMs is the time it has been up: not 0 for a client that enters later and for a summon that followed its owner to this map (its look goes on from there).
public readonly record struct SummonEvent(int Uid, int Skill, int Map, float X, float Y, int LifeMs, int DelayMs, bool Gone = false, int Attacker = 0, int AgeMs = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.Summon;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Skill);
        w.Write(Map);
        w.Write(X);
        w.Write(Y);
        w.Write(LifeMs);
        w.Write(DelayMs);
        w.Write(Gone);
        w.Write(Attacker);
        w.Write(AgeMs);
    }

    public static SummonEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadInt32(), r.ReadInt32());
}

// A summon that moves (Ifrit) stands at X, Y (its feet) now, faces FacingRight and does Mode (a SummonMode value). The server sends it when one of them changes, so the clients follow it
// (they ease to X, Y) and play the attack animation when an attack starts. A client that enters later gets the SummonEvent only (the place now, no facing: it faces left until the next act).
public readonly record struct SummonActEvent(int Uid, float X, float Y, bool FacingRight, byte Mode) : IWorldEvent
{
    byte IWorldEvent.Type => Net.SummonAct;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(X);
        w.Write(Y);
        w.Write(FacingRight);
        w.Write(Mode);
    }

    public static SummonActEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean(), r.ReadByte());
}

// One pool of a zone (Creeping Toxin's pool, by the uid of the zone and the index in ToxinPoolLayout.Pieces) blew up; Attacker is the player whose cast it is and Paid says
// that this blast is the one a fire hit started (that player pays the MP of the blast; the blasts it sets off in the pools next to it are free).
public readonly record struct PoolBlastEvent(int Zone, int Index, int Map, int Attacker, bool Paid) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PoolBlast;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Zone);
        w.Write((byte)Index);
        w.Write(Map);
        w.Write(Attacker);
        w.Write(Paid);
    }

    public static PoolBlastEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
}

// One burst of a mist that a Mist Eruption cast blows up, at X/Y on Map, sent at the cast. The client plays the blast art of Skill there from the start: its blank lead-in frames are the wind-up, the explosion
// shows on its attack frame. Zone is the uid of the zone and Index the number of the burst in it (a plain mist has the one burst, 0; Poison Nova's clouds: the number of the cloud, 0 to 14), so a client takes
// away that cloud and no other. Sent to everyone on the map, the caster too.
public readonly record struct ZoneBlastEvent(int Skill, int Map, float X, float Y, int Zone, int Index, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.ZoneBlast;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Skill);
        w.Write(Map);
        w.Write(X);
        w.Write(Y);
        w.Write(Zone);
        w.Write((byte)Index);
        w.Write(Attacker);
    }

    public static ZoneBlastEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadByte(), r.ReadInt32());
}

// One meteor of Meteor Shower's passive: it starts to fall on the point X/Y of a mob on Map (the bottom middle of its hitbox, without one its feet), in the fall of that Variant (WZ hit/0..5, Art["drop<Variant>"]). The damage comes later as a MobHit
// of the passive, when the meteor lands. Sent to everyone on the map, the caster too.
public readonly record struct MeteorDropEvent(int Map, float X, float Y, int Variant, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.MeteorDrop;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(X);
        w.Write(Y);
        w.Write((byte)Variant);
        w.Write(Attacker);
    }

    public static MeteorDropEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadByte(), r.ReadInt32());
}

// A skill's cooldown ended early, sent only to its owner (Mist Eruption's blast resets Flame Haze): the client sets that skill's cooldown to 0. Owner is the player it is for (not on the wire).
public readonly record struct CooldownResetEvent(int Skill, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.CooldownReset;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w) => w.Write(Skill);

    public static CooldownResetEvent Decode(BinaryReader r) => new(r.ReadInt32());
}

// A skill's cooldown got shorter, sent only to its owner (Erda Shower cuts its own cooldown by x seconds for every mob a cast hits): the client lowers it by Ms, not below 0. Owner is the player it is for (not on the wire).
public readonly record struct CooldownCutEvent(int Skill, int Ms, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.CooldownCut;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Skill);
        w.Write(Ms);
    }

    public static CooldownCutEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

// One mob step from the server: Uid now stands at X/Y facing right or left.
// Clients drop moves for other maps and for mobs mid-flinch (hit1/die1 own
// the pose until they finish).
public readonly record struct MoveEvent(int Uid, int Map, float X, float Y, bool FacingRight);

// One DoT skill that came on a mob (On) or left it, sent to everyone: the client keeps one head icon for each skill on the mob.
public readonly record struct MobDotEvent(int Uid, int Skill, bool On) : IWorldEvent
{
    byte IWorldEvent.Type => Net.MobDot;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Skill);
        w.Write(On);
    }

    public static MobDotEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
}

// A boss battle map's state, sent to everyone: the fight's body is mob MobId and it is in Stage (0 = the fight is over or there is none, 1/2/3 = its phase).
// The client turns the stage into the body's look (Spine page, and at stage 3 the gone arms). LeftMs is the room's time left and Deaths the receiver's own death
// count: each client gets its own copy (MobWorld.StateFor), an event still in the world carries 0 for both. Sent when a client enters the map, when the fight
// starts, when a phase clicks over, when it ends, and each time the room's time passes a whole second.
public readonly record struct BossStateEvent(int Map, int MobId, int Stage, int LeftMs = 0, int Deaths = 0, int Stacks = 0, int PhaseLeftMs = 0, byte BossFlags = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.BossState;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(MobId);
        w.Write((byte)Stage);
        w.Write(LeftMs);
        w.Write((byte)Deaths);
        w.Write((byte)Stacks);
        w.Write(PhaseLeftMs);
        w.Write(BossFlags);
    }

    public static BossStateEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadByte(), r.ReadInt32(), r.ReadByte(), r.ReadByte(), r.ReadInt32(), r.ReadByte());
}

// The six side platforms of the Chaos Zakum map (18 foothold segments + their objs)
// stand on this map or not (T-20261220213448, user decision 2026-12-21: normally
// there are no side platforms; they appear while the ground flame burns, i.e.
// while the Fury's Flame 8800117 stands, never for its remnant 8800120,
// T-20261222193254, and in stage 2's charges, T-20261222220536). Sent when the flame or a charge brings or takes them, when the fight ends,
// and to a client entering the map mid-fight. WZ carries no visibility field for
// them (permanent terrain there); this switch is ours.
public readonly record struct BossPlatformsEvent(int Map, bool Shown) : IWorldEvent
{
    byte IWorldEvent.Type => Net.BossPlatforms;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write((byte)(Shown ? 1 : 0));
    }

    public static BossPlatformsEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadByte() != 0);
}

// Mob Uid plays one of its actions once, sent to everyone (T-20261222220524: the Zakum arms' slam and clap). Picture only: every screen plays the action on its
// own view of the mob, and the effects the action's events carry come with it. A screen without that mob (another map) drops it.
public readonly record struct MobActionEvent(int Uid, string Action, sbyte Facing = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.MobAction;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Action);
        w.Write(Facing);
    }

    public static MobActionEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadString(), r.ReadSByte());
}

// The picture of mob Uid's action Action appears on the ground at (X, Y), sent to everyone (T-20261222220533: the Zakum body's green box "attack7" and falling
// rock "attack8"). Picture only, played once. A screen without that mob (another map) drops it.
public readonly record struct AreaWarningEvent(int Uid, string Action, float X, float Y) : IWorldEvent
{
    byte IWorldEvent.Type => Net.AreaWarning;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Action);
        w.Write(X);
        w.Write(Y);
    }

    public static AreaWarningEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadString(), r.ReadSingle(), r.ReadSingle());
}

// Mob Uid does more body damage for Ms (MobSkill 110, T-20261224201227), sent to everyone: the icon over it. Cast: it is the one that cast it, whose effect plays.
// A screen without that mob drops it.
public readonly record struct MobPowerEvent(int Uid, int Ms, bool Cast) : IWorldEvent
{
    byte IWorldEvent.Type => Net.MobPower;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Ms);
        w.Write(Cast);
    }

    public static MobPowerEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
}

// A Zakum arm has the player (Owner) in its hand, or has let him go (ArmUid 0).
public readonly record struct GrabEvent(int Map, int ArmUid, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.Grab;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(ArmUid);
    }

    public static GrabEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

// A boss attack that takes Pct % of the max HP landed on a player (T-20261222220526: the Zakum arm slam), sent only to him. Stun: it is the Zakum
// explosion, which also stuns him and has its own hit picture (T-20261222220536). Status: the abnormal status a summon's attack puts on him (T-20261222220539;
// Pct 0: the status alone). NormalMob: a normal attack of this mob (0: a boss attack or a skill) - the second after a hit blocks it, it starts one, and its hit
// picture plays. Owner is that player (not on the wire).
public readonly record struct FixedHurtEvent(
    int Map,
    int Pct,
    int Owner = 0,
    bool Stun = false,
    PlayerStatus? Status = null,
    int NormalMob = 0,
    bool IgnoreInvincible = false,
    int MpBurn = 0,
    sbyte KnockDir = 0,
    int ShakeForce = 0,
    bool IgnoreResist = false,
    int StatusMs = 0,
    int PullToX = int.MinValue,
    int PullMs = 0,
    int FlatDamage = 0,
    bool IgnoreShield = false) : IWorldEvent
{
    byte IWorldEvent.Type => Net.FixedHurt;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write((byte)Pct);
        w.Write(Stun);
        w.Write((byte)(Status is { } status ? (int)status + 1 : 0));
        w.Write(NormalMob);
        w.Write(IgnoreInvincible);
        w.Write(MpBurn);
        w.Write(KnockDir);
        w.Write(ShakeForce);
        w.Write(IgnoreResist);
        w.Write(StatusMs);
        w.Write(PullToX);
        w.Write(PullMs);
        w.Write(FlatDamage);
        w.Write(IgnoreShield);
    }

    public static FixedHurtEvent Decode(BinaryReader r)
    {
        int map = r.ReadInt32(), pct = r.ReadByte();
        bool stun = r.ReadBoolean();
        int status = r.ReadByte();
        return new(
            map,
            pct,
            Stun: stun,
            Status: status == 0 ? null : (PlayerStatus)(status - 1),
            NormalMob: r.ReadInt32(),
            IgnoreInvincible: r.ReadBoolean(),
            MpBurn: r.ReadInt32(),
            KnockDir: r.ReadSByte(),
            ShakeForce: r.ReadInt32(),
            IgnoreResist: r.ReadBoolean(),
            StatusMs: r.ReadInt32(),
            PullToX: r.ReadInt32(),
            PullMs: r.ReadInt32(),
            FlatDamage: r.ReadInt32(),
            IgnoreShield: r.ReadBoolean());
    }
}

// Gollux P2 Reverse Bomb countdown on one player (171/7: 3s WZ timer; 0 = cleared by detonation/out00/death/phase change).
public readonly record struct GolluxBombEvent(int Map, int LeftMs, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.GolluxBomb;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(LeftMs);
    }

    public static GolluxBombEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

// The boss room sends this player back to its lobby (TargetMap 0) or forward to a reward map (e.g. 863010700).
// Sent only to him, again each step until he has left Map. Owner is that player (not on the wire).
public readonly record struct BossLeaveEvent(int Map, int Owner = 0, int TargetMap = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.BossLeave;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(TargetMap);
    }

    public static BossLeaveEvent Decode(BinaryReader r) => new(r.ReadInt32(), 0, r.ReadInt32());
}

// One Empirical Knowledge stack change on a mob, sent only to its owner: Uid now has Stacks (0 = the marks are gone). Owner is the player it is for (not on the wire).
public readonly record struct MarkEvent(int Uid, int Stacks, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.MarkStack;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Stacks);
    }

    public static MarkEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

// Poison Chain's poison on a mob (sent to everyone): Uid has Layers layers of it now (1 when it lands; 0 = it is gone, the mark goes). Blast 1: the mob has just exploded (the burst art plays on it, its hits come as MobHit);
// Blast 2: the additional explosion of the cast, when the explosions are used up (the client plays the same burst art as for 1); 3: the poison just spread to this mob (1 layer; the spread art plays on it);
// 0: no explosion (the cast's poison landed, or the poison went).
public readonly record struct ChainPoisonEvent(int Uid, int Layers, int Blast, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PoisonChain;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write((byte)Layers);
        w.Write((byte)Blast);
        w.Write(Attacker);
    }

    public static ChainPoisonEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadByte(), r.ReadByte(), r.ReadInt32());
}

// A Poison Chain crystal (sent to everyone): Uid is its own number (not a mob's), Map where it stands and X, Y its place (the middle of the body of the mob that died, or of the caster when his cast hit nothing). State 1: it comes up there (the art starts and the crystal
// stays); 2: it spread to a mob and goes; 0: its time is over (or the poison of the cast was wiped) and it goes.
public readonly record struct ChainCrystalEvent(int Uid, int Map, float X, float Y, int State, int Attacker = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PoisonCrystal;

    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Map);
        w.Write(X);
        w.Write(Y);
        w.Write((byte)State);
        w.Write(Attacker);
    }

    public static ChainCrystalEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadByte(), r.ReadInt32());
}

// One Elemental Drain layer update, sent only to the caster: Stacks layers count near the player now (0 = none). Owner is the player it is for (not on the wire).
public readonly record struct DrainEvent(int Stacks, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.DrainStacks;

    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w) => w.Write((byte)Stacks);

    public static DrainEvent Decode(BinaryReader r) => new(r.ReadByte());
}

// One touch that landed on us: Mob's Uid dealt Damage (pre-DEF). Sent to
// the victim only, so no victim id rides along. Status/StatusMs: the disease
// of a normal mob's slot (8643007 attack2: Stun 3 s, T-20261230002333).
public readonly record struct HurtEvent(int Uid, int Mob, int Map, long Damage, PlayerStatus? Status = null, int StatusMs = 0);

// One drop event: a spawn (Spawn true, Kind/Id/Count/Amount, From, and the
// return bag Tab set; Fresh false is a map-entry snapshot) or a take (Spawn
// false, Tab empty: the client reads the tab from its own drop view). The
// taker's client claims the loot; taker 0 means expired. Owner is the killer
// (0 = local play), -1 = a player's own drop.
public readonly record struct DropEvent(
    bool Spawn, int Uid, int Map, float X, float Y, float FromX, float FromY, int Kind, int Id, int Count, long Amount, int Taker, bool Fresh, string Tab = "", EquipEnhance? State = null, int Owner = -1);

// One quest event from the server: a confirmed intent (Kill false, Quest +
// Completed set) or an authoritative kill counter (Kill true, Quest/Index/Count).
public readonly record struct QuestEvent(bool Kill, int Quest, int Index, int Count, bool Completed, bool Abandoned = false);

// One chat line from the server: who said what (the sender name and the
// text). The server adds the name to every line.
public readonly record struct ChatEvent(string Name, string Text);

// One party member: the id, the name, the level and the HP percent. A player
// that has not reported HP yet is at 100.
public readonly record struct PartyMember(int Id, string Name, int Level, int HpPct = 100);

// The party member list from the server. An empty list means no party. The
// first member is the leader.
public readonly record struct PartyEvent(PartyMember[] Members);

// The players of the map, for the invite list: the id, the name, the level and
// the HP percent.
public readonly record struct PartyPlayersEvent(PartyMember[] Players);

// An invite to join a party: who asked. The client answers the server.
public readonly record struct PartyAskEvent(int Id, string Name);

// Our party leader went into a new boss room: the battle map and the room's number (see Net.BossCall).
public readonly record struct BossCallEvent(int Map, int Room);

// Generic falling obstacle (ObtacleAtom, Kind=0) or ground-warning debuff hazard (DebuffEffect, Kind=1).
public readonly record struct HazardSpawnEvent(
    int Uid, int Map, byte Kind, string ArtKey, float X, float Y, float StartY, float FallSpeed, int WarnMs, int DamagePct, int Status, int StatusMs) : IWorldEvent
{
    byte IWorldEvent.Type => Net.HazardSpawn;
    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Map);
        w.Write(Kind);
        w.Write(ArtKey);
        w.Write(X);
        w.Write(Y);
        w.Write(StartY);
        w.Write(FallSpeed);
        w.Write(WarnMs);
        w.Write(DamagePct);
        w.Write(Status);
        w.Write(StatusMs);
    }

    public static HazardSpawnEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadInt32(), r.ReadByte(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
}

// Clears one hazard (Uid > 0) or every hazard on Map (Uid == 0).
public readonly record struct HazardClearEvent(int Uid, int Map) : IWorldEvent
{
    byte IWorldEvent.Type => Net.HazardClear;
    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Uid);
        w.Write(Map);
    }

    public static HazardClearEvent Decode(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

// Server -> victim abnormal debuff event for CRA-C2+ statuses (Seal/Seduce/Petrify/Burn/PierreHat/Pull).
public readonly record struct PlayerDebuffEvent(int Map, byte Kind, int Value, int Ms, float TargetX, int Owner = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PlayerDebuff;
    int IWorldEvent.Audience => Owner;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(Kind);
        w.Write(Value);
        w.Write(Ms);
        w.Write(TargetX);
    }

    public static PlayerDebuffEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle());
}

// Broadcast world-space player visual/sound effect (LevelUp, Enchant/Success, Enchant/Failure).
public readonly record struct UserEffectEvent(int PlayerId, int Map, byte Kind) : IWorldEvent
{
    byte IWorldEvent.Type => Net.UserEffect;
    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(PlayerId);
        w.Write(Map);
        w.Write(Kind);
    }

    public static UserEffectEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadInt32(), r.ReadByte());
}

// Broadcast Princess No Eight Trigrams state (5 x 2-bit: 0 Inactive, 1 Stopable, 2 Active),
// active hold progress (HoldIndex = -1 when none, else 0..4), and optional weather notice index
// (-1 = none, 0..2 = WZ WeatherMessages, 3 = dispelled).
public readonly record struct PnoTrigramEvent(
    int Map, ushort States, int HolderId, sbyte HoldIndex, int HoldMs, int HoldNeedMs, sbyte NoticeIndex) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PnoTrigram;
    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        w.Write(States);
        w.Write(HolderId);
        w.Write(HoldIndex);
        w.Write(HoldMs);
        w.Write(HoldNeedMs);
        w.Write(NoticeIndex);
    }

    public static PnoTrigramEvent Decode(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadUInt16(), r.ReadInt32(), r.ReadSByte(), r.ReadInt32(), r.ReadInt32(), r.ReadSByte());
}

// Broadcast Chaos Papulatus room mechanism state (6 cranes, 1 active laser pair with clipped lengths/blockers,
// alarm remaining ms, and laser-cross explosion flash ms).
public readonly record struct PapulatusRoomEvent(
    int Map,
    short[] CraneYs,
    int[] CraneHolders,
    sbyte LaserPair,
    float LaserAngle0,
    float LaserAngle1,
    float LaserLen0,
    float LaserLen1,
    int LaserBlock0,
    int LaserBlock1,
    int AlarmLeftMs,
    int ExplosionMs,
    int BossCurseMs = 0,
    byte CurseKind = 0,
    int[]? CursePlayerIds = null,
    int[]? CursePlayerMs = null,
    int RouletteLeftMs = 0,
    short RouletteMinutes = 0,
    byte RouletteSealedMask = 0,
    byte[]? RoulettePcts = null,
    int BombLeftMs = 0,
    byte BombResult = 0) : IWorldEvent
{
    byte IWorldEvent.Type => Net.PapulatusRoom;
    int IWorldEvent.Audience => IWorldEvent.Everyone;

    public void Encode(BinaryWriter w)
    {
        w.Write(Map);
        for (int i = 0; i < PapulatusData.Cranes.Length; i++)
            w.Write(i < CraneYs.Length ? CraneYs[i] : (short)0);
        for (int i = 0; i < PapulatusData.Cranes.Length; i++)
            w.Write(i < CraneHolders.Length ? CraneHolders[i] : -1);
        w.Write(LaserPair);
        w.Write(LaserAngle0);
        w.Write(LaserAngle1);
        w.Write(LaserLen0);
        w.Write(LaserLen1);
        w.Write(LaserBlock0);
        w.Write(LaserBlock1);
        w.Write(AlarmLeftMs);
        w.Write(ExplosionMs);
        w.Write(BossCurseMs);
        w.Write(CurseKind);
        int count = CursePlayerIds != null && CursePlayerMs != null ? Math.Min(CursePlayerIds.Length, Math.Min(CursePlayerMs.Length, 16)) : 0;
        w.Write((byte)count);
        for (int i = 0; i < count; i++)
        {
            w.Write(CursePlayerIds![i]);
            w.Write(CursePlayerMs![i]);
        }
        w.Write(RouletteLeftMs);
        w.Write(RouletteMinutes);
        w.Write(RouletteSealedMask);
        for (int i = 0; i < PapulatusData.RouletteSectorCount; i++)
            w.Write(RoulettePcts != null && i < RoulettePcts.Length ? RoulettePcts[i] : (byte)0);
        w.Write(BombLeftMs);
        w.Write(BombResult);
    }

    public static PapulatusRoomEvent Decode(BinaryReader r)
    {
        int map = r.ReadInt32();
        var ys = new short[PapulatusData.Cranes.Length];
        for (int i = 0; i < ys.Length; i++) ys[i] = r.ReadInt16();
        var holders = new int[PapulatusData.Cranes.Length];
        for (int i = 0; i < holders.Length; i++) holders[i] = r.ReadInt32();
        sbyte laserPair = r.ReadSByte();
        float a0 = r.ReadSingle(), a1 = r.ReadSingle(), l0 = r.ReadSingle(), l1 = r.ReadSingle();
        int b0 = r.ReadInt32(), b1 = r.ReadInt32(), alarm = r.ReadInt32(), exp = r.ReadInt32();
        int bossCurse = r.ReadInt32();
        byte curseKind = r.ReadByte();
        int count = r.ReadByte();
        var cIds = count > 0 ? new int[count] : Array.Empty<int>();
        var cMs = count > 0 ? new int[count] : Array.Empty<int>();
        for (int i = 0; i < count; i++) { cIds[i] = r.ReadInt32(); cMs[i] = r.ReadInt32(); }
        int rouletteLeft = 0;
        short rouletteMin = 0;
        byte rouletteMask = 0;
        var roulettePcts = Array.Empty<byte>();
        if (r.BaseStream.Position < r.BaseStream.Length)
        {
            rouletteLeft = r.ReadInt32();
            rouletteMin = r.ReadInt16();
            rouletteMask = r.ReadByte();
            roulettePcts = new byte[PapulatusData.RouletteSectorCount];
            for (int i = 0; i < roulettePcts.Length; i++) roulettePcts[i] = r.ReadByte();
        }
        int bombLeft = 0;
        byte bombResult = 0;
        if (r.BaseStream.Position < r.BaseStream.Length)
        {
            bombLeft = r.ReadInt32();
            bombResult = r.ReadByte();
        }
        return new(map, ys, holders, laserPair, a0, a1, l0, l1, b0, b1, alarm, exp, bossCurse, curseKind, cIds, cMs, rouletteLeft, rouletteMin, rouletteMask, roulettePcts, bombLeft, bombResult);
    }
}

// Accumulates raw TCP bytes and yields whole payloads (header eaten).
// TCP splits and merges at will, so one Feed can yield zero, one, or more.
public sealed class NetReader
{
    // The largest frame. The Build is the largest (see Net.WriteBuild).
    public const int MaxFrame = 2048;

    private readonly List<byte> _buf = new();

    public List<byte[]> Feed(byte[] chunk, int count)
    {
        _buf.AddRange(new ArraySegment<byte>(chunk, 0, count));
        var out_ = new List<byte[]>();
        while (_buf.Count >= 4)
        {
            int len = _buf[0] | (_buf[1] << 8) | (_buf[2] << 16) | (_buf[3] << 24);
            if (len < 1 || len > MaxFrame)
                throw new InvalidDataException($"bad net frame length: {len}");
            if (_buf.Count < 4 + len) break;
            byte[] payload = new byte[len];
            _buf.CopyTo(4, payload, 0, len);
            _buf.RemoveRange(0, 4 + len);
            out_.Add(payload);
        }
        return out_;
    }
}
