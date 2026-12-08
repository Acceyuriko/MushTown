namespace MushTown.Shared;

// data/settings.json: the player's settings. Bgm/Sfx are the two volumes; ExpRate is the EXP multiplier the Arcane
// Symbol drop rate scales with (T-20261114000523; the settings window that edits it is a later ticket). The game plays at
// 1x EXP today (Progression.ApplyExp adds a mob's EXP as it is), so ExpRate is 1; the ticket that turns the EXP rate on
// sets it to 10. A field the file does not have keeps its default, so an old file still reads.
public sealed class GameSettings
{
    public int Bgm { get; set; } = 80;
    public int Sfx { get; set; } = 80;
    public int ExpRate { get; set; } = 1;
}
