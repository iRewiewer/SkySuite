using System.Diagnostics;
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
        string savedGame = game, savedLastGame = preferences.LastGame, savedCode = participantCode.Text;
        bool savedDesktop = preferences.Desktop, savedDirty = dirty, savedBusy = busy, savedClosing = closingGameForExit, savedUpdating = updating;
        bool savedMasterControl = masterControl.Checked;
        var savedState = state;
        try
        {
            busy = closingGameForExit = false; state = null;
            var expected = new Dictionary<string, GameSettings>
            {
                ["Cloudreach"] = new()
                {
                    DurationSeconds = 110, ShowPlayerTimer = true, DwellSeconds = 4.4, Difficulty = 0, InputMode = 1, LeftController = true, Posture = "LyingDown",
                    AudioChoice = 1, AudioVolume = 0.5, AscentEnabled = true, ShowConfigurationDebug = true,
                    CloudSpeed = 0.24, CloudRandomSpeed = true, CloudMinSpeed = 0.16, CloudMaxSpeed = 0.45,
                    CloudSize = 1.6, CloudCount = 24, CloudTint = "#224466", CloudDirection = "FromBottom",
                    StaggeredCloudArrivals = false, UseCloudSpawnBoxes = false, ShowPlayerScore = false
                },
                ["Rainkeeper"] = new()
                {
                    DurationSeconds = 310, RoundTimerEnabled = false, DwellSeconds = 1.2, Difficulty = 1, InputMode = 2,
                    LeftController = false, Posture = "Seated",
                    AudioChoice = 3, AudioVolume = 0.25, AscentEnabled = true, ShowConfigurationDebug = true, CapturePoses = true,
                    CloudSpeed = 0.12, CloudSize = 1, CloudCount = 16, CloudTint = "#F5F6E8", CloudDirection = "Both", ShowPlayerScore = true,
                    RainCloudSpeed = 1.1, RainGardenCloudSpacing = 14.5, RainSkyCloudsPerAltitude = 10,
                    RainUseZoneCloudSpeed = true, RainZoneCloudSpeed = 0.55, CloudBoxDirection = "FromBottom"
                },
                ["Skyward"] = new()
                {
                    DurationSeconds = 210, ShowPlayerTimer = false, DwellSeconds = 1.8, Difficulty = 2, InputMode = 0, LeftController = true, Posture = "Standing",
                    AudioChoice = 2, AudioVolume = 0.75, AscentEnabled = false, ShowConfigurationDebug = false,
                    PlatformSpeedMultiplier = 1.45, CloudBoxDirection = "FromTop",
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
                ResetRequire(roundTimer.Checked == expected[selected].RoundTimerEnabled && duration.Enabled == roundTimer.Checked,
                    "Game selection did not restore the round timer state for " + selected);
                ResetRequire(playerTimer.Checked == expected[selected].ShowPlayerTimer && playerTimer.Enabled,
                    "Game selection did not restore an independently editable player timer for " + selected);
                ResetRequire(reportsFolder.Enabled && !report.Enabled, "The saved reports folder must be available with the game closed.");
                ResetRequire(capturePoses.Checked == expected[selected].CapturePoses,
                    "Game selection did not restore the motion recording preference for " + selected);
                ResetRequire(SwitchProfilesExcept(selected) == others, "Game selection changed an unrelated profile");
                ResetRequire(preferences.Desktop == savedDesktop, "Game switching changed the global launch mode");
                foreach (var input in settingsControls)
                    ResetRequire(!input.IsDisposed && !settingResets[input].Button.IsDisposed, "Game switching disposed a reused input/reset control");
                foreach (var input in ResetCases(selected).Select(test => test.Input).Append(posture).Distinct())
                    ResetRequire(input.FindForm() == this && settingResets[input].Button.FindForm() == this,
                        "An active setting lost its reset binding after switching to " + selected);
                ResetRequire(dwell.Minimum == (selected == "Cloudreach" ? 0.5m : 1m) && dwell.Maximum == GameSettings.MaximumScalarTuning,
                    "Game selection retained another game's dwell limits");
                ResetRequire(posture.Items.Count == (selected == "Cloudreach" ? 1 : 2), "Game selection retained another game's posture choices");
            }

            foreach (string selected in new[] { "Cloudreach", "Skyward", "Cloudreach", "Rainkeeper", "Cloudreach", "Skyward", "Rainkeeper", "Skyward" })
                SwitchAndCheck(selected);

            string otherSkywardProfiles = SwitchProfilesExcept("Skyward");
            ResetRequire(platformSpeed.Enabled && !ascent.Checked, "Platform speed was unavailable while the lookout was stationary.");
            platformSpeed.Value = 1.2m;
            cloudBoxDirection.SelectedIndex = 1;
            expected["Skyward"].PlatformSpeedMultiplier = 1.2;
            expected["Skyward"].CloudBoxDirection = "FromRight";
            ResetRequire(Profile.Settings!.PlatformSpeedMultiplier == 1.2 && Profile.Settings.CloudBoxDirection == "FromRight" &&
                SwitchProfilesExcept("Skyward") == otherSkywardProfiles, "Editing Skyward's settings crossed a profile or failed to save.");

            SwitchAndCheck("Rainkeeper");
            string otherRainProfiles = SwitchProfilesExcept("Rainkeeper");
            ResetRequire(rainZoneCloudSpeed.Enabled && activeGameSettings.Contains(rainZoneCloudSpeed), "Zone speed was unavailable while its override was enabled.");
            rainUseZoneCloudSpeed.Checked = false;
            ResetRequire(!rainZoneCloudSpeed.Enabled && !activeGameSettings.Contains(rainZoneCloudSpeed), "Zone speed remained available while following shared speed.");
            rainCloudSpeed.Value = 1.3m;
            rainUseZoneCloudSpeed.Checked = true;
            ResetRequire(rainZoneCloudSpeed.Value == 0.55m, "Toggling the zoning option lost the saved override value.");
            expected["Rainkeeper"].RainCloudSpeed = 1.3;
            ResetRequire(SwitchProfilesExcept("Rainkeeper") == otherRainProfiles, "Editing Rainkeeper clouds changed another game profile.");
            SwitchAndCheck("Skyward"); SwitchAndCheck("Rainkeeper");

            SwitchAndCheck("Cloudreach");
            string unrelatedBeforeEdit = SwitchProfilesExcept("Cloudreach");
            ResetRequire(!cloudSpeed.Enabled && cloudMinSpeed.Enabled && cloudMaxSpeed.Enabled, "Random speed did not activate its range controls.");
            cloudMinSpeed.Value = 0.60m;
            ResetRequire(cloudMaxSpeed.Value == 0.60m && Profile.Settings!.CloudMaxSpeed == 0.60, "Increasing minimum speed past maximum left an invalid range.");
            cloudMaxSpeed.Value = 0.30m;
            ResetRequire(cloudMinSpeed.Value == 0.30m && Profile.Settings!.CloudMinSpeed == 0.30, "Decreasing maximum speed past minimum left an invalid range.");
            cloudRandomSpeed.Checked = false;
            ResetRequire(cloudSpeed.Enabled && !cloudMinSpeed.Enabled && !cloudMaxSpeed.Enabled, "Fixed speed did not resume using its own control.");
            expected["Cloudreach"].CloudRandomSpeed = false;
            expected["Cloudreach"].CloudMinSpeed = expected["Cloudreach"].CloudMaxSpeed = 0.30;
            duration.Value = 127m; cloudSpeed.Value = 0.42m; cloudSize.Value = 210m; cloudDirection.SelectedIndex = 1;
            roundTimer.Checked = false;
            playerTimer.Checked = false;
            expected["Cloudreach"].DurationSeconds = 127;
            expected["Cloudreach"].RoundTimerEnabled = false;
            expected["Cloudreach"].ShowPlayerTimer = false;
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

            ResetRequire(launch.Enabled && !capturePoses.Checked, "The default recording preference prevented launching a closed game.");
            ResetRequire(masterControl.Enabled && !masterControl.Checked, "A new launcher did not start with Master control available and off.");
            ResetRequire(!resetScene.Enabled && stop.Parent == resetScene.Parent &&
                resetScene.Parent!.Controls.GetChildIndex(resetScene) == stop.Parent!.Controls.GetChildIndex(stop) + 1,
                "Scene reset must be disabled with the game closed and appear next to Stop round.");
            ResetRequire(participantCode.Text.Length == 0, "A new launcher started with a participant code already present.");
            participantCode.Text = "P014";
            masterControl.Checked = true;
            SwitchAndCheck("Rainkeeper");
            SwitchAndCheck("Skyward");
            ResetRequire(participantCode.Text == "P014" && launch.Enabled, "A valid code did not carry over across game switches.");
            ResetRequire(masterControl.Checked && !ResetJson(Profile.Settings!).Contains("masterControl", StringComparison.OrdinalIgnoreCase),
                "Master control did not carry across game switches or leaked into the game profile.");
            masterControl.Checked = false;
            participantCode.Text = "P 014";
            ResetRequire(!launch.Enabled && participantHelp.Text == ParticipantCodes.InvalidMessage,
                "Invalid input did not visibly prevent launching the game.");
            participantCode.Clear();
            using var currentProcess = Process.GetCurrentProcess();
            process = currentProcess;
            try
            {
                dirty = false;
                var legacyReady = new GameState { WorldReady = true, CanConfigure = true, CanStart = true, Settings = new ReportedGameSettings() };
                AcceptState(legacyReady);
                ResetRequire(!start.Enabled && settingsHint.Text.Contains("Update the game build", StringComparison.Ordinal),
                    "A legacy game allowed starting with recording unchecked or did not show the compatibility hint.");
                ResetRequire(!masterControl.Enabled && !masterControl.Checked, "The launcher allowed Master control on an older executable.");
                ResetRequire(!resetScene.Enabled, "The launcher allowed scene reset on an older executable.");
                ResetRequire(!playerTimer.Enabled && !playerTimer.Checked && !Profile.Settings!.ShowPlayerTimer,
                    "A legacy build enabled or overwrote the saved timer display preference.");
                capturePoses.Checked = true;
                ResetRequire(start.Enabled && Profile.Settings!.CapturePoses,
                    "Opting in did not enable starting a legacy game or update the saved choice.");
                dirty = false;
                AcceptState(legacyReady);
                ResetRequire(start.Enabled && capturePoses.Checked && Profile.Settings!.CapturePoses,
                    "A legacy state poll cleared the operator's recording choice.");
                participantCode.Text = "P014";
                ResetRequire(!start.Enabled && !apply.Enabled && participantHelp.Text.Contains("Update the game build", StringComparison.Ordinal),
                    "A legacy game allowed a coded round or did not explain how to proceed.");

                capturePoses.Checked = false;
                dirty = false;
                var staleReady = new GameState
                {
                    WorldReady = true, CanConfigure = true, CanStart = true,
                    Settings = new ReportedGameSettings { CapturePoses = true, ParticipantCode = "Another-Code" }
                };
                AcceptState(staleReady);
                ResetRequire(start.Enabled && !capturePoses.Checked && !Profile.Settings!.CapturePoses && staleReady.Settings.CapturePoses,
                    "The launcher failed to distinguish the saved choice from an older game state.");
                ResetRequire(participantCode.Text == "P014" && settingsHint.Text == "Changes pending." &&
                    Profile.Settings is ReportedGameSettings { ParticipantCode: null }, "A stale code from the game replaced or leaked into the launcher profile.");
                participantCode.Text = new string('P', 33);
                ResetRequire(!start.Enabled && !apply.Enabled && participantHelp.Text == ParticipantCodes.InvalidMessage,
                    "Oversized input did not visibly prevent starting or applying settings.");
                participantCode.Text = "P014";
                var playing = new GameState
                {
                    State = "Playing", WorldReady = true, CanStop = true, CanResetScene = true, HeadTracked = true, MasterControlEnabled = false,
                    Settings = new ReportedGameSettings { CapturePoses = false, ParticipantCode = "P014", UseCloudSpawnBoxes = true, ShowPlayerTimer = true }
                };
                AcceptState(playing);
                ResetRequire(!participantCode.Enabled && !apply.Enabled && participantCode.Text == "P014",
                    "The participant code could change during a round.");
                ResetRequire(masterControl.Enabled && !duration.Enabled && !volume.Enabled && !useCloudSpawnBoxes.Enabled && !playerTimer.Enabled && !calibrate.Enabled,
                    "Master control off allowed live changes, or could not be switched on during play.");
                ResetRequire(resetScene.Enabled && stop.Enabled, "Playing rounds must allow Stop round and scene reset independently.");
                ShowMasterControl(true);
                RefreshControls();
                ResetRequire(!apply.Enabled && !volume.Enabled, "The visible checkbox unlocked live settings before the game confirmed the change.");
                playing.MasterControlEnabled = true;
                playing.CanConfigure = true;
                AcceptState(playing);
                ResetRequire(apply.Enabled && duration.Enabled && volume.Enabled && platformSpeed.Enabled &&
                    useCloudSpawnBoxes.Enabled && playerTimer.Enabled && masterControl.Checked,
                    "A confirmed Master control change did not unlock gameplay settings.");
                ResetRequire(!participantCode.Enabled && !capturePoses.Enabled && !posture.Enabled && !calibrate.Enabled && !start.Enabled,
                    "Master control unlocked a round's fixed settings or start/calibration.");
                playing.State = "Paused";
                AcceptState(playing);
                ResetRequire(apply.Enabled && volume.Enabled && !posture.Enabled, "A paused round did not retain Master control scope.");
                ResetRequire(resetScene.Enabled, "Paused rounds must allow scene reset.");
                playing.MasterControlEnabled = false;
                playing.CanConfigure = false;
                AcceptState(playing);
                ResetRequire(!masterControl.Checked && !apply.Enabled && !volume.Enabled, "After Master control was turned off, gameplay settings remained unlocked.");
                playing.ReportPath = "last-report.html";
                AcceptState(playing);
                string settingsBeforeReset = ResetJson(Profile.Settings!);
                var resetting = new GameState
                {
                    State = "Paused", SceneResetting = true, Finalizing = true,
                    CanConfigure = true, CanStart = true, CanStop = true, CanResetScene = true,
                    Settings = new ReportedGameSettings()
                };
                AcceptState(resetting);
                ResetRequire(!resetScene.Enabled && !start.Enabled && !pause.Enabled && !stop.Enabled && !apply.Enabled &&
                    !masterControl.Enabled && closeGame.Enabled && stateLabel.Text == "Resetting scene…" && report.Enabled,
                    "Scene reset did not lock conflicting controls while keeping Close game and the last report available.");
                ResetRequire(ResetJson(Profile.Settings!) == settingsBeforeReset,
                    "Transient scene loading overwrote the game profile.");
                ShowConnectedStatus(resetting);
                ResetRequire(status.Text == "Saving the round before reset…",
                    "Scene reset did not explain that the active round was being saved.");
                resetting.Finalizing = false;
                resetting.IsXR = true;
                resetting.Notice = "Waiting for headset tracking…";
                AcceptState(resetting);
                ShowConnectedStatus(resetting);
                ResetRequire(status.Text == resetting.Notice && closeGame.Enabled && !resetScene.Enabled,
                    "The launcher hid the headset tracking wait or locked the recovery control during reset.");
                staleReady.CanResetScene = true;
                staleReady.ReportPath = playing.ReportPath;
                AcceptState(staleReady);
                ResetRequire(participantCode.Enabled && resetScene.Enabled && report.Enabled,
                    "The scene returned to Ready without restoring operator controls or the last report link.");
            }
            finally
            {
                process = null;
            }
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
            try
            {
                RenderGameSettings(); FillSettings(); participantCode.Text = savedCode;
                ShowMasterControl(savedMasterControl); dirty = savedDirty; RefreshControls();
            }
            finally { updating = savedUpdating; }
        }
    }

    string SwitchProfilesExcept(string selected) => JsonSerializer.Serialize(preferences.Games.Where(pair => pair.Key != selected)
        .ToDictionary(pair => pair.Key, pair => pair.Value), WireJson.Options);
}
