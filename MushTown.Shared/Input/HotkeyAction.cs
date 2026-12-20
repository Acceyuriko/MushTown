namespace MushTown.Shared;

// Every action a key can open. The key window lists every official icon of
// the KeyConfig art, implemented or not: an action with no window behind it
// simply does nothing when its key fires, so the pool doubles as the list of
// what is still missing. PartySearch, PartyAsk, PartyHp, GuideCard, MacroList, VMatrix, VStone, HyperStat, Ability, AbilityReset and
// Settings have no icon of their own, so the pool has no cell for them.
public enum HotkeyAction
{
    Inventory,   // I
    Stat,        // S: Character Info
    Skill,       // K
    Quest,       // Q
    Minimap,     // no key: always on screen
    WorldMap,    // W
    Party,       // P
    PartySearch, // no key: the party window opens the search window
    PartyAsk,    // no key: the server sends the invite
    PartyHp,     // no key: the party window's Show Member HP switch opens it
    Bosses,      // T: the Boss UI (the boss list, the entry)
    Settings,    // no default key: the options window is opened from the MENU
    KeyConfig,   // OemPipe (\)
    Menu,        // L
    Chat,        // no key: Enter focuses the chat input (and unfolds the chat)
    Guide,       // U: the big guide (the small guide's green plus also opens it)
    GuideCard,   // no key: the MENU window opens the small guide
    MacroList,   // no key: the skill window's MACRO NOTIFIER button opens it
    Equip,       // E: the equipment window
    EnhanceEquip, // H: the equipment enhancement window (Star Force / Flame / Potential)
    Arcane,      // no key: the equipment window's SYMBOL button opens the Arcane Equipment window
    HyperStat,   // no key: the character info window's Hyper Stats button opens the Hyper Stats window
    Ability,     // no key: the character info window's Ability button opens the Inner Ability page
    AbilityReset, // no key: the Inner Ability page's Reset button opens the reroll window
    CashShop,    // no key: the MENU window opens the cash shop
    VMatrix,     // no key: the MENU window and the skill window's V page open the V Matrix
    VStone,      // no key: a double-clicked V point item opens the Use Nodestones box
    Attack,      // Ctrl: the basic swing
    Jump,        // Alt: the jump
    Talk,        // Space: talk to the nearest NPC
    Pickup,      // Z: pick the nearest drop up

    // The official icons without a window behind them yet: the key window
    // lists them, a key bound to one does nothing. They stay in the enum
    // because the saved table stores the name, so a save with one of these
    // on a key still reads back after the action lands.
    Friends,
    MapleChat,
    ToAll,
    Whisper,
    ToParty,
    ToBuddy,
    QuickSlots,
    Guild,
    ToGuild,
    QuestHelper,
    MapleNews,
    ToAlliance,
    Legion,
    Medals,
    Profession,
    Events,
    BattleAnalysis,
    MonsterCollection,
    SoulWeapon,
    ChangeChannel,
    Screenshot,
    PictureMode,
    Achievements,
    Sit,
    ToTown,
    GoHome,
    Mup,
    StorageRoom,
    QuickMove,
    Archive,
    SoulCollection,
    Emoticon1,
    Emoticon2,
    Emoticon3,
    Emoticon4,
    Emoticon5,
    Emoticon6,
    Emoticon7,
    MapleStorage,
    SafeMode,
    MuteGame,
    Emoticons,
    KeySettings1,
    KeySettings2,
    KeySettings3,
    ComboKey,
    SolErda,
    CharPreset,
    SwapPreset,
    Planner,
    Sequence,
    Decorations,
    AutoHarvest,
    BuffShopper,
    Familiar,
    ToSpouse,
    TraceResto,
    MapleRelay,
    VPointTransform, // no key: the V Matrix window's Convert button opens the V point -> Nodestone box
    BossEnter,       // no key: Adobis in the Zakum lobby opens the Boss Entry window
}
