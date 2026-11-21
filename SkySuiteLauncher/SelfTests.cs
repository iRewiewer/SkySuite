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
            Require(settings.DurationSeconds == 1800 && settings.DwellSeconds == 0.5 && settings.Posture == "LyingDown" && settings.AudioVolume == 0.28 && settings.InputMode == 2, "Normalization failed.");
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(settings.Fields("Cloudreach"), WireJson.Options));
            Require(json.RootElement.GetProperty("durationSeconds").ValueKind == JsonValueKind.Number, "Duration must be a JSON number.");
            Require(json.RootElement.GetProperty("leftController").ValueKind is JsonValueKind.True or JsonValueKind.False, "Controller selection must be a JSON boolean.");
            Require(!json.RootElement.TryGetProperty("ascentEnabled", out _) && settings.Fields("Skyward").ContainsKey("ascentEnabled"), "Ascent must only be sent for Skyward.");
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
        await Check("Cloudreach controls preserve defaults, explicit values and game-specific protocol types", () =>
        {
            var preferences = LocalStore.Parse("{\"games\":{\"Cloudreach\":{\"settings\":{\"difficulty\":2,\"dwellSeconds\":4}}}}");
            var cloud = preferences.Games["Cloudreach"].Settings!;
            Require(cloud.ShowPlayerScore && cloud.CloudSpeed == 0.12 && cloud.CloudSize == 1 && cloud.CloudCount == 16 && cloud.CloudTint == "#F5F6E8" && cloud.CloudDirection == "Both", "Old preferences did not receive the new Cloudreach defaults.");
            Require(cloud.Difficulty == 0 && cloud.DwellSeconds == 4, "Cloudreach must use explicit speed and its extended dwell range.");
            cloud.CloudSpeed = 0.36; cloud.CloudSize = 1.25; cloud.CloudCount = 28; cloud.CloudTint = "#23ABCD"; cloud.CloudDirection = "FromTop"; cloud.ShowPlayerScore = false;
            var restored = LocalStore.Parse(JsonSerializer.Serialize(preferences, WireJson.Options)).Games["Cloudreach"].Settings!;
            Require(restored.CloudSpeed == 0.36 && restored.CloudSize == 1.25 && restored.CloudCount == 28 && restored.CloudTint == "#23ABCD" && restored.CloudDirection == "FromTop" && !restored.ShowPlayerScore, "Cloudreach preferences lost an explicit value.");
            using var fields = JsonDocument.Parse(JsonSerializer.Serialize(restored.Fields("Cloudreach"), WireJson.Options));
            Require(fields.RootElement.GetProperty("cloudSpeed").ValueKind == JsonValueKind.Number && fields.RootElement.GetProperty("cloudCount").GetInt32() == 28 && fields.RootElement.GetProperty("cloudTint").GetString() == "#23ABCD" && fields.RootElement.GetProperty("showPlayerScore").ValueKind == JsonValueKind.False, "Cloudreach wire types changed.");
            Require(!restored.Fields("Skyward").ContainsKey("cloudSpeed") && !restored.Fields("Rainkeeper").ContainsKey("showPlayerScore"), "Cloudreach-only keys leaked to another game.");
            restored.CloudSpeed = -1; restored.CloudSize = 9; restored.CloudCount = 100; restored.CloudTint = "red"; restored.CloudDirection = "FromWest"; restored.DwellSeconds = 8;
            restored.Normalize("Cloudreach");
            Require(restored.CloudSpeed == 0.02 && restored.CloudSize == 2.5 && restored.CloudCount == 48 && restored.CloudTint == "#F5F6E8" && restored.CloudDirection == "Both" && restored.DwellSeconds == 5, "Cloudreach ranges were not enforced.");
            var other = new GameSettings { Difficulty = 2, DwellSeconds = 5 }; other.Normalize("Rainkeeper");
            Require(other.Difficulty == 2 && other.DwellSeconds == 2, "Other games' difficulty/dwell behavior changed.");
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
                await writer.WriteLineAsync("{\"ok\":true,\"game\":\"Skyward\",\"state\":\"Ready\",\"worldReady\":true,\"canConfigure\":true,\"canStart\":true,\"settings\":{\"durationSeconds\":180,\"dwellSeconds\":1.5,\"posture\":\"Standing\",\"ascentEnabled\":false}}");
            }, lifetime.Token);
            using var client = new PipeClient(name, lifetime.Token);
            var state = await client.SendAsync("configure", new GameSettings { Posture = "Standing", AscentEnabled = false }, "Skyward");
            await server;
            Require(state.Ok && state.WorldReady && state.CanConfigure && state.CanStart && state.Settings?.AscentEnabled == false && state.Settings.Posture == "Standing", "State response did not deserialize.");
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
