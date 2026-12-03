using System.Diagnostics;
using System.Text.Json;

namespace SkySuiteLauncher;

// Opt-in diagnostics: hidden form, no game process or preference writes.
internal static class UiPerformance
{
    static readonly Stopwatch clock = new();
    static readonly List<object> marks = new();
    static readonly Dictionary<string, List<double>> samples = new();
    static string? output;
    static DateTime managedEntryUtc;
    internal static bool Enabled => output != null;

    internal static void Start(string path) { output = path; managedEntryUtc = DateTime.UtcNow; clock.Restart(); Mark("managedEntry"); }
    internal static void Mark(string name) { if (Enabled) marks.Add(new { name, milliseconds = clock.Elapsed.TotalMilliseconds }); }
    internal static IDisposable Measure(string name) => new Measurement(name);

    sealed class Measurement(string name) : IDisposable
    {
        readonly long started = Enabled ? Stopwatch.GetTimestamp() : 0;
        public void Dispose()
        {
            if (started == 0) return;
            if (!samples.TryGetValue(name, out var values)) samples[name] = values = new();
            values.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    internal static async Task RunAsync(MainForm form)
    {
        await Task.Yield();
        form.Update();
        Mark("firstPaintCompleted");
        var gameSwitches = await form.ProfileGameSwitchesAsync();
        Mark("gameSwitchProbeCompleted");
        var resizes = new List<object>();
        foreach (int width in new[] { 1100, 1000, 900, 800, 680, 800, 900, 1000, 1100 })
        {
            var watch = Stopwatch.StartNew();
            form.ClientSize = new Size(form.LogicalToDeviceUnits(width), form.LogicalToDeviceUnits(760));
            double synchronousMs = watch.Elapsed.TotalMilliseconds;
            await Task.Delay(30);
            resizes.Add(new { logicalWidth = width, synchronousMs, settledMs = watch.Elapsed.TotalMilliseconds });
        }
        // Include the trailing debounced resize reconciliation after the last drag step.
        await Task.Delay(150);
        Mark("resizeProbeCompleted");
        var operations = samples.ToDictionary(pair => pair.Key, pair => new
        {
            count = pair.Value.Count, totalMs = pair.Value.Sum(), maxMs = pair.Value.Max(),
            medianMs = pair.Value.Order().ElementAt(pair.Value.Count / 2)
        });
        Directory.CreateDirectory(Path.GetDirectoryName(output!)!);
        using var process = Process.GetCurrentProcess();
        File.WriteAllText(output!, JsonSerializer.Serialize(new { deviceDpi = form.DeviceDpi, managedEntryUtc,
            preManagedStartupMs = (managedEntryUtc - process.StartTime.ToUniversalTime()).TotalMilliseconds,
            marks, operations, gameSwitches, resizes }, WireJson.Options));
    }
}

internal sealed partial class MainForm
{
    internal async Task<List<object>> ProfileGameSwitchesAsync()
    {
        if (capturePath == null || process != null || client != null)
            throw new InvalidOperationException("Game-switch profiling requires an isolated form.");
        var result = new List<object>();
        foreach (string selected in new[] { "Rainkeeper", "Skyward", "Cloudreach", "Rainkeeper", "Cloudreach", "Skyward", "Rainkeeper", "Cloudreach" })
        {
            string previous = game;
            var watch = Stopwatch.StartNew();
            SelectGame(selected);
            double synchronousMs = watch.Elapsed.TotalMilliseconds;
            await Task.Delay(150);
            Update();
            double settledMs = watch.Elapsed.TotalMilliseconds;
            string? layoutError = null;
            try
            {
                if (cloudSpeed.Visible != (selected == "Cloudreach") || difficulty.Visible != (selected != "Cloudreach") ||
                    playerScore.Visible != (selected == "Cloudreach") || ascent.Visible != (selected == "Skyward") ||
                    platformSpeed.Visible != (selected == "Skyward") || !dwell.Visible)
                    throw new InvalidOperationException("The wrong game settings are visible for " + selected);
                LayoutChecks.Verify(this);
            }
            catch (Exception exception) { layoutError = exception.Message; }
            result.Add(new { from = previous, to = selected, synchronousMs, settledMs, layoutError });
        }
        return result;
    }
}
