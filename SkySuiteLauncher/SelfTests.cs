using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace SkySuiteLauncher;

internal static class SelfTests
{
    public static async Task<int> Run()
    {
        var results = new List<object>();
        async Task Check(string name, Func<Task> test)
        {
            try { await test(); results.Add(new { name, passed = true, error = (string?)null }); }
            catch (Exception exception) { results.Add(new { name, passed = false, error = exception.ToString() }); }
        }
        await Check("Settings preserve typed JSON and only Skyward includes ascent", () =>
        {
            var settings = new GameSettings { DurationSeconds = 9000, DwellSeconds = 0, Posture = "Standing", AudioVolume = double.NaN, InputMode = 9 };
            settings.Normalize("Cloudreach");
            Require(settings.DurationSeconds == 9000 && settings.DwellSeconds == 0.5 && settings.Posture == "LyingDown" && settings.AudioVolume == 0.28 && settings.InputMode == 2, "Normalization failed.");
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(settings.Fields("Cloudreach"), WireJson.Options));
            Require(json.RootElement.GetProperty("durationSeconds").ValueKind == JsonValueKind.Number, "Duration must be a JSON number.");
            Require(json.RootElement.GetProperty("leftController").ValueKind is JsonValueKind.True or JsonValueKind.False, "Controller selection must be a JSON boolean.");
            Require(!json.RootElement.TryGetProperty("ascentEnabled", out _) && settings.Fields("Skyward").ContainsKey("ascentEnabled"), "Ascent must only be sent for Skyward.");
            return Task.CompletedTask;
        });
        await Check("All games retain their saved duration when the round limit is off", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Cloudreach\":{\"settings\":{\"durationSeconds\":240}}}}");
            foreach (string game in GameLocator.Games)
            {
                var settings = preferences.Games[game].Settings!;
                Require(settings.RoundTimerEnabled, game + " should default to timed rounds.");
                Require(!settings.ShowPlayerTimer && settings.Fields(game)["showPlayerTimer"] is false,
                    game + " should hide the player clock by default.");
                settings.RoundTimerEnabled = false;
                settings.ShowPlayerTimer = game == "Rainkeeper";
                settings.DurationSeconds = 245;
                settings.Normalize(game);
                using var json = JsonDocument.Parse(JsonSerializer.Serialize(settings.Fields(game), WireJson.Options));
                Require(json.RootElement.GetProperty("roundTimerEnabled").ValueKind == JsonValueKind.False &&
                    json.RootElement.GetProperty("durationSeconds").GetDouble() == 245 &&
                    json.RootElement.GetProperty("showPlayerTimer").GetBoolean() == (game == "Rainkeeper") &&
                    Equals(settings.Fields(game, duringRound: true)["showPlayerTimer"], game == "Rainkeeper"),
                    game + " did not send the deadline and display settings independently.");
            }
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options));
            foreach (string game in GameLocator.Games)
            {
                var settings = restored.Games[game].Settings!;
                Require(!settings.RoundTimerEnabled && settings.DurationSeconds == 245 && settings.ShowPlayerTimer == (game == "Rainkeeper"),
                    game + " did not retain its timer preferences and duration.");
            }
            return Task.CompletedTask;
        });
        await Check("Motion recording defaults off and sends an explicit boolean for every game", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Cloudreach\":{\"settings\":{\"durationSeconds\":240}}}}");
            foreach (string game in GameLocator.Games)
            {
                var settings = preferences.Games[game].Settings!;
                Require(!settings.CapturePoses && settings.Fields(game)["capturePoses"] is false,
                    game + " did not default to explicit opt-in for motion recording.");
                settings.CapturePoses = game == "Rainkeeper";
                Require(settings.Fields(game)["capturePoses"] is bool value && value == settings.CapturePoses,
                    game + " did not send its motion recording preference as a boolean.");
            }

            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options));
            Require(!restored.Games["Cloudreach"].Settings!.CapturePoses &&
                restored.Games["Rainkeeper"].Settings!.CapturePoses && !restored.Games["Skyward"].Settings!.CapturePoses,
                "Stored motion recording preferences leaked between games.");
            return Task.CompletedTask;
        });
        await Check("Motion recording off must be confirmed by the connected game", () =>
        {
            var legacy = JsonSerializer.Deserialize<GameState>("{\"settings\":{}}", WireJson.Options)!.Settings!;
            var recording = JsonSerializer.Deserialize<GameState>("{\"settings\":{\"capturePoses\":true}}", WireJson.Options)!.Settings!;
            var disabled = JsonSerializer.Deserialize<GameState>("{\"settings\":{\"capturePoses\":false}}", WireJson.Options)!.Settings!;
            Require(!legacy.ReportsCapturePoses && !legacy.ConfirmsCaptureOff, "An older game's missing flag was accepted as confirmation.");
            Require(recording.ReportsCapturePoses && !recording.ConfirmsCaptureOff, "An enabled flag was accepted as an off confirmation.");
            Require(disabled.ReportsCapturePoses && disabled.ConfirmsCaptureOff, "An explicit disabled flag was not accepted.");
            return Task.CompletedTask;
        });
        await Check("Participant codes validate, clear explicitly and stay out of profiles and launch files", () =>
        {
            foreach (string code in new[] { "", "P014", "p_0-14", new string('A', 32) })
            {
                Require(ParticipantCodes.IsValid(code), "A valid participant code was rejected.");
            }
            foreach (string code in new[] { " ", "P 014", "P014\n", "P.014", "Pné", new string('A', 33) })
            {
                Require(!ParticipantCodes.IsValid(code), "An invalid participant code was accepted.");
            }
            Require(ParticipantCodes.IsConfirmed("", null) && ParticipantCodes.IsConfirmed("", "") &&
                ParticipantCodes.IsConfirmed("P014", "P014") && !ParticipantCodes.IsConfirmed("P014", null) &&
                !ParticipantCodes.IsConfirmed("P014", "p014") && !ParticipantCodes.IsConfirmed("", "P014"),
                "Requested and applied participant code comparisons did not distinguish missing, cleared and stale values.");
            var preferences = LocalStore.Parse("{}");
            var state = JsonSerializer.Deserialize<GameState>("{\"settings\":{\"participantCode\":\"Test-Code\"}}", WireJson.Options)!;
            Require(state.Settings?.ParticipantCode == "Test-Code", "Game response did not read the reported participant code.");
            var settingsForProfile = state.Settings!.CopyToProfile();
            preferences.Games["Skyward"].Settings = settingsForProfile;
            Require(!JsonSerializer.Serialize(preferences, WireJson.Options).Contains("participantCode", StringComparison.Ordinal) &&
                !settingsForProfile.Fields("Skyward").ContainsKey("participantCode"), "A participant code could be saved in preferences or a launch file.");
            return Task.CompletedTask;
        });
        await Check("Saved reports resolve to separate local folders for all games with the player closed", () =>
        {
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string game in GameLocator.Games)
            {
                string folder = ReportFolders.ForGame(game);
                Require(Path.IsPathFullyQualified(folder) && folders.Add(folder), game + " reports path is not absolute and unique.");
                Require(folder.EndsWith(Path.Combine("TRAVEE Prototypes", game, "Sessions"), StringComparison.OrdinalIgnoreCase),
                    game + " reports path does not match the Windows player's session directory.");
            }
            return Task.CompletedTask;
        });
        await Check("Build discovery finds packaged and relocated repository builds", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "SkySuiteLauncher-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string folder = Path.Combine(root, "Games", "Cloudreach"); Directory.CreateDirectory(folder);
                string executable = Path.Combine(folder, "Cloudreach.exe"); File.WriteAllText(executable, "test fixture");
                File.WriteAllText(Path.Combine(folder, "UnityPlayer.dll"), "test fixture");
                Require(!GameLocator.IsGameBuild(executable, "Cloudreach", out _), "A build without its data folder was accepted.");
                Directory.CreateDirectory(Path.Combine(folder, "Cloudreach_Data"));
                Require(GameLocator.Find("Cloudreach", null, root) == executable, "Packaged build was not discovered.");
                Require(!GameLocator.IsGameBuild(Path.Combine(folder, "UnityCrashHandler64.exe"), "Cloudreach", out _), "A different executable was accepted.");

                string suiteRoot = Path.Combine(root, "Moved SkySuite");
                string launcherOutput = Path.Combine(suiteRoot, "SkySuiteLauncher", "dist");
                Directory.CreateDirectory(launcherOutput);
                foreach (string game in GameLocator.Games)
                {
                    string build = Path.Combine(suiteRoot, game, "Builds", "Windows");
                    Directory.CreateDirectory(Path.Combine(build, game + "_Data"));
                    string player = Path.Combine(build, game + ".exe");
                    File.WriteAllText(player, "test fixture");
                    File.WriteAllText(Path.Combine(build, "UnityPlayer.dll"), "test fixture");
                    string oldPath = Path.Combine(root, "Former SkySuite", game, "Builds", "Windows", game + ".exe");
                    Require(GameLocator.Find(game, oldPath, launcherOutput) == player, game + " was not discovered in the relocated repository.");
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
            return Task.CompletedTask;
        });
        await Check("Skyward platform speed preserves the default and round-trips as a Skyward-only number", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Skyward\":{\"settings\":{\"ascentEnabled\":false}}}}");
            var skyward = preferences.Games["Skyward"].Settings!;
            Require(skyward.PlatformSpeedMultiplier == 1, "Older preferences did not keep the authored speed.");

            skyward.PlatformSpeedMultiplier = 1.45;
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options)).Games["Skyward"].Settings!;
            using var fields = JsonDocument.Parse(JsonSerializer.Serialize(restored.Fields("Skyward"), WireJson.Options));
            var speed = fields.RootElement.GetProperty("platformSpeedMultiplier");
            Require(restored.PlatformSpeedMultiplier == 1.45 && speed.ValueKind == JsonValueKind.Number && speed.GetDouble() == 1.45,
                "Platform speed did not survive preference and protocol round-tripping.");
            Require(!restored.Fields("Cloudreach").ContainsKey("platformSpeedMultiplier") &&
                !restored.Fields("Rainkeeper").ContainsKey("platformSpeedMultiplier"), "Platform speed leaked into another game's settings.");

            foreach (var (saved, expected) in new[] { (-1d, 0.5d), (8d, 8d), (double.NaN, 1d) })
            {
                restored.PlatformSpeedMultiplier = saved;
                restored.Normalize("Skyward");
                Require(restored.PlatformSpeedMultiplier == expected, "Platform speed normalization failed.");
            }
            return Task.CompletedTask;
        });
        await Check("Cloud spawn boxes use per-game defaults and preserve explicit overrides in live commands", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Cloudreach\":{\"settings\":{\"dwellSeconds\":2}}}}");
            foreach (string title in GameLocator.Games)
            {
                var settings = preferences.Games[title].Settings!;
                bool enabledByDefault = title == "Cloudreach";
                Require(settings.UseCloudSpawnBoxes == enabledByDefault && Equals(settings.Fields(title)["useCloudSpawnBoxes"], enabledByDefault),
                    title + " did not use its cloud box default.");
                settings.UseCloudSpawnBoxes = !enabledByDefault;
            }
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options));
            foreach (string title in GameLocator.Games)
            {
                var settings = restored.Games[title].Settings!;
                bool enabledOverride = title != "Cloudreach";
                Require(settings.UseCloudSpawnBoxes == enabledOverride && settings.ReportsUseCloudSpawnBoxes &&
                    Equals(settings.Fields(title, duringRound: true)["useCloudSpawnBoxes"], enabledOverride),
                    "The saved box preference must remain an explicit Boolean in live commands.");
            }
            return Task.CompletedTask;
        });
        await Check("Cloudreach controls preserve defaults, explicit values and game-specific protocol types", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Cloudreach\":{\"settings\":{\"difficulty\":2,\"dwellSeconds\":4}}}}");
            var cloud = preferences.Games["Cloudreach"].Settings!;
            Require(!cloud.CloudRotation && Equals(cloud.Fields("Cloudreach")["cloudRotation"], false), "Clouds should default to keeping their authored rotation.");
            Require(cloud.StaggeredCloudArrivals && Equals(cloud.Fields("Cloudreach")["staggeredCloudArrivals"], true),
                "Staggered arrivals did not default on for older profiles.");
            Require(cloud.ShowPlayerScore && cloud.CloudSpeed == 0.12 && cloud.CloudSize == 1 && cloud.CloudCount == 64 && cloud.CloudTint == "#F5F6E8" && cloud.CloudDirection == "Both", "A profile with missing values did not receive the Cloudreach defaults.");
            Require(cloud.CloudRandomSpeed && cloud.CloudMinSpeed == 0.5 && cloud.CloudMaxSpeed == 1.0, "Cloudreach should default to random speed from 0.50 to 1.00 m/s.");
            Require(cloud.Difficulty == 0 && cloud.DwellSeconds == 4, "Cloudreach must use explicit speed and its extended dwell range.");
            cloud.CloudSpeed = 0.36; cloud.CloudSize = 1.25; cloud.CloudCount = 28; cloud.CloudTint = "#23ABCD"; cloud.CloudDirection = "FromTop"; cloud.ShowPlayerScore = false;
            cloud.CloudRotation = true;
            cloud.StaggeredCloudArrivals = false;
            cloud.CloudRandomSpeed = false; cloud.CloudMinSpeed = 0.16; cloud.CloudMaxSpeed = 0.45;
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options)).Games["Cloudreach"].Settings!;
            Require(restored.CloudSpeed == 0.36 && restored.CloudSize == 1.25 && restored.CloudCount == 28 && restored.CloudTint == "#23ABCD" && restored.CloudDirection == "FromTop" && !restored.ShowPlayerScore, "Cloudreach preferences lost an explicit value.");
            using var fields = JsonDocument.Parse(JsonSerializer.Serialize(restored.Fields("Cloudreach"), WireJson.Options));
            Require(!restored.CloudRandomSpeed && restored.CloudMinSpeed == 0.16 && restored.CloudMaxSpeed == 0.45, "The saved speed mode and range did not survive preference round-tripping.");
            Require(fields.RootElement.GetProperty("cloudRandomSpeed").ValueKind == JsonValueKind.False &&
                fields.RootElement.GetProperty("cloudMinSpeed").GetDouble() == 0.16 && fields.RootElement.GetProperty("cloudMaxSpeed").GetDouble() == 0.45,
                "Random speed fields have the wrong protocol values or types.");
            Require(restored.CloudRotation && fields.RootElement.GetProperty("cloudRotation").ValueKind == JsonValueKind.True, "Enabled cloud rotation did not persist as a boolean.");
            Require(!restored.StaggeredCloudArrivals && fields.RootElement.GetProperty("staggeredCloudArrivals").ValueKind == JsonValueKind.False,
                "Staggered arrivals off did not round-trip as a boolean.");
            Require(!restored.Fields("Skyward").ContainsKey("cloudRotation") && !restored.Fields("Rainkeeper").ContainsKey("cloudRotation"), "Cloud rotation leaked to another game.");
            Require(fields.RootElement.GetProperty("cloudSpeed").ValueKind == JsonValueKind.Number && fields.RootElement.GetProperty("cloudCount").GetInt32() == 28 && fields.RootElement.GetProperty("cloudTint").GetString() == "#23ABCD" && fields.RootElement.GetProperty("showPlayerScore").ValueKind == JsonValueKind.False, "Cloudreach wire types changed.");
            Require(!restored.Fields("Skyward").ContainsKey("cloudSpeed") && !restored.Fields("Rainkeeper").ContainsKey("showPlayerScore"), "Cloudreach-only keys leaked to another game.");
            foreach (string otherGame in new[] { "Rainkeeper", "Skyward" })
                Require(!restored.Fields(otherGame).Keys.Any(key => key is "cloudRandomSpeed" or "cloudMinSpeed" or "cloudMaxSpeed" or "staggeredCloudArrivals"),
                    "Cloudreach-only controls leaked to another game.");
            restored.CloudSpeed = -1; restored.CloudSize = 9; restored.CloudCount = 100; restored.CloudTint = "red"; restored.CloudDirection = "FromWest"; restored.DwellSeconds = 8;
            restored.CloudMinSpeed = 2; restored.CloudMaxSpeed = -1;
            restored.Normalize("Cloudreach");
            Require(restored.CloudMinSpeed == 0.02 && restored.CloudMaxSpeed == 2, "Out-of-range and inverted random speed bounds were not normalized.");
            Require(restored.CloudSpeed == 0.02 && restored.CloudSize == 9 && restored.CloudCount == 100 && restored.CloudTint == "#F5F6E8" && restored.CloudDirection == "Both" && restored.DwellSeconds == 8, "Cloudreach values or technical bounds were not preserved.");
            var other = new GameSettings { Difficulty = 2, DwellSeconds = 5 }; other.Normalize("Rainkeeper");
            Require(other.Difficulty == 2 && other.DwellSeconds == 5, "Other games' difficulty or dwell values were not preserved.");
            return Task.CompletedTask;
        });
        await Check("Rainkeeper cloud controls default and round-trip as Rainkeeper-only settings", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Rainkeeper\":{\"settings\":{\"difficulty\":2}}}}");
            var rain = preferences.Games["Rainkeeper"].Settings!;
            Require(rain.RainCloudSpeed == 0.8 && rain.RainGardenCloudSpacing == 19 && rain.RainSkyCloudsPerAltitude == 8 &&
                rain.RainUseZoneCloudSpeed && rain.RainZoneCloudSpeed == 0.2, "Rainkeeper cloud controls did not use the defaults for missing settings.");
            rain.RainCloudSpeed = 4.25;
            rain.RainGardenCloudSpacing = 57.5;
            rain.RainSkyCloudsPerAltitude = 36;
            rain.RainUseZoneCloudSpeed = true;
            rain.RainZoneCloudSpeed = 3.75;
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options)).Games["Rainkeeper"].Settings!;
            string json = JsonSerializer.Serialize(restored.Fields("Rainkeeper"), WireJson.Options);
            using var fields = JsonDocument.Parse(json);
            var request = fields.RootElement;
            Require(request.GetProperty("rainCloudSpeed").GetDouble() == 4.25 && request.GetProperty("rainGardenCloudSpacing").GetDouble() == 57.5 &&
                request.GetProperty("rainSkyCloudsPerAltitude").GetInt32() == 36 && request.GetProperty("rainUseZoneCloudSpeed").GetBoolean() &&
                request.GetProperty("rainZoneCloudSpeed").GetDouble() == 3.75, "Rainkeeper settings did not survive as typed preferences and JSON fields.");
            var snapshot = JsonSerializer.Deserialize<GameState>("{\"ok\":true,\"settings\":" + json + "}", WireJson.Options);
            Require(snapshot?.Settings?.Copy().RainZoneCloudSpeed == 3.75, "Rainkeeper state snapshot lost the zone speed.");
            foreach (string otherGame in new[] { "Cloudreach", "Skyward" })
                Require(!restored.Fields(otherGame).Keys.Any(key => key.StartsWith("rain", StringComparison.Ordinal)), "Rainkeeper settings leaked to another game.");
            restored.RainCloudSpeed = 0;
            restored.RainGardenCloudSpacing = 50;
            restored.RainSkyCloudsPerAltitude = 1;
            restored.RainZoneCloudSpeed = 4;
            restored.Normalize("Rainkeeper");
            Require(restored.RainCloudSpeed == 0.1 && restored.RainGardenCloudSpacing == 50 &&
                restored.RainSkyCloudsPerAltitude == 2 && restored.RainZoneCloudSpeed == 4, "Rainkeeper values or technical bounds were not preserved.");
            return Task.CompletedTask;
        });
        await Check("Configuration debug defaults off and round-trips typed config, state and per-game preferences", () =>
        {
            var preferences = LocalStore.Parse("{}");
            foreach (string game in GameLocator.Games)
            {
                Require(!preferences.Games[game].Settings!.ShowConfigurationDebug, "Debug must default off for " + game);
                using var defaults = JsonDocument.Parse(JsonSerializer.Serialize(preferences.Games[game].Settings!.Fields(game), WireJson.Options));
                Require(defaults.RootElement.GetProperty("showConfigurationDebug").ValueKind == JsonValueKind.False, "Launch/configure debug default must be a JSON boolean for " + game);
            }
            preferences.Games["Skyward"].Settings!.ShowConfigurationDebug = true;
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options));
            Require(restored.Games["Skyward"].Settings!.ShowConfigurationDebug && !restored.Games["Cloudreach"].Settings!.ShowConfigurationDebug && !restored.Games["Rainkeeper"].Settings!.ShowConfigurationDebug, "Debug preference did not persist independently per game.");
            var configured = restored.Games["Skyward"].Settings!.Fields("Skyward"); configured["command"] = "configure";
            using var request = JsonDocument.Parse(JsonSerializer.Serialize(configured, WireJson.Options));
            Require(request.RootElement.GetProperty("showConfigurationDebug").ValueKind == JsonValueKind.True, "Configure lost the enabled debug flag.");
            var state = JsonSerializer.Deserialize<GameState>("{\"ok\":true,\"settings\":{\"showConfigurationDebug\":true}}", WireJson.Options);
            Require(state?.Settings?.Copy().ShowConfigurationDebug == true, "State snapshot lost the debug flag.");
            return Task.CompletedTask;
        });
        await Check("Valid JSON with null preferences entries recovers every game profile", () =>
        {
            foreach (string json in new[] { "null", "{\"games\":null}", "{\"lastGame\":null,\"games\":{\"Cloudreach\":null,\"Rainkeeper\":{\"settings\":null},\"Skyward\":{\"settings\":{\"durationSeconds\":-20,\"posture\":null}}}}" })
            {
                var recovered = LocalStore.Parse(json);
                Require(recovered.LastGame == "Cloudreach", "Invalid selected game was not recovered.");
                foreach (string game in GameLocator.Games)
                    Require(recovered.Games.TryGetValue(game, out var profile) && profile?.Settings != null, "Null profile/settings remain for " + game);
                Require(recovered.Games["Cloudreach"].Settings!.Posture == "LyingDown", "Cloudreach did not recover its lying-only default.");
                Require(recovered.Games["Skyward"].Settings!.DurationSeconds >= 10, "Recovered settings were not validated.");
            }
            return Task.CompletedTask;
        });
        await Check("Remembered Browse choice wins over a packaged copy, with missing-path fallback", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "SkySuiteLauncher-choice-" + Guid.NewGuid().ToString("N"));
            try
            {
                string package = Path.Combine(root, "Games", "Cloudreach");
                string chosen = Path.Combine(root, "chosen-build");
                foreach (string folder in new[] { package, chosen })
                {
                    Directory.CreateDirectory(Path.Combine(folder, "Cloudreach_Data"));
                    File.WriteAllText(Path.Combine(folder, "Cloudreach.exe"), "test fixture");
                    File.WriteAllText(Path.Combine(folder, "UnityPlayer.dll"), "test fixture");
                }
                string selected = Path.Combine(chosen, "Cloudreach.exe");
                Require(GameLocator.Find("Cloudreach", selected, root) == selected, "The explicit selected executable was replaced by a packaged copy.");
                File.Delete(selected);
                Require(GameLocator.Find("Cloudreach", selected, root) == Path.Combine(package, "Cloudreach.exe"), "A missing remembered path did not fall back to the packaged build.");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
            return Task.CompletedTask;
        });
        await Check("Named pipe uses one typed newline request and response per connection", async () =>
        {
            string name = "SkySuite-test-" + Guid.NewGuid().ToString("N");
            using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            var server = Task.Run(async () =>
            {
                await pipe.WaitForConnectionAsync(lifetime.Token);
                using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, true);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
                string line = await reader.ReadLineAsync(lifetime.Token) ?? throw new IOException("No request.");
                using var request = JsonDocument.Parse(line);
                Require(request.RootElement.GetProperty("command").GetString() == "configure", "Command was not configure.");
                Require(request.RootElement.GetProperty("posture").GetString() == "Standing", "Settings were not carried.");
                Require(request.RootElement.GetProperty("durationSeconds").ValueKind == JsonValueKind.Number, "Numeric settings became strings.");
                Require(request.RootElement.GetProperty("roundTimerEnabled").ValueKind == JsonValueKind.False,
                    "The untimed setting was missing from configure.");
                Require(request.RootElement.GetProperty("platformSpeedMultiplier").GetDouble() == 1.4, "The platform speed was missing from configure.");
                Require(request.RootElement.GetProperty("participantCode").GetString() == "P014", "The participant code was missing from configure.");
                await writer.WriteLineAsync("{\"ok\":true,\"game\":\"Skyward\",\"state\":\"Ready\",\"worldReady\":true,\"canConfigure\":true,\"canStart\":true,\"settings\":{\"durationSeconds\":180,\"roundTimerEnabled\":false,\"dwellSeconds\":1.5,\"posture\":\"Standing\",\"ascentEnabled\":false,\"platformSpeedMultiplier\":1.4,\"participantCode\":\"P014\"}}");
            }, lifetime.Token);
            using var client = new PipeClient(name, lifetime.Token);
            var settings = new GameSettings
            {
                Posture = "Standing", AscentEnabled = false, PlatformSpeedMultiplier = 1.4, RoundTimerEnabled = false
            };
            var state = await client.SendAsync("configure", settings, "Skyward", "P014");
            await server;
            Require(state.Ok && state.WorldReady && state.CanConfigure && state.CanStart && state.Settings?.AscentEnabled == false &&
                state.Settings.Posture == "Standing" && state.Settings.PlatformSpeedMultiplier == 1.4 &&
                !state.Settings.RoundTimerEnabled && state.Settings.ParticipantCode == "P014", "State response did not deserialize.");
        });
        await Check("Master control uses a typed operator command and live settings exclude fixed round inputs", async () =>
        {
            string name = "SkySuite-test-" + Guid.NewGuid().ToString("N");
            using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var client = new PipeClient(name, lifetime.Token);
            var settings = new GameSettings { Posture = "Standing", CapturePoses = true, AudioVolume = 0.45, RoundTimerEnabled = false };
            foreach (var (command, enabled) in new (string Command, bool? Enabled)[] { ("masterControl", true), ("configure", null), ("masterControl", false) })
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                var server = Task.Run(async () =>
                {
                    await pipe.WaitForConnectionAsync(lifetime.Token);
                    using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, true);
                    using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
                    string line = await reader.ReadLineAsync(lifetime.Token) ?? throw new IOException("No request.");
                    using var request = JsonDocument.Parse(line);
                    var fields = request.RootElement;
                    Require(fields.GetProperty("command").GetString() == command, "The request did not name the expected command.");
                    if (enabled.HasValue)
                    {
                        Require(fields.GetProperty("enabled").GetBoolean() == enabled.Value && fields.EnumerateObject().Count() == 2,
                            "The Master control toggle did not send exactly the command and its typed value.");
                    }
                    else
                    {
                        Require(fields.GetProperty("audioVolume").GetDouble() == 0.45 && !fields.GetProperty("roundTimerEnabled").GetBoolean(),
                            "Live configure omitted gameplay settings.");
                        Require(!fields.TryGetProperty("posture", out _) && !fields.TryGetProperty("capturePoses", out _) &&
                            !fields.TryGetProperty("participantCode", out _) && !fields.TryGetProperty("masterControlEnabled", out _),
                            "Live configure attempted to send a fixed setting.");
                    }
                    bool active = enabled ?? true;
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { ok = true, state = "Playing", canConfigure = active, masterControlEnabled = active }, WireJson.Options));
                }, lifetime.Token);
                var state = enabled.HasValue
                    ? await client.SendAsync(command, masterControlEnabled: enabled)
                    : await client.SendAsync(command, settings, "Skyward", duringRound: true);
                await server;
                Require(state.Ok && state.RoundActive && state.CanConfigure == (enabled ?? true) && state.MasterControlEnabled == (enabled ?? true),
                    "The game did not confirm the expected Master control state.");
            }
            Require(JsonSerializer.Deserialize<GameState>("{\"ok\":true}", WireJson.Options)!.MasterControlEnabled == null,
                "An older executable was mistaken for explicit Master control support.");
        });
        await Check("Game errors remain explicit responses", async () =>
        {
            string name = "SkySuite-test-" + Guid.NewGuid().ToString("N");
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            var server = Task.Run(async () =>
            {
                await pipe.WaitForConnectionAsync(cancel.Token);
                using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, true);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
                await reader.ReadLineAsync(cancel.Token);
                await writer.WriteLineAsync("{\"ok\":false,\"error\":\"Settings are locked during a round.\"}");
            }, cancel.Token);
            using var client = new PipeClient(name, cancel.Token);
            var state = await client.SendAsync("configure"); await server;
            Require(!state.Ok && state.Error == "Settings are locked during a round.", "Error was swallowed.");
        });
        await Check("Unavailable control pipe times out without blocking the UI thread", async () =>
        {
            using var client = new PipeClient("SkySuite-missing-" + Guid.NewGuid().ToString("N"), CancellationToken.None);
            var timer = Stopwatch.StartNew();
            try { await client.SendAsync("state"); throw new Exception("Unavailable pipe unexpectedly connected."); }
            catch (TimeoutException) { Require(timer.Elapsed.TotalSeconds is >= 2.5 and < 5.5, "Timeout was not bounded to approximately 3 seconds."); }
        });
        await Check("Launcher cancellation interrupts an in-flight request", async () =>
        {
            using var cancel = new CancellationTokenSource(80);
            using var client = new PipeClient("SkySuite-cancel-" + Guid.NewGuid().ToString("N"), cancel.Token);
            try { await client.SendAsync("state"); throw new Exception("Cancelled request unexpectedly succeeded."); }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        });
        bool passed = results.All(value => (bool)value.GetType().GetProperty("passed")!.GetValue(value)!);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test-results.json"), JsonSerializer.Serialize(new { passed, tests = results }, new JsonSerializerOptions(WireJson.Options) { WriteIndented = true }));
        return passed ? 0 : 1;
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
