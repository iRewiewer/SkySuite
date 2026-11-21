using System.Text.Json;

namespace SkySuiteLauncher;

internal sealed partial class MainForm
{
    internal void VerifyGameSwitchProfiles()
    {
        if (capturePath == null || process != null || client != null || Visible)
            throw new InvalidOperationException("Game-switch checks require an isolated, unshown capture-mode form.");
        var savedProfiles = GameLocator.Games.ToDictionary(name => name,
            name => new GameProfile { ExecutablePath = preferences.Games[name].ExecutablePath, Settings = preferences.Games[name].Settings!.Copy() });
        string savedGame = game, savedLastGame = preferences.LastGame;
        bool savedDesktop = preferences.Desktop, savedDirty = dirty, savedBusy = busy, savedClosing = closingGameForExit, savedUpdating = updating;
        var savedState = state;
        try
        {
            busy = closingGameForExit = false; state = null;
            var expected = new Dictionary<string, GameSettings>
            {
                ["Cloudreach"] = new()
                {
                    DurationSeconds = 110, DwellSeconds = 4.4, Difficulty = 0, InputMode = 1, LeftController = true, Posture = "LyingDown",
                    AudioChoice = 1, AudioVolume = 0.5, AscentEnabled = true, ShowConfigurationDebug = true,
                    CloudSpeed = 0.24, CloudSize = 1.6, CloudCount = 24, CloudTint = "#224466", CloudDirection = "FromBottom", ShowPlayerScore = false
                },
                ["Rainkeeper"] = new()
                {
                    DurationSeconds = 310, DwellSeconds = 1.2, Difficulty = 1, InputMode = 2, LeftController = false, Posture = "Seated",
                    AudioChoice = 3, AudioVolume = 0.25, AscentEnabled = true, ShowConfigurationDebug = true,
                    CloudSpeed = 0.12, CloudSize = 1, CloudCount = 16, CloudTint = "#F5F6E8", CloudDirection = "Both", ShowPlayerScore = true
                },
                ["Skyward"] = new()
                {
                    DurationSeconds = 210, DwellSeconds = 1.8, Difficulty = 2, InputMode = 0, LeftController = true, Posture = "Standing",
                    AudioChoice = 2, AudioVolume = 0.75, AscentEnabled = false, ShowConfigurationDebug = false,
                    CloudSpeed = 0.12, CloudSize = 1, CloudCount = 16, CloudTint = "#F5F6E8", CloudDirection = "Both", ShowPlayerScore = true
                }
            };
            foreach (var pair in expected) preferences.Games[pair.Key].Settings = pair.Value.Copy();
            FillSettings(); RefreshControls();

            void SwitchAndCheck(string selected)
            {
                string others = SwitchProfilesExcept(selected);
                SelectGame(selected);
                ResetRequire(game == selected && preferences.LastGame == selected, "Game selection did not update the active profile");
                ResetRequire(ResetJson(ReadSettings()) == ResetJson(expected[selected]), "Game selection restored the wrong visible settings for " + selected);
                ResetRequire(ResetJson(Profile.Settings!) == ResetJson(expected[selected]), "Game selection mutated the stored settings for " + selected);
                ResetRequire(SwitchProfilesExcept(selected) == others, "Game selection changed an unrelated profile");
                ResetRequire(preferences.Desktop == savedDesktop, "Game switching changed the global launch mode");
                foreach (var input in settingsControls)
                    ResetRequire(!input.IsDisposed && !settingResets[input].Button.IsDisposed, "Game switching disposed a reused input/reset control");
                foreach (var input in ResetCases(selected).Select(test => test.Input).Append(posture).Distinct())
                    ResetRequire(input.FindForm() == this && settingResets[input].Button.FindForm() == this,
                        "An active setting lost its reset binding after switching to " + selected);
                ResetRequire(dwell.Minimum == (selected == "Cloudreach" ? 0.5m : 1m) && dwell.Maximum == (selected == "Cloudreach" ? 5m : 2m),
                    "Game selection retained another game's dwell limits");
                ResetRequire(posture.Items.Count == (selected == "Cloudreach" ? 1 : 2), "Game selection retained another game's posture choices");
            }

            foreach (string selected in new[] { "Cloudreach", "Skyward", "Cloudreach", "Rainkeeper", "Cloudreach", "Skyward", "Rainkeeper", "Skyward" })
                SwitchAndCheck(selected);

            SwitchAndCheck("Cloudreach");
            string unrelatedBeforeEdit = SwitchProfilesExcept("Cloudreach");
            duration.Value = 127m; cloudSpeed.Value = 0.42m; cloudSize.Value = 210m; cloudDirection.SelectedIndex = 1;
            expected["Cloudreach"].DurationSeconds = 127;
            expected["Cloudreach"].CloudSpeed = 0.42;
            expected["Cloudreach"].CloudSize = 2.1;
            expected["Cloudreach"].CloudDirection = "FromLeft";
            ResetRequire(dirty && ResetJson(Profile.Settings!) == ResetJson(expected["Cloudreach"]), "Local edits were not retained in the active profile");
            ResetRequire(SwitchProfilesExcept("Cloudreach") == unrelatedBeforeEdit, "Editing one profile changed another game");
            foreach (string selected in new[] { "Rainkeeper", "Skyward", "Cloudreach", "Skyward", "Rainkeeper", "Cloudreach" }) SwitchAndCheck(selected);

            // Nested programmatic refresh must not turn a caller's event-suppression guard off.
            string guardedSettings = ResetJson(Profile.Settings!); bool dirtyBeforeGuard = dirty;
            updating = true;
            try
            {
                FillSettings();
                ResetRequire(updating, "FillSettings cleared its caller's updating guard");
                duration.Value += 1;
                ResetRequire(ResetJson(Profile.Settings!) == guardedSettings && dirty == dirtyBeforeGuard,
                    "A guarded UI refresh wrote a setting or changed the local-edit flag");
                FillSettings();
                ResetRequire(updating, "Repeated FillSettings did not preserve the updating guard");
            }
            finally { updating = false; }
            RefreshControls();

            string otherProfiles = SwitchProfilesExcept("Cloudreach");
            ResetRequire(settingResets[dwell].Button.Enabled, "Reused Cloudreach dwell reset was not available");
            ResetSetting(dwell);
            expected["Cloudreach"].DwellSeconds = 1.5;
            ResetRequire(ResetJson(Profile.Settings!) == ResetJson(expected["Cloudreach"]) && SwitchProfilesExcept("Cloudreach") == otherProfiles,
                "A reused reset button restored another profile or changed unrelated settings");
            SwitchAndCheck("Skyward");
            otherProfiles = SwitchProfilesExcept("Skyward");
            ResetSetting(posture);
            expected["Skyward"].Posture = "Seated";
            ResetRequire(ResetJson(Profile.Settings!) == ResetJson(expected["Skyward"]) && SwitchProfilesExcept("Skyward") == otherProfiles,
                "Reused posture reset used another game's profile/default");
        }
        finally
        {
            updating = true;
            foreach (var pair in savedProfiles)
            {
                preferences.Games[pair.Key].ExecutablePath = pair.Value.ExecutablePath;
                preferences.Games[pair.Key].Settings = pair.Value.Settings;
            }
            preferences.Desktop = savedDesktop; preferences.LastGame = savedLastGame;
            game = savedGame; state = savedState; busy = savedBusy; closingGameForExit = savedClosing;
            try { RenderGameSettings(); FillSettings(); dirty = savedDirty; RefreshControls(); }
            finally { updating = savedUpdating; }
        }
    }

    string SwitchProfilesExcept(string selected) => JsonSerializer.Serialize(preferences.Games.Where(pair => pair.Key != selected)
        .ToDictionary(pair => pair.Key, pair => pair.Value), WireJson.Options);
}
