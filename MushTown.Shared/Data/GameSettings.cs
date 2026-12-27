using System.Text.Json;
using System.Text.Json.Serialization;

namespace MushTown.Shared;

// data/settings.json keeps local sound and picture preferences and the rates for a world hosted on this machine.
public sealed class GameSettings
{
    private static readonly Mutex SaveLock = new(false, "MushTown.GameSettings");

    public int Bgm { get; set; } = 80;
    public int Sfx { get; set; } = 80;
    public int SkillSfx { get; set; } = 80; // the sounds that come from skills; 0 = off
    public int MesoRate { get; set; } = WorldRates.DefaultRate;
    public int ExpRate { get; set; } = WorldRates.DefaultRate;
    public int DropRate { get; set; } = WorldRates.DefaultRate;
    public bool Shake { get; set; } = true; // the screen shakes on a boss blow
    public int OwnSkillFx { get; set; } = 100; // opacity % of my own skill effects: 0 = unseen, 100 = as drawn
    public int OtherSkillFx { get; set; } = 100; // the same for the other players' skill effects

    [JsonConverter(typeof(PanelPositionsConverter))]
    public Dictionary<string, int[]>? PanelPositions { get; set; }

    [JsonConverter(typeof(PanelStatesConverter))]
    public Dictionary<string, bool>? PanelStates { get; set; }

    [JsonIgnore]
    public WorldRates Rates
    {
        get => new(MesoRate, ExpRate, DropRate);
        set => (MesoRate, ExpRate, DropRate) = (value.Meso, value.Exp, value.Drop);
    }

    public static GameSettings Load(string path)
    {
        try
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var json = JsonDocument.Parse(input);
            var settings = json.RootElement.Deserialize<GameSettings>() ?? new GameSettings();
            if (settings.ExpRate == 1 && !json.RootElement.TryGetProperty(nameof(MesoRate), out _) &&
                !json.RootElement.TryGetProperty(nameof(DropRate), out _))
                settings.ExpRate = WorldRates.DefaultRate; // the first Symbol drop settings saved the old 1x default
            if (!json.RootElement.TryGetProperty(nameof(SkillSfx), out _))
                settings.SkillSfx = settings.Sfx; // skill sounds played at the Sfx volume before they had their own
            settings.Rates = settings.Rates;
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new GameSettings();
        }
    }

    // A host and its guests can run on the same PC. Each write retains the fields last saved by the other process.
    public static GameSettings Save(string path, Action<GameSettings> change)
    {
        try { SaveLock.WaitOne(); }
        catch (AbandonedMutexException) { } // the previous writer exited; the old file is still safe
        try
        {
            var settings = Load(path);
            change(settings);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings));
            File.Move(temp, path, overwrite: true);
            return settings;
        }
        finally { SaveLock.ReleaseMutex(); }
    }
}

public sealed record WorldRates
{
    public const int Min = 5, Max = 100, Step = 5, DefaultRate = 10;
    public static WorldRates Default { get; } = new(DefaultRate, DefaultRate, DefaultRate);

    public int Meso { get; }
    public int Exp { get; }
    public int Drop { get; }

    public WorldRates(int meso, int exp, int drop) =>
        (Meso, Exp, Drop) = (Snap(meso), Snap(exp), Snap(drop));

    private static int Snap(int value) => (Math.Clamp(value, Min, Max) + Step / 2) / Step * Step;
}

internal sealed class PanelPositionsConverter : JsonConverter<Dictionary<string, int[]>?>
{
    public override Dictionary<string, int[]>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType != JsonTokenType.StartObject) { reader.Skip(); return null; }

        var dict = new Dictionary<string, int[]>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            string key = reader.GetString() ?? "";
            reader.Read();
            if (reader.TokenType != JsonTokenType.StartArray) { reader.Skip(); continue; }

            var values = new List<int>(2);
            bool valid = true;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int v))
                    values.Add(v);
                else
                {
                    valid = false;
                    reader.Skip();
                }
            }
            if (valid && values.Count == 2 && key != "")
                dict[key] = new[] { values[0], values[1] };
        }
        return dict;
    }

    public override void Write(Utf8JsonWriter writer, Dictionary<string, int[]>? value, JsonSerializerOptions options)
    {
        if (value == null) { writer.WriteNullValue(); return; }
        writer.WriteStartObject();
        foreach (var (key, coords) in value)
        {
            if (coords is not { Length: 2 }) continue;
            writer.WritePropertyName(key);
            writer.WriteStartArray();
            writer.WriteNumberValue(coords[0]);
            writer.WriteNumberValue(coords[1]);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }
}

internal sealed class PanelStatesConverter : JsonConverter<Dictionary<string, bool>?>
{
    public override Dictionary<string, bool>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType != JsonTokenType.StartObject) { reader.Skip(); return null; }

        var dict = new Dictionary<string, bool>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            string key = reader.GetString() ?? "";
            reader.Read();
            if (reader.TokenType is JsonTokenType.True or JsonTokenType.False)
            {
                if (key != "") dict[key] = reader.TokenType == JsonTokenType.True;
            }
            else
            {
                reader.Skip();
            }
        }
        return dict;
    }

    public override void Write(Utf8JsonWriter writer, Dictionary<string, bool>? value, JsonSerializerOptions options)
    {
        if (value == null) { writer.WriteNullValue(); return; }
        writer.WriteStartObject();
        foreach (var (key, state) in value)
            writer.WriteBoolean(key, state);
        writer.WriteEndObject();
    }
}
