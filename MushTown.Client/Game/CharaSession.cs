using MushTown.Shared;

namespace MushTown.Client;

// One selected save and character for the current menu and game session.
internal sealed class CharaSession : Component
{
    internal SaveStore Store = new();
    internal string SavesPath = "";
    internal string SettingsPath = "";
    internal SaveData? Save;
    internal int SaveSlot;
    internal int Slot;
    internal string? PendingMode;
}
