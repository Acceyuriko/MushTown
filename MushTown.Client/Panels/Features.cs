using MushTown.Shared;

namespace MushTown.Client;

// The features the game can open. The MENU window rows, the MENU window
// bottom buttons, the quick menu icons and the panel hotkeys all use this one list.
internal enum Feature
{
    None,       // the feature the game does not have yet
    Stat,       // Character Info
    Equip,      // Equipment
    Enhance,    // Enhancement (the Star Force / Flame / Potential window)
    Inventory,  // Inventory
    Skill,      // Skills
    Quest,      // Quests
    WorldMap,   // World Map
    Keys,       // Key Bindings
    Settings,   // Settings
    Guide,      // Guides (the contents guide window)
    CashShop,   // Cash Shop
    VMatrix,    // V Matrix
    Quit,       // Exit Game
}

public partial class MushTownGame
{
    // Open the feature. The MENU window closes first: it would stay open
    // behind the feature and keep the keys.
    internal void OpenFeature(Feature feature)
    {
        _menuWindow.Close();
        switch (feature)
        {
            case Feature.Stat: OpenStatWindow(); break;
            case Feature.Equip: ShowWindow(HotkeyAction.Equip); break;
            case Feature.Enhance: ShowWindow(HotkeyAction.EnhanceEquip); break;
            case Feature.Inventory: OpenInventoryWindow(); break;
            case Feature.Skill: OpenSkillWindow(); break;
            case Feature.Quest: OpenQuestWindow(); break;
            case Feature.WorldMap: ShowWindow(HotkeyAction.WorldMap); break;
            case Feature.Keys: OpenKeyWindow(); break;
            case Feature.Settings: OpenSettings(); break;
            case Feature.Guide: ShowWindow(HotkeyAction.GuideCard); break;
            case Feature.CashShop: ShowWindow(HotkeyAction.CashShop); break;
            case Feature.VMatrix: ShowWindow(HotkeyAction.VMatrix); break;
            case Feature.Quit: ExitGame(); break;
        }
    }
}
