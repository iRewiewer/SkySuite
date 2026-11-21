using System.Text.Json;
using System.Text.RegularExpressions;

namespace SkySuiteLauncher;

internal static class WireJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };
}

internal sealed class GameSettings
{
    public double DurationSeconds { get; set; } = 180;
    public double DwellSeconds { get; set; } = 1.5;
    public int Difficulty { get; set; }
    public int InputMode { get; set; } = 2;
    public bool LeftController { get; set; }
    public string Posture { get; set; } = "Seated";
    public int AudioChoice { get; set; }
    public double AudioVolume { get; set; } = 0.28;
    public bool AscentEnabled { get; set; } = true;
    public bool ShowConfigurationDebug { get; set; } = false;
    public double CloudSpeed { get; set; } = 0.12;
    public double CloudSize { get; set; } = 1;
    public int CloudCount { get; set; } = 16;
    public string CloudTint { get; set; } = "#F5F6E8";
    public string CloudDirection { get; set; } = "Both";
    public bool ShowPlayerScore { get; set; } = true;

    public static GameSettings Default(string game) => new() { Posture = game == "Cloudreach" ? "LyingDown" : "Seated" };
    public GameSettings Copy() => (GameSettings)MemberwiseClone();
    public void Normalize(string game)
    {
        DurationSeconds = double.IsFinite(DurationSeconds) ? Math.Clamp(DurationSeconds, 10, 1800) : 180;
        DwellSeconds = double.IsFinite(DwellSeconds) ? Math.Clamp(DwellSeconds, game == "Cloudreach" ? 0.5 : 1, game == "Cloudreach" ? 5 : 2) : 1.5;
        Difficulty = game == "Cloudreach" ? 0 : Math.Clamp(Difficulty, 0, 2);
        InputMode = Math.Clamp(InputMode, 0, 2);
        AudioChoice = Math.Clamp(AudioChoice, 0, 4);
        AudioVolume = double.IsFinite(AudioVolume) ? Math.Clamp(AudioVolume, 0, 1) : 0.28;
        Posture = game == "Cloudreach" ? "LyingDown" : Posture == "Standing" ? "Standing" : "Seated";
        CloudSpeed = double.IsFinite(CloudSpeed) ? Math.Clamp(CloudSpeed, 0.02, 1) : 0.12;
        CloudSize = double.IsFinite(CloudSize) ? Math.Clamp(CloudSize, 0.4, 2.5) : 1;
        CloudCount = Math.Clamp(CloudCount, 4, 48);
        CloudTint = CloudTint != null && Regex.IsMatch(CloudTint, "^#[0-9A-Fa-f]{6}$") ? CloudTint.ToUpperInvariant() : "#F5F6E8";
        CloudDirection = CloudDirection is "Both" or "FromLeft" or "FromRight" or "FromTop" or "FromBottom" ? CloudDirection : "Both";
    }

    public Dictionary<string, object> Fields(string game)
    {
        var values = new Dictionary<string, object>
        {
            ["durationSeconds"] = DurationSeconds, ["dwellSeconds"] = DwellSeconds,
            ["difficulty"] = Difficulty, ["inputMode"] = InputMode, ["leftController"] = LeftController,
            ["posture"] = Posture, ["audioChoice"] = AudioChoice, ["audioVolume"] = AudioVolume,
            ["showConfigurationDebug"] = ShowConfigurationDebug
        };
        if (game == "Skyward") values["ascentEnabled"] = AscentEnabled;
        if (game == "Cloudreach")
        {
            values["difficulty"] = 0;
            values["cloudSpeed"] = CloudSpeed; values["cloudSize"] = CloudSize;
            values["cloudCount"] = CloudCount; values["cloudTint"] = CloudTint;
            values["cloudDirection"] = CloudDirection; values["showPlayerScore"] = ShowPlayerScore;
        }
        return values;
    }
}

internal sealed class GameState
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public string Game { get; set; } = "";
    public string State { get; set; } = "Ready";
    public int Score { get; set; }
    public double ElapsedSeconds { get; set; }
    public double WorldSeconds { get; set; }
    public int WorldTargets { get; set; }
    public bool WorldReady { get; set; }
    public bool Finalizing { get; set; }
    public bool CanConfigure { get; set; }
    public bool CanStart { get; set; }
    public bool CanStop { get; set; }
    public bool HeadTracked { get; set; }
    public bool IsXR { get; set; }
    public string Notice { get; set; } = "";
    public string? ReportPath { get; set; }
    public GameSettings? Settings { get; set; }
}

internal sealed class GameProfile
{
    public string? ExecutablePath { get; set; }
    public GameSettings? Settings { get; set; }
}

internal sealed class Preferences
{
    public string LastGame { get; set; } = "Cloudreach";
    public bool Desktop { get; set; }
    public Dictionary<string, GameProfile> Games { get; set; } = new();
}

internal static class LocalStore
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SkySuiteLauncher");
    public static string PreferencesPath => Path.Combine(Root, "settings.json");
    public static Preferences Load()
    {
        try { return Parse(File.Exists(PreferencesPath) ? File.ReadAllText(PreferencesPath) : "{}"); }
        catch (Exception) { return Parse("{}"); }
    }
    internal static Preferences Parse(string json)
    {
        var value = JsonSerializer.Deserialize<Preferences>(json, WireJson.Options) ?? new();
        value.Games ??= new();
        foreach (string game in GameLocator.Games)
        {
            if (!value.Games.TryGetValue(game, out var profile) || profile == null)
                value.Games[game] = profile = new();
            profile.Settings ??= GameSettings.Default(game);
            profile.Settings.Normalize(game);
        }
        if (!GameLocator.Games.Contains(value.LastGame)) value.LastGame = "Cloudreach";
        return value;
    }
    public static void Save(Preferences value)
    {
        Directory.CreateDirectory(Root);
        var temporary = PreferencesPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, WireJson.Options));
        File.Move(temporary, PreferencesPath, true);
    }
}
