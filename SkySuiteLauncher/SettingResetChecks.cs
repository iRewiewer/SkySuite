using System.Diagnostics;
using System.Text.Json;

namespace SkySuiteLauncher;

internal sealed partial class MainForm
{
    internal void VerifySettingResets()
    {
        if (capturePath == null || process != null || client != null || Visible)
            throw new InvalidOperationException("Reset checks require an isolated, unshown capture-mode form.");
        var savedProfiles = preferences.Games.ToDictionary(pair => pair.Key,
            pair => new GameProfile { ExecutablePath = pair.Value.ExecutablePath, Settings = pair.Value.Settings!.Copy() });
        string savedGame = game, savedLastGame = preferences.LastGame;
        bool savedDesktop = preferences.Desktop, savedDirty = dirty, savedBusy = busy, savedClosing = closingGameForExit;
        var savedState = state;
        try
        {
            busy = closingGameForExit = false;
            state = null;
            foreach (string selected in new[] { "Cloudreach", "Rainkeeper", "Skyward" })
            {
                SelectGame(selected);
                foreach (var test in ResetCases(selected))
                {
                    bool randomSpeed = test.Input == cloudMinSpeed || test.Input == cloudMaxSpeed;
                    bool zoneSpeed = test.Input == rainZoneCloudSpeed;
                    SeedResetProfile(test.Property == nameof(GameSettings.InputMode) ? 0 : 2,
                        randomSpeed, zoneSpeed, timerEnabled: test.Input != roundTimer);
                    var before = ReadSettings();
                    string otherProfiles = OtherResetProfiles();
                    string? executableBefore = Profile.ExecutablePath;
                    var expected = before.Copy();
                    typeof(GameSettings).GetProperty(test.Property)!.SetValue(expected, test.Default);
                    ResetRequire(test.Input.Enabled && settingResets[test.Input].Button.Enabled,
                        selected + " reset was disabled for nondefault " + test.Property);
                    ResetSetting(test.Input);
                    ResetRequire(ResetJson(Profile.Settings!) == ResetJson(expected),
                        selected + " reset changed the wrong field or used the wrong default for " + test.Property);
                    ResetRequire(ResetJson(ReadSettings()) == ResetJson(expected), "Reset model and visible controls disagree for " + test.Property);
                    ResetRequire(OtherResetProfiles() == otherProfiles, "Reset changed another game's profile");
                    ResetRequire(Profile.ExecutablePath == executableBefore && preferences.Desktop == savedDesktop,
                        "Reset changed the game executable or global launch mode");
                    ResetRequire(!settingResets[test.Input].Button.Enabled, "A setting already at default still has an enabled reset");
                    string after = ResetJson(Profile.Settings!);
                    ResetSetting(test.Input);
                    ResetRequire(ResetJson(Profile.Settings!) == after, "Reset at default mutated settings");
                    if (test.Input == volume) ResetRequire(volume.Value == 28m, "Volume reset did not show 28 percent");
                    if (test.Input == cloudSize) ResetRequire(cloudSize.Value == 100m, "Cloud size reset did not show 100 percent");
                    if (test.Input == cloudTint)
                        ResetRequire(cloudTint.Text == "#F5F6E8" && cloudTint.BackColor.ToArgb() == ColorTranslator.FromHtml("#F5F6E8").ToArgb(),
                            "Tint reset did not restore both the hex value and visible swatch");
                    if (test.Input == interaction) ResetRequire(dwell.Enabled && hand.Enabled, "Interaction reset did not re-enable both input settings");
                    if (test.Input == roundTimer)
                    {
                        ResetRequire(duration.Enabled && duration.Value == 90m, "Re-enabling the round limit lost the saved duration");
                    }
                }
                SeedResetProfile(2, timerEnabled: false);
                CheckResetBlocked(duration, "untimed round");
            }

            SelectGame("Cloudreach");
            SeedResetProfile(0);
            CheckResetBlocked(dwell, "controller-only dwell");
            CheckResetBlocked(posture, "fixed Cloudreach posture");
            SeedResetProfile(1);
            CheckResetBlocked(hand, "head-only controller selection");
            SeedResetProfile(2);
            busy = true; RefreshControls(); CheckResetBlocked(duration, "busy command");
            busy = false; closingGameForExit = true; RefreshControls(); CheckResetBlocked(duration, "closing game");
            closingGameForExit = false;

            // An open-process probe exercises the actual lock predicate without starting or controlling any game.
            using (var openProbe = Process.GetCurrentProcess())
            {
                process = openProbe;
                try
                {
                    foreach (var locked in new[]
                    {
                        new GameState { State = "Playing", CanConfigure = false },
                        new GameState { State = "Paused", CanConfigure = false },
                        new GameState { State = "Results", CanConfigure = false, Finalizing = true },
                        new GameState { State = "Ready", CanConfigure = false, WorldReady = false }
                    })
                    {
                        state = locked; RefreshControls(); CheckResetBlocked(duration, locked.State + (locked.Finalizing ? " export" : " lock"));
                        CheckResetBlocked(roundTimer, locked.State + " timer lock");
                    }
                    foreach (string editableState in new[] { "Ready", "Results" })
                    {
                        state = new GameState { State = editableState, CanConfigure = true, WorldReady = true };
                        SeedResetProfile(2);
                        ResetRequire(settingResets[duration].Button.Enabled, "Reset remained locked in editable " + editableState);
                        ResetSetting(duration);
                        ResetRequire(Profile.Settings!.DurationSeconds == 180 && dirty, "Editable reset did not retain a pending local setting");
                    }
                }
                finally { process = null; state = null; }
            }

            foreach (string selected in new[] { "Cloudreach", "Skyward", "Rainkeeper", "Cloudreach", "Rainkeeper", "Skyward" })
            {
                SelectGame(selected); SeedResetProfile(2);
                foreach (var reset in settingResets.Values) ResetRequire(!reset.Button.IsDisposed, "Game switching disposed a reusable reset button");
                ResetSetting(dwell);
                ResetRequire(dwell.Value == 1.5m && Profile.Settings!.DwellSeconds == 1.5, "Game switching retained the wrong dwell reset mapping");
                if (selected != "Cloudreach")
                {
                    ResetSetting(posture);
                    ResetRequire(posture.SelectedIndex == 0 && Profile.Settings!.Posture == "Seated", "Posture reset used another game's default");
                }
            }
        }
        finally
        {
            process = null;
            foreach (var pair in savedProfiles)
            {
                preferences.Games[pair.Key].ExecutablePath = pair.Value.ExecutablePath;
                preferences.Games[pair.Key].Settings = pair.Value.Settings;
            }
            preferences.Desktop = savedDesktop;
            preferences.LastGame = savedLastGame;
            game = savedGame; state = savedState; busy = savedBusy; closingGameForExit = savedClosing;
            RenderGameSettings(); FillSettings(); dirty = savedDirty; RefreshControls();
        }
    }

    IEnumerable<(Control Input, string Property, object Default)> ResetCases(string selected)
    {
        yield return (duration, nameof(GameSettings.DurationSeconds), 180d);
        yield return (roundTimer, nameof(GameSettings.RoundTimerEnabled), true);
        yield return (playerTimer, nameof(GameSettings.ShowPlayerTimer), false);
        yield return (interaction, nameof(GameSettings.InputMode), 2);
        yield return (hand, nameof(GameSettings.LeftController), false);
        yield return (sound, nameof(GameSettings.AudioChoice), 0);
        yield return (volume, nameof(GameSettings.AudioVolume), 0.28d);
        yield return (capturePoses, nameof(GameSettings.CapturePoses), false);
        yield return (configurationDebug, nameof(GameSettings.ShowConfigurationDebug), false);
        yield return (dwell, nameof(GameSettings.DwellSeconds), 1.5d);
        yield return (useCloudSpawnBoxes, nameof(GameSettings.UseCloudSpawnBoxes), selected == "Cloudreach");
        if (selected == "Cloudreach")
        {
            yield return (cloudSpeed, nameof(GameSettings.CloudSpeed), 0.12d);
            yield return (cloudRandomSpeed, nameof(GameSettings.CloudRandomSpeed), true);
            yield return (cloudMinSpeed, nameof(GameSettings.CloudMinSpeed), 0.5d);
            yield return (cloudMaxSpeed, nameof(GameSettings.CloudMaxSpeed), 1.0d);
            yield return (cloudSize, nameof(GameSettings.CloudSize), 1d);
            yield return (cloudCount, nameof(GameSettings.CloudCount), 64);
            yield return (cloudTint, nameof(GameSettings.CloudTint), "#F5F6E8");
            yield return (cloudDirection, nameof(GameSettings.CloudDirection), "Both");
            yield return (cloudRotation, nameof(GameSettings.CloudRotation), false);
            yield return (staggeredCloudArrivals, nameof(GameSettings.StaggeredCloudArrivals), true);
            yield return (playerScore, nameof(GameSettings.ShowPlayerScore), true);
        }
        else
        {
            yield return (posture, nameof(GameSettings.Posture), "Seated");
            yield return (difficulty, nameof(GameSettings.Difficulty), 0);
            yield return (cloudBoxDirection, nameof(GameSettings.CloudBoxDirection), "FromLeft");
            if (selected == "Rainkeeper")
            {
                yield return (rainCloudSpeed, nameof(GameSettings.RainCloudSpeed), 0.8d);
                yield return (rainGardenCloudSpacing, nameof(GameSettings.RainGardenCloudSpacing), 19d);
                yield return (rainSkyCloudsPerAltitude, nameof(GameSettings.RainSkyCloudsPerAltitude), 8);
                yield return (rainUseZoneCloudSpeed, nameof(GameSettings.RainUseZoneCloudSpeed), true);
                yield return (rainZoneCloudSpeed, nameof(GameSettings.RainZoneCloudSpeed), 0.2d);
            }
            else
            {
                yield return (ascent, nameof(GameSettings.AscentEnabled), true);
                yield return (platformSpeed, nameof(GameSettings.PlatformSpeedMultiplier), 1d);
            }
        }
    }

    void SeedResetProfile(int mode, bool randomSpeed = false, bool zoneSpeed = false, bool timerEnabled = true)
    {
        Profile.Settings = new GameSettings
        {
            DurationSeconds = 90, RoundTimerEnabled = timerEnabled, ShowPlayerTimer = true, DwellSeconds = game == "Cloudreach" ? 3.5 : 1.8,
            Difficulty = game == "Cloudreach" ? 0 : 2,
            InputMode = mode, LeftController = true, Posture = game == "Cloudreach" ? "LyingDown" : "Standing",
            CloudBoxDirection = "FromRight",
            AudioChoice = 4, AudioVolume = 0.75, AscentEnabled = false, ShowConfigurationDebug = true, CapturePoses = true,
            PlatformSpeedMultiplier = 1.7,
            CloudRotation = true, UseCloudSpawnBoxes = game != "Cloudreach", StaggeredCloudArrivals = game != "Cloudreach",
            CloudRandomSpeed = randomSpeed, CloudMinSpeed = 0.16, CloudMaxSpeed = 0.65,
            CloudSpeed = 0.36, CloudSize = 1.75, CloudCount = 29, CloudTint = "#112233", CloudDirection = "FromTop", ShowPlayerScore = false,
            RainCloudSpeed = 1.2, RainGardenCloudSpacing = 15.5, RainSkyCloudsPerAltitude = 11,
            RainUseZoneCloudSpeed = zoneSpeed, RainZoneCloudSpeed = 0.65
        };
        dirty = false; FillSettings(); RefreshControls();
    }

    void CheckResetBlocked(Control input, string reason)
    {
        string before = ResetJson(Profile.Settings!);
        ResetRequire(!input.Enabled && !settingResets[input].Button.Enabled, "Reset was enabled during " + reason);
        ResetSetting(input);
        ResetRequire(ResetJson(Profile.Settings!) == before, "Blocked reset mutated settings during " + reason);
    }

    string OtherResetProfiles() => JsonSerializer.Serialize(preferences.Games.Where(pair => pair.Key != game)
        .ToDictionary(pair => pair.Key, pair => pair.Value), WireJson.Options);
    static string ResetJson(GameSettings settings) => JsonSerializer.Serialize(settings, WireJson.Options);
    static void ResetRequire(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
