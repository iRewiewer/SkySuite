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

internal class GameSettings
{
    // Unity stores these values as floats. Beyond this point it cannot preserve every whole unit.
    public const int MaximumScalarTuning = 1 << 24;
    public const int MaximumCloudreachCloudCount = 512;
    public const int MaximumRainkeeperSkyDensity = 128;
    public const int DefaultCloudCount = 64;
    public const double DefaultCloudMinSpeed = 0.5;
    public const double DefaultCloudMaxSpeed = 1.0;
    public const double DefaultRainZoneCloudSpeed = 0.2;
    bool? capturePoses;
    bool? staggeredCloudArrivals;
    bool? showPlayerTimer;

    public double DurationSeconds { get; set; } = 180;
    public bool RoundTimerEnabled { get; set; } = true;
    public bool ShowPlayerTimer
    {
        get => showPlayerTimer ?? false;
        set => showPlayerTimer = value;
    }
    internal bool ReportsShowPlayerTimer => showPlayerTimer.HasValue;
    public double DwellSeconds { get; set; } = 1.5;
    public int Difficulty { get; set; }
    public int InputMode { get; set; } = 2;
    public bool LeftController { get; set; }
    public string Posture { get; set; } = "Seated";
    public int AudioChoice { get; set; }
    public double AudioVolume { get; set; } = 0.28;
    public bool AscentEnabled { get; set; } = true;
    public double PlatformSpeedMultiplier { get; set; } = 1;
    public bool ShowConfigurationDebug { get; set; } = false;
    public bool CapturePoses
    {
        get => capturePoses ?? false;
        set => capturePoses = value;
    }
    internal bool ReportsCapturePoses => capturePoses.HasValue;
    internal bool ConfirmsCaptureOff => capturePoses is false;
    public double CloudSpeed { get; set; } = 0.12;
    public bool CloudRandomSpeed { get; set; } = true;
    public double CloudMinSpeed { get; set; } = DefaultCloudMinSpeed;
    public double CloudMaxSpeed { get; set; } = DefaultCloudMaxSpeed;
    public double CloudSize { get; set; } = 1;
    public int CloudCount { get; set; } = DefaultCloudCount;
    public string CloudTint { get; set; } = "#F5F6E8";
    public string CloudDirection { get; set; } = "Both";
    string? cloudBoxDirection;
    public string CloudBoxDirection
    {
        get => cloudBoxDirection ?? "FromLeft";
        set => cloudBoxDirection = value;
    }
    internal bool ReportsCloudBoxDirection => cloudBoxDirection != null;
    public bool CloudRotation { get; set; }
    bool? useCloudSpawnBoxes;
    public bool UseCloudSpawnBoxes
    {
        get => useCloudSpawnBoxes ?? false;
        set => useCloudSpawnBoxes = value;
    }
    internal bool ReportsUseCloudSpawnBoxes => useCloudSpawnBoxes.HasValue;
    public bool StaggeredCloudArrivals
    {
        get => staggeredCloudArrivals ?? true;
        set => staggeredCloudArrivals = value;
    }
    internal bool ReportsStaggeredCloudArrivals => staggeredCloudArrivals.HasValue;
    public bool ShowPlayerScore { get; set; } = true;
    public double RainCloudSpeed { get; set; } = 0.8;
    public double RainGardenCloudSpacing { get; set; } = 19;
    public int RainSkyCloudsPerAltitude { get; set; } = 8;
    public bool RainUseZoneCloudSpeed { get; set; } = true;
    public double RainZoneCloudSpeed { get; set; } = DefaultRainZoneCloudSpeed;

    public static GameSettings Default(string game) => new()
    {
        Posture = game == "Cloudreach" ? "LyingDown" : "Seated",
        UseCloudSpawnBoxes = DefaultUseCloudSpawnBoxes(game)
    };

    static bool DefaultUseCloudSpawnBoxes(string game) => game == "Cloudreach";

    internal void FillMissingProfileDefaults(string game)
    {
        useCloudSpawnBoxes ??= DefaultUseCloudSpawnBoxes(game);
    }

    public GameSettings Copy() => (GameSettings)MemberwiseClone();
    public void Normalize(string game)
    {
        DurationSeconds = NormalizeScalar(DurationSeconds, 10, 180);
        DwellSeconds = NormalizeScalar(DwellSeconds, game == "Cloudreach" ? 0.5 : 1, 1.5);
        Difficulty = game == "Cloudreach" ? 0 : Math.Clamp(Difficulty, 0, 2);
        InputMode = Math.Clamp(InputMode, 0, 2);
        AudioChoice = Math.Clamp(AudioChoice, 0, 4);
        AudioVolume = double.IsFinite(AudioVolume) ? Math.Clamp(AudioVolume, 0, 1) : 0.28;
        PlatformSpeedMultiplier = NormalizeScalar(PlatformSpeedMultiplier, 0.5, 1);
        Posture = game == "Cloudreach" ? "LyingDown" : Posture == "Standing" ? "Standing" : "Seated";
        CloudSpeed = NormalizeScalar(CloudSpeed, 0.02, 0.12);
        CloudMinSpeed = NormalizeScalar(CloudMinSpeed, 0.02, DefaultCloudMinSpeed);
        CloudMaxSpeed = NormalizeScalar(CloudMaxSpeed, 0.02, DefaultCloudMaxSpeed);
        if (CloudMinSpeed > CloudMaxSpeed) (CloudMinSpeed, CloudMaxSpeed) = (CloudMaxSpeed, CloudMinSpeed);
        CloudSize = NormalizeScalar(CloudSize, 0.4, 1);
        CloudCount = Math.Clamp(CloudCount, 4, MaximumCloudreachCloudCount);
        CloudTint = CloudTint != null && Regex.IsMatch(CloudTint, "^#[0-9A-Fa-f]{6}$") ? CloudTint.ToUpperInvariant() : "#F5F6E8";
        CloudDirection = CloudDirection is "Both" or "FromLeft" or "FromRight" or "FromTop" or "FromBottom" ? CloudDirection : "Both";
        if (cloudBoxDirection != null && cloudBoxDirection is not ("FromLeft" or "FromRight" or "FromTop" or "FromBottom"))
        {
            cloudBoxDirection = "FromLeft";
        }
        RainCloudSpeed = NormalizeScalar(RainCloudSpeed, 0.1, 0.8);
        RainGardenCloudSpacing = NormalizeScalar(RainGardenCloudSpacing, 4, 19);
        RainSkyCloudsPerAltitude = Math.Clamp(RainSkyCloudsPerAltitude, 2, MaximumRainkeeperSkyDensity);
        RainZoneCloudSpeed = NormalizeScalar(RainZoneCloudSpeed, 0.1, DefaultRainZoneCloudSpeed);
    }

    static double NormalizeScalar(double value, double minimum, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, minimum, MaximumScalarTuning) : fallback;

    public Dictionary<string, object> Fields(string game, bool duringRound = false)
    {
        var values = new Dictionary<string, object>
        {
            ["durationSeconds"] = DurationSeconds, ["roundTimerEnabled"] = RoundTimerEnabled,
            ["showPlayerTimer"] = ShowPlayerTimer,
            ["dwellSeconds"] = DwellSeconds,
            ["difficulty"] = Difficulty, ["inputMode"] = InputMode, ["leftController"] = LeftController,
            ["audioChoice"] = AudioChoice, ["audioVolume"] = AudioVolume,
            ["showConfigurationDebug"] = ShowConfigurationDebug,
            ["useCloudSpawnBoxes"] = UseCloudSpawnBoxes
        };
        if (!duringRound)
        {
            values["posture"] = Posture;
            values["capturePoses"] = CapturePoses;
        }
        if (game == "Skyward")
        {
            values["ascentEnabled"] = AscentEnabled;
            values["platformSpeedMultiplier"] = PlatformSpeedMultiplier;
        }
        if (game == "Cloudreach")
        {
            values["difficulty"] = 0;
            values["cloudSpeed"] = CloudSpeed; values["cloudSize"] = CloudSize;
            values["cloudRandomSpeed"] = CloudRandomSpeed;
            values["cloudMinSpeed"] = CloudMinSpeed; values["cloudMaxSpeed"] = CloudMaxSpeed;
            values["cloudCount"] = CloudCount; values["cloudTint"] = CloudTint;
            values["cloudDirection"] = CloudDirection; values["showPlayerScore"] = ShowPlayerScore;
            values["cloudRotation"] = CloudRotation;
            values["staggeredCloudArrivals"] = StaggeredCloudArrivals;
        }
        if (game == "Rainkeeper")
        {
            values["rainCloudSpeed"] = RainCloudSpeed;
            values["rainGardenCloudSpacing"] = RainGardenCloudSpacing;
            values["rainSkyCloudsPerAltitude"] = RainSkyCloudsPerAltitude;
            values["rainUseZoneCloudSpeed"] = RainUseZoneCloudSpeed;
            values["rainZoneCloudSpeed"] = RainZoneCloudSpeed;
        }
        if (game is "Rainkeeper" or "Skyward")
        {
            values["cloudBoxDirection"] = CloudBoxDirection;
        }
        return values;
    }
}

internal static class ParticipantCodes
{
    public const string InvalidMessage = "Use up to 32 letters (A–Z), digits, hyphens or underscores. Leave blank to skip.";

    public static bool IsValid(string code) => code.Length <= 32 &&
        code.All(character => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');

    public static bool IsConfirmed(string requested, string? reported) =>
        reported == null ? requested.Length == 0 : string.Equals(requested, reported, StringComparison.Ordinal);
}

internal sealed class ReportedGameSettings : GameSettings
{
    public string? ParticipantCode { get; set; }

    public GameSettings CopyToProfile()
    {
        var settings = (ReportedGameSettings)Copy();
        settings.ParticipantCode = null;
        return settings;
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
    public bool? MasterControlEnabled { get; set; }
    public bool CanStart { get; set; }
    public bool CanStop { get; set; }
    public bool CanResetScene { get; set; }
    public bool SceneResetting { get; set; }
    public bool HeadTracked { get; set; }
    public bool IsXR { get; set; }
    public string Notice { get; set; } = "";
    public string? ReportPath { get; set; }
    public ReportedGameSettings? Settings { get; set; }
    internal bool RoundActive => State is "Playing" or "Paused";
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
            profile.Settings.FillMissingProfileDefaults(game);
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
