namespace MushTown.Client;

// WinExe has no console on double-click, so every failure also lands in a file: logs/crash-<pid>.log (Program.cs and the host's server tick loop share it).
public static class CrashFile
{
    public static void Write(Exception ex)
    {
        try
        {
            Directory.CreateDirectory("logs");
            File.WriteAllText(Path.Combine("logs", $"crash-{Environment.ProcessId}.log"), ex.ToString());
        }
        catch (Exception cex) when (cex is IOException or UnauthorizedAccessException) { } // last resort: console still gets the message
    }
}
