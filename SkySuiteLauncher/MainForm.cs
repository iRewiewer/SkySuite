using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace SkySuiteLauncher;

internal sealed partial class MainForm : Form
{
    const int VisibleGameSettingRows = 9;
    const string CaptureOffUnconfirmed = "The game could not confirm motion recording is off. Update the game build or enable recording before starting.";
    const string ParticipantCodeUnconfirmed = "The game did not confirm the participant code. Update the game build or leave the code blank before starting.";
    const string ParticipantCodeHelp = "Use a pseudonymous code without names. Leave blank to skip.";
    const string MasterControlUnsupported = "Master control requires an updated game build.";
    static readonly Color Ink = Color.FromArgb(33, 64, 61), Muted = Color.FromArgb(100, 120, 115);
    static readonly Color Teal = Color.FromArgb(38, 103, 92), Pale = Color.FromArgb(231, 239, 233);
    readonly Preferences preferences = LocalStore.Load();
    readonly CancellationTokenSource lifetime = new();
    readonly System.Windows.Forms.Timer pollTimer = new() { Interval = 500 };
    readonly System.Windows.Forms.Timer layoutTimer = new() { Interval = 100 };
    readonly List<GroupBox> layoutGroups = new();
    readonly Dictionary<string, Button> gameButtons = new();
    readonly List<Control> settingsControls = new();
    readonly Dictionary<Control, RowStyle> inputRows = new();
    readonly Dictionary<Control, Label> fieldCaptions = new();
    readonly Dictionary<Control, Control> gameSettingFields = new();
    readonly HashSet<Control> activeGameSettings = new();
    TableLayoutPanel? gameSettingsGrid;
    readonly Dictionary<Control, SettingReset> settingResets = new();
    readonly string? capturePath;
    readonly RowStyle statusAreaRow = new(SizeType.AutoSize);
    readonly RowStyle noticeLineRow = new(SizeType.AutoSize);
    readonly RowStyle statusLineRow = new(SizeType.AutoSize);
    readonly ToolTip tooltips = new();
    readonly double captureFontScale;
    readonly bool captureMinimum;
    double activeFontScale = 1;
    bool initialLayout = true;
    TableLayoutPanel? settingsSections;
    TableLayoutPanel? rootLayout;
    Control? commonSection;
    bool settingsStacked, arrangingSections, layoutReconcileRunning, dpiReconcileQueued;
    SwitchLayoutBatch? switchLayoutBatch;
    readonly ComboBox posture = Choice("Lying down", "Seated", "Standing");
    readonly ComboBox difficulty = Choice("Easy", "Medium", "Hard");
    readonly ComboBox interaction = Choice("Controller trigger", "Head dwell", "Head dwell + trigger");
    readonly ComboBox hand = Choice("Right controller", "Left controller");
    readonly ComboBox sound = Choice("Harp garden", "Kalimba Relaxation Music", "Meditation Impromptu 01", "Soft wind", "Silence");
    readonly NumericUpDown duration = Number(10, GameSettings.MaximumScalarTuning, 180, 0, 10);
    readonly CheckBox roundTimer = new() { Text = "Round time limit", AutoSize = true, Checked = true };
    readonly CheckBox playerTimer = new() { Text = "Show player timer", AutoSize = true,
        AccessibleDescription = "Shows the round clock in the game view." };
    readonly NumericUpDown dwell = Number(1, GameSettings.MaximumScalarTuning, 1.5m, 1, 0.1m);
    readonly NumericUpDown volume = Number(0, 100, 28, 0, 5);
    readonly CheckBox ascent = new() { Text = "Gentle ascent between Skyward levels", AutoSize = true };
    readonly NumericUpDown platformSpeed = Number(0.5m, GameSettings.MaximumScalarTuning, 1, 2, 0.1m);
    readonly CheckBox configurationDebug = new() { Text = "Show configuration debug panel", AutoSize = true };
    readonly CheckBox capturePoses = new() { Text = "Record headset and controller motion", AutoSize = true };
    readonly CheckBox masterControl = new() { Text = "Master control", AutoSize = true,
        AccessibleDescription = "Allows applying gameplay settings during a round." };
    readonly TextBox participantCode = new() { AccessibleName = "Participant code (optional)" };
    readonly Label participantHelp = LabelText(ParticipantCodeHelp, 9, false, Muted);
    readonly NumericUpDown cloudSpeed = Number(0.02m, GameSettings.MaximumScalarTuning, 0.12m, 2, 0.02m);
    readonly CheckBox cloudRandomSpeed = new() { Text = "Random speed", AutoSize = true, Checked = true };
    readonly NumericUpDown cloudMinSpeed = Number(0.02m, GameSettings.MaximumScalarTuning, (decimal)GameSettings.DefaultCloudMinSpeed, 2, 0.02m);
    readonly NumericUpDown cloudMaxSpeed = Number(0.02m, GameSettings.MaximumScalarTuning, (decimal)GameSettings.DefaultCloudMaxSpeed, 2, 0.02m);
    readonly NumericUpDown cloudSize = Number(40, GameSettings.MaximumScalarTuning * 100m, 100, 0, 10);
    readonly NumericUpDown cloudCount = Number(4, GameSettings.MaximumCloudreachCloudCount, GameSettings.DefaultCloudCount, 0, 1);
    readonly ComboBox cloudDirection = Choice("Both sides", "Left", "Right", "Top", "Bottom");
    readonly ComboBox cloudBoxDirection = Choice("Left (−X)", "Right (+X)", "Back (−Z)", "Front (+Z)");
    readonly CheckBox useCloudSpawnBoxes = new() { Text = "Use cloud spawn boxes", AutoSize = true };
    static readonly string[] CloudBoxDirections = ["FromLeft", "FromRight", "FromTop", "FromBottom"];
    readonly CheckBox cloudRotation = new() { Text = "Cloud rotation (face player)", AutoSize = true };
    readonly CheckBox staggeredCloudArrivals = new() { Text = "Staggered cloud arrivals", AutoSize = true, Checked = true };
    readonly Button cloudTint = new RoundedButton() { FlatStyle = FlatStyle.Flat, Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12, 6, 12, 6), Cursor = Cursors.Hand, Margin = Padding.Empty };
    readonly CheckBox playerScore = new() { Text = "Show player score in headset", AutoSize = true, Checked = true };
    readonly NumericUpDown rainCloudSpeed = Number(0.1m, GameSettings.MaximumScalarTuning, 0.8m, 2, 0.05m);
    readonly NumericUpDown rainGardenCloudSpacing = Number(4, GameSettings.MaximumScalarTuning, 19, 1, 1);
    readonly NumericUpDown rainSkyCloudsPerAltitude = Number(2, GameSettings.MaximumRainkeeperSkyDensity, 8, 0, 1);
    readonly CheckBox rainUseZoneCloudSpeed = new() { Text = "Separate watering zone speed", AutoSize = true };
    readonly NumericUpDown rainZoneCloudSpeed = Number(0.1m, GameSettings.MaximumScalarTuning, (decimal)GameSettings.DefaultRainZoneCloudSpeed, 2, 0.05m);
    readonly Label selectedGame = LabelText("", 16, true, Ink);
    readonly GroupBox gameSettingsGroup = new() { Text = "Game-specific settings", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 12) };
    readonly RadioButton vr = new() { Text = "VR headset", AutoSize = true, Checked = true };
    readonly RadioButton desktop = new() { Text = "Desktop preview", AutoSize = true };
    readonly Label executable = LabelText("Looking for the Windows build…", 9, false, Muted);
    readonly Label settingsHint = LabelText("", 9, false, Muted);
    readonly Label stateLabel = LabelText("Not running", 15, true, Ink);
    readonly Label metrics = LabelText("", 10, false, Muted);
    readonly Label notice = LabelText("", 10, false, Muted);
    readonly Label status = LabelText("", 9, false, Muted);
    readonly Button browse = ActionButton("Locate game…", false);
    readonly Button apply = ActionButton("Apply settings", false);
    readonly Button launch = ActionButton("Launch game", true);
    readonly Button start = ActionButton("Start round", true);
    readonly Button pause = ActionButton("Pause", false);
    readonly Button stop = ActionButton("Stop round", false);
    readonly Button resetScene = ActionButton("Reset scene", false);
    readonly Button calibrate = ActionButton("Calibrate view", false);
    readonly Button closeGame = ActionButton("Close game", false);
    readonly LinkLabel report = new() { Text = "Open last report", AutoSize = true, LinkColor = Teal, ActiveLinkColor = Ink };
    readonly LinkLabel reportsFolder = new() { Text = "Open reports folder", AutoSize = true, LinkColor = Teal, ActiveLinkColor = Ink };
    string game = "Cloudreach";
    bool updating, syncingMasterControl, dirty, busy, polling, closingGameForExit, allowWindowClose;
    Process? process;
    PipeClient? client;
    CancellationTokenSource? connectionLifetime;
    GameState? state;
    string? launchConfig;
    DateTime launchedUtc;

    GameProfile Profile => preferences.Games[game];
    bool IsOpen => process != null && !HasExited(process);
    static bool HasExited(Process value) { try { return value.HasExited; } catch (InvalidOperationException) { return true; } }

    public MainForm(string? capturePath, string? captureGame = null, double captureFontScale = 1, bool captureMinimum = false)
    {
        SuspendLayout();
        this.capturePath = capturePath;
        this.captureFontScale = captureFontScale;
        this.captureMinimum = captureMinimum;
        Text = "SkySuite Launcher";
        Font = new Font("Segoe UI", 10);
        ForeColor = Ink;
        BackColor = Color.FromArgb(244, 247, 242);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 760);
        MinimumSize = new Size(680, 480);
        foreach (string name in GameLocator.Games)
        {
            if (!preferences.Games.TryGetValue(name, out var profile) || profile == null) preferences.Games[name] = profile = new();
            profile.Settings ??= GameSettings.Default(name);
            profile.Settings.Normalize(name);
            profile.ExecutablePath = GameLocator.Find(name, profile.ExecutablePath, AppContext.BaseDirectory);
        }
        game = GameLocator.Games.Contains(preferences.LastGame) ? preferences.LastGame : "Cloudreach";
        if (capturePath != null && captureGame != null && GameLocator.Games.Contains(captureGame)) game = captureGame;
        BuildSettingResets();
        BuildLayout();
        ConnectEvents();
        tooltips.SetToolTip(calibrate, "Align the scene with your current head position and direction. Use between rounds.");
        tooltips.SetToolTip(resetScene, "Reload the scene. An active round ends and saves first.");
        tooltips.SetToolTip(reportsFolder, "Show saved session reports for the selected game.");
        tooltips.SetToolTip(cloudBoxDirection, "Applies to clouds in Cloud Spawn Boxes. Directions use the scene's world axes.");
        tooltips.SetToolTip(useCloudSpawnBoxes, "Use authored Cloud Spawn Boxes when available. Turning this off uses the original cloud layout.");
        tooltips.SetToolTip(cloudDirection, "In Cloud Spawn Boxes, Left and Right use world X and Top and Bottom use world Z.");
        FillSettings();
        RefreshControls();
        pollTimer.Tick += async (_, _) => await PollAsync();
        layoutTimer.Tick += (_, _) => ReconcileLayoutNow();
        Shown += OnShown;
        FormClosing += OnFormClosing;
        FormClosed += (_, _) =>
        {
            pollTimer.Stop(); layoutTimer.Stop(); layoutTimer.Dispose(); lifetime.Cancel(); connectionLifetime?.Cancel(); client?.Dispose(); process?.Dispose(); tooltips.Dispose();
            if (capturePath == null) SavePreferences();
        };
        if (capturePath != null) { ShowInTaskbar = false; Opacity = 0; }
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ResumeLayout(true);
        initialLayout = false;
        ReconcileInputHeights();
        SizeChanged += (_, _) => QueueLayoutReconcile();
        ResizeEnd += (_, _) => ReconcileLayoutNow();
        DpiChanged += (_, _) => QueueDpiReconcile();
    }

    void BuildLayout()
    {
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var root = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16), ColumnCount = 1, RowCount = 5 };
        rootLayout = root; root.SuspendLayout(); host.SuspendLayout();
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(statusAreaRow);
        for (int i = 1; i < 5; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        host.Controls.Add(root); Controls.Add(host);
        root.Controls.Add(BuildStatus(), 0, 0);
        root.Controls.Add(BuildApplicationControls(), 0, 1);
        root.Controls.Add(BuildRoundControls(), 0, 2);
        var settings = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var common = BuildCommonSettings(); common.Margin = new Padding(0, 0, 10, 0);
        settingsSections = settings; commonSection = common;
        settings.Controls.Add(common, 0, 0); settings.Controls.Add(gameSettingsGroup, 1, 0);
        gameSettingsGroup.Margin = Padding.Empty;
        root.Controls.Add(settings, 0, 3);
        RenderGameSettings();
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty, Padding = new Padding(0, 8, 0, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settingsHint.Dock = DockStyle.Fill; settingsHint.TextAlign = ContentAlignment.MiddleLeft;
        apply.Anchor = AnchorStyles.Right; apply.Margin = Padding.Empty;
        footer.Controls.Add(settingsHint, 0, 0); footer.Controls.Add(apply, 1, 0);
        root.Controls.Add(footer, 0, 4);
        settingsControls.AddRange([posture, difficulty, interaction, hand, duration, roundTimer, playerTimer, dwell, sound, volume, ascent, platformSpeed, configurationDebug, capturePoses,
            cloudSpeed, cloudRandomSpeed, cloudMinSpeed, cloudMaxSpeed, cloudSize, cloudCount, cloudDirection, cloudBoxDirection, cloudTint, cloudRotation, useCloudSpawnBoxes,
            staggeredCloudArrivals, playerScore,
            rainCloudSpeed, rainGardenCloudSpacing, rainSkyCloudsPerAltitude, rainUseZoneCloudSpeed, rainZoneCloudSpeed]);
        layoutGroups.Add(gameSettingsGroup);
        root.ResumeLayout(false); host.ResumeLayout(false);
    }

    Control BuildStatus()
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Padding = new Padding(14, 6, 14, 6), Margin = new Padding(0, 0, 0, 8) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 4, Margin = Padding.Empty };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(noticeLineRow); grid.RowStyles.Add(statusLineRow);
        selectedGame.Dock = stateLabel.Dock = metrics.Dock = notice.Dock = status.Dock = DockStyle.Fill;
        stateLabel.Font = new Font("Segoe UI", 12, FontStyle.Bold); stateLabel.TextAlign = ContentAlignment.MiddleRight;
        notice.AutoEllipsis = status.AutoEllipsis = false; status.Padding = Padding.Empty;
        grid.Controls.Add(selectedGame, 0, 0); grid.Controls.Add(stateLabel, 1, 0);
        grid.Controls.Add(metrics, 0, 1); grid.SetColumnSpan(metrics, 2);
        grid.Controls.Add(notice, 0, 2); grid.SetColumnSpan(notice, 2);
        grid.Controls.Add(status, 0, 3); grid.SetColumnSpan(status, 2);
        panel.Controls.Add(grid); return panel;
    }

    Control BuildApplicationControls()
    {
        var group = new GroupBox { Text = "Game application", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 0, 8) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Padding.Empty };
        foreach (string name in GameLocator.Games)
        {
            var button = ActionButton(name, false); button.Margin = new Padding(0, 0, 6, 6);
            button.Click += (_, _) => SelectGame(name); actions.Controls.Add(button); gameButtons[name] = button;
        }
        vr.Margin = new Padding(14, 7, 8, 0); desktop.Margin = new Padding(0, 7, 18, 0);
        actions.Controls.Add(vr); actions.Controls.Add(desktop);
        launch.Margin = new Padding(0, 0, 6, 6); closeGame.Margin = new Padding(0, 0, 0, 6);
        actions.Controls.Add(launch); actions.Controls.Add(closeGame); grid.Controls.Add(actions, 0, 0);
        var path = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        path.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); path.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        executable.Dock = DockStyle.Fill; executable.AutoEllipsis = true; executable.TextAlign = ContentAlignment.MiddleLeft;
        browse.Text = "Locate build..."; browse.Anchor = AnchorStyles.Right; browse.Margin = Padding.Empty;
        path.Controls.Add(executable, 0, 0); path.Controls.Add(browse, 1, 0); grid.Controls.Add(path, 0, 1);
        var participantRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 6, 0, 0)
        };
        participantRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        participantRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(208)));
        participantRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        participantRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        participantRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var participantLabel = LabelText(participantCode.AccessibleName!, 9, false, Ink);
        participantLabel.TextAlign = ContentAlignment.MiddleLeft;
        participantLabel.Margin = new Padding(0, 0, D(8), 0);
        participantCode.Dock = DockStyle.Top;
        participantCode.Margin = Padding.Empty;
        participantHelp.Dock = DockStyle.Top;
        participantHelp.Margin = new Padding(0, D(3), 0, 0);
        participantRow.Controls.Add(participantLabel, 0, 0);
        participantRow.Controls.Add(participantCode, 1, 0);
        participantRow.Controls.Add(participantHelp, 0, 1);
        participantRow.SetColumnSpan(participantHelp, 3);
        grid.Controls.Add(participantRow, 0, 2);
        group.Controls.Add(grid); layoutGroups.Add(group); return group;
    }

    Control BuildRoundControls()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var rounds = new GroupBox { Text = "Round controls", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 8), Margin = new Padding(0, 0, 10, 0) };
        var controls = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        foreach (var button in new[] { start, pause, stop, resetScene })
        {
            button.Margin = new Padding(0, 0, 8, 6);
            controls.Controls.Add(button);
        }
        controls.SetFlowBreak(resetScene, true);
        masterControl.Margin = new Padding(2, 0, 0, 6);
        controls.Controls.Add(masterControl);
        tooltips.SetToolTip(masterControl, masterControl.AccessibleDescription);
        rounds.Controls.Add(controls); row.Controls.Add(rounds, 0, 0); layoutGroups.Add(rounds);
        var utilities = new GroupBox { Text = "Utilities", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 8), Margin = Padding.Empty };
        var extras = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        calibrate.Margin = new Padding(0, 0, 18, 6);
        report.Margin = new Padding(0, 8, 14, 6);
        reportsFolder.Margin = new Padding(0, 8, 0, 6);
        extras.Controls.Add(calibrate);
        extras.Controls.Add(report);
        extras.Controls.Add(reportsFolder);
        utilities.Controls.Add(extras);
        row.Controls.Add(utilities, 1, 0);
        layoutGroups.Add(utilities);
        return row;
    }

    Control BuildCommonSettings()
    {
        var group = new GroupBox { Text = "Common settings", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 12) };
        var grid = SettingsGrid(5);
        var timing = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 3, Margin = Padding.Empty
        };
        timing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        timing.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        timing.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        timing.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        timing.Controls.Add(Field("Round duration (seconds)", duration), 0, 0);
        timing.Controls.Add(CheckField(roundTimer), 0, 1);
        timing.Controls.Add(CheckField(playerTimer), 0, 2);
        grid.Controls.Add(Field("Posture", posture), 0, 0);
        grid.Controls.Add(timing, 1, 0);
        grid.Controls.Add(Field("Interaction", interaction), 0, 1); grid.Controls.Add(Field("Controller", hand), 1, 1);
        grid.Controls.Add(Field("Soundscape", sound), 0, 2); grid.Controls.Add(Field("Audio volume (%)", volume), 1, 2);
        var captureField = CheckField(capturePoses);
        grid.Controls.Add(captureField, 0, 3);
        grid.SetColumnSpan(captureField, 2);
        var debugField = CheckField(configurationDebug); grid.Controls.Add(debugField, 0, 4); grid.SetColumnSpan(debugField, 2);
        group.Controls.Add(grid); layoutGroups.Add(group); return group;
    }

    void RenderGameSettings()
    {
        EnsureGameSettingsBuilt();
        var grid = gameSettingsGrid!;
        gameSettingsGroup.MinimumSize = Size.Empty;
        gameSettingsGroup.Text = game + " settings";
        activeGameSettings.Clear();
        grid.SuspendLayout();
        try
        {
            var settings = Profile.Settings!;
            bool randomSpeed = settings.CloudRandomSpeed;
            bool zoneSpeed = settings.RainUseZoneCloudSpeed;
            bool WillShow(Control input) => input == dwell || input == useCloudSpawnBoxes || (game switch
            {
                "Cloudreach" => input == cloudRandomSpeed || (randomSpeed ? input == cloudMinSpeed || input == cloudMaxSpeed : input == cloudSpeed) ||
                    input == cloudSize || input == cloudTint || input == cloudCount || input == cloudDirection ||
                    input == cloudRotation || input == staggeredCloudArrivals || input == playerScore,
                "Rainkeeper" => input == difficulty || input == rainCloudSpeed || input == rainGardenCloudSpacing ||
                    input == rainSkyCloudsPerAltitude || input == cloudBoxDirection || input == rainUseZoneCloudSpeed || (zoneSpeed && input == rainZoneCloudSpeed),
                _ => input == difficulty || input == ascent || input == platformSpeed || input == cloudBoxDirection
            });
            // Invisible AutoSize rows collapse to zero height. Every wrapper,
            // native input, caption and reset button keeps the same parent.
            int parkingRow = VisibleGameSettingRows;
            foreach (var pair in gameSettingFields)
            {
                // Shared fields stay visible; switching between the two generic
                // menus must not blink their existing difficulty/dwell controls.
                if (WillShow(pair.Key)) continue;
                pair.Value.Visible = false;
                pair.Value.TabIndex = parkingRow * 2;
                grid.SetColumnSpan(pair.Value, 1);
                grid.SetCellPosition(pair.Value, new TableLayoutPanelCellPosition(0, parkingRow++));
            }

            void Show(Control input, int column, int row, int span = 1)
            {
                var wrapper = gameSettingFields[input];
                grid.SetCellPosition(wrapper, new TableLayoutPanelCellPosition(column, row));
                grid.SetColumnSpan(wrapper, span);
                wrapper.TabIndex = row * 2 + column;
                wrapper.Visible = true;
                activeGameSettings.Add(input);
            }

            fieldCaptions[dwell].Text = game == "Cloudreach" ? "Mark time (s, head dwell)" : "Head dwell (seconds)";
            if (game == "Cloudreach")
            {
                Show(cloudRandomSpeed, 0, 0, 2);
                if (randomSpeed) { Show(cloudMinSpeed, 0, 1); Show(cloudMaxSpeed, 1, 1); }
                else Show(cloudSpeed, 0, 1);
                Show(cloudSize, 0, 2); Show(cloudCount, 1, 2);
                Show(cloudTint, 0, 3); Show(cloudDirection, 1, 3);
                Show(dwell, 0, 4);
                Show(useCloudSpawnBoxes, 0, 5, 2);
                Show(staggeredCloudArrivals, 0, 6, 2);
                Show(cloudRotation, 0, 7, 2);
                Show(playerScore, 0, 8, 2);
            }
            else
            {
                Show(difficulty, 0, 0); Show(dwell, 1, 0);
                if (game == "Rainkeeper")
                {
                    Show(rainCloudSpeed, 0, 1); Show(rainGardenCloudSpacing, 1, 1);
                    Show(rainSkyCloudsPerAltitude, 0, 2);
                    Show(cloudBoxDirection, 1, 2);
                    Show(useCloudSpawnBoxes, 0, 3, 2);
                    Show(rainUseZoneCloudSpeed, 0, 4, 2);
                    if (zoneSpeed) Show(rainZoneCloudSpeed, 0, 5);
                }
                else if (game == "Skyward")
                {
                    Show(ascent, 0, 1, 2);
                    Show(platformSpeed, 0, 2);
                    Show(cloudBoxDirection, 1, 2);
                    Show(useCloudSpawnBoxes, 0, 3, 2);
                }
            }
        }
        finally { grid.ResumeLayout(false); }
    }

    void EnsureGameSettingsBuilt()
    {
        if (gameSettingsGrid != null) return;
        var grid = SettingsGrid(VisibleGameSettingRows + 22);
        grid.SuspendLayout();
        try
        {
            void Add(Control input, Control wrapper)
            {
                wrapper.Visible = false;
                grid.Controls.Add(wrapper, 0, VisibleGameSettingRows + gameSettingFields.Count);
                gameSettingFields.Add(input, wrapper);
            }
            Add(difficulty, Field("Difficulty", difficulty));
            Add(dwell, Field("Head dwell (seconds)", dwell));
            Add(ascent, CheckField(ascent));
            Add(platformSpeed, Field("Platform speed (×)", platformSpeed));
            Add(cloudSpeed, Field("Cloud speed (m/s)", cloudSpeed));
            Add(cloudRandomSpeed, CheckField(cloudRandomSpeed));
            Add(cloudMinSpeed, Field("Minimum speed (m/s)", cloudMinSpeed));
            Add(cloudMaxSpeed, Field("Maximum speed (m/s)", cloudMaxSpeed));
            Add(cloudSize, Field("Cloud size (%)", cloudSize));
            Add(cloudTint, Field("Cloud tint", cloudTint));
            Add(cloudCount, Field("Cloud density (count)", cloudCount));
            Add(cloudDirection, Field("Clouds enter from", cloudDirection));
            Add(cloudBoxDirection, Field("Box clouds enter from", cloudBoxDirection));
            Add(useCloudSpawnBoxes, CheckField(useCloudSpawnBoxes));
            Add(cloudRotation, CheckField(cloudRotation));
            Add(staggeredCloudArrivals, CheckField(staggeredCloudArrivals));
            Add(playerScore, CheckField(playerScore));
            Add(rainCloudSpeed, Field("Shared cloud speed (m/s)", rainCloudSpeed));
            Add(rainGardenCloudSpacing, Field("Garden cloud spacing (m)", rainGardenCloudSpacing));
            Add(rainSkyCloudsPerAltitude, Field("Sky clouds per altitude", rainSkyCloudsPerAltitude));
            Add(rainUseZoneCloudSpeed, CheckField(rainUseZoneCloudSpeed));
            Add(rainZoneCloudSpeed, Field("Watering zone speed (m/s)", rainZoneCloudSpeed));
        }
        finally { grid.ResumeLayout(false); }
        gameSettingsGrid = grid;
        gameSettingsGroup.Controls.Add(grid);
    }

    TableLayoutPanel SettingsGrid(int rows)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = rows, Margin = Padding.Empty };
        switchLayoutBatch?.Add(grid);
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < rows; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return grid;
    }

    internal void VerifyGameSwitches()
    {
        var parents = gameSettingFields.Keys.ToDictionary(control => control, control => control.Parent);
        var resetParents = gameSettingFields.Keys.ToDictionary(control => control, control => settingResets[control].Button.Parent);
        foreach (string selected in new[] { "Cloudreach", "Skyward", "Rainkeeper", "Cloudreach", "Rainkeeper", "Skyward", "Cloudreach" })
        {
            SelectGame(selected);
            foreach (var control in settingsControls)
                if (control.IsDisposed) throw new InvalidOperationException("Game switching disposed a reusable settings control: " + control.GetType().Name);
            foreach (var pair in gameSettingFields)
            {
                if (pair.Key.Parent != parents[pair.Key] || settingResets[pair.Key].Button.Parent != resetParents[pair.Key] ||
                    settingResets[pair.Key].Button.IsDisposed || pair.Value.Parent != gameSettingsGrid)
                    throw new InvalidOperationException("Game switching changed a persistent field/reset parent.");
            }
            if (selected == "Cloudreach")
            {
                bool random = Profile.Settings!.CloudRandomSpeed;
                if (!activeGameSettings.Contains(cloudRandomSpeed) || activeGameSettings.Contains(cloudSpeed) == random ||
                    activeGameSettings.Contains(cloudMinSpeed) != random || activeGameSettings.Contains(cloudMaxSpeed) != random ||
                    activeGameSettings.Contains(difficulty) || activeGameSettings.Contains(ascent) || activeGameSettings.Contains(platformSpeed) ||
                    !activeGameSettings.Contains(cloudRotation) || !activeGameSettings.Contains(staggeredCloudArrivals) ||
                    !activeGameSettings.Contains(playerScore) || dwell.Minimum != 0.5m || dwell.Maximum != GameSettings.MaximumScalarTuning)
                    throw new InvalidOperationException("Cloudreach settings or dwell range did not render correctly.");
            }
            else if (!activeGameSettings.Contains(difficulty) || activeGameSettings.Contains(cloudRandomSpeed) || activeGameSettings.Contains(cloudSpeed) ||
                activeGameSettings.Contains(cloudMinSpeed) || activeGameSettings.Contains(cloudMaxSpeed) || activeGameSettings.Contains(cloudRotation) ||
                activeGameSettings.Contains(staggeredCloudArrivals) || activeGameSettings.Contains(playerScore) ||
                activeGameSettings.Contains(ascent) != (selected == "Skyward") ||
                activeGameSettings.Contains(platformSpeed) != (selected == "Skyward") || dwell.Minimum != 1 || dwell.Maximum != GameSettings.MaximumScalarTuning)
                throw new InvalidOperationException("Non-Cloudreach settings or dwell range did not render correctly.");
            bool rainkeeper = selected == "Rainkeeper";
            if (!activeGameSettings.Contains(useCloudSpawnBoxes))
            {
                throw new InvalidOperationException("Cloud spawn box control is missing for " + selected + ".");
            }
            if (activeGameSettings.Contains(cloudBoxDirection) != (selected != "Cloudreach"))
            {
                throw new InvalidOperationException("Box direction did not render for Rainkeeper and Skyward.");
            }
            if (activeGameSettings.Contains(rainCloudSpeed) != rainkeeper || activeGameSettings.Contains(rainGardenCloudSpacing) != rainkeeper ||
                activeGameSettings.Contains(rainSkyCloudsPerAltitude) != rainkeeper || activeGameSettings.Contains(rainUseZoneCloudSpeed) != rainkeeper ||
                activeGameSettings.Contains(rainZoneCloudSpeed) != (rainkeeper && Profile.Settings!.RainUseZoneCloudSpeed))
                throw new InvalidOperationException("Rainkeeper settings did not render for the selected game and speed mode.");
            if (selectedGame.Text != selected) throw new InvalidOperationException("Top status did not follow game selection.");
        }
    }

    void ConnectEvents()
    {
        foreach (var choice in new[] { posture, difficulty, interaction, hand, cloudDirection }) choice.SelectedIndexChanged += (_, _) => SettingsChanged();
        cloudBoxDirection.SelectionChangeCommitted += (_, _) => SettingsChanged();
        cloudBoxDirection.SelectedIndexChanged += (_, _) =>
        {
            if (!cloudBoxDirection.DroppedDown && cloudBoxDirection.SelectedIndex >= 0 &&
                CloudBoxDirections[cloudBoxDirection.SelectedIndex] != Profile.Settings!.CloudBoxDirection)
            {
                SettingsChanged();
            }
        };
        sound.SelectionChangeCommitted += (_, _) => CommitSoundSelection();
        sound.SelectedIndexChanged += (_, _) =>
        {
            // A keyboard selection can also change the current item with the list closed.
            if (!sound.DroppedDown)
            {
                CommitSoundSelection();
            }
        };
        void CommitSoundSelection()
        {
            if (sound.SelectedIndex != Profile.Settings!.AudioChoice)
            {
                SettingsChanged();
            }
        }
        foreach (var number in new[] { duration, dwell, volume, platformSpeed, cloudSpeed, cloudSize, cloudCount,
            rainCloudSpeed, rainGardenCloudSpacing, rainSkyCloudsPerAltitude, rainZoneCloudSpeed })
        {
            number.ValueChanged += (_, _) => SettingsChanged();
        }
        cloudRandomSpeed.CheckedChanged += (_, _) => SettingsChanged();
        useCloudSpawnBoxes.CheckedChanged += (_, _) => SettingsChanged();
        roundTimer.CheckedChanged += (_, _) => SettingsChanged();
        playerTimer.CheckedChanged += (_, _) => SettingsChanged();
        cloudMinSpeed.ValueChanged += (_, _) => CloudSpeedRangeChanged(cloudMinSpeed);
        cloudMaxSpeed.ValueChanged += (_, _) => CloudSpeedRangeChanged(cloudMaxSpeed);
        ascent.CheckedChanged += (_, _) => SettingsChanged();
        configurationDebug.CheckedChanged += (_, _) => SettingsChanged();
        capturePoses.CheckedChanged += (_, _) => SettingsChanged();
        masterControl.CheckedChanged += async (_, _) => await MasterControlChangedAsync();
        participantCode.TextChanged += (_, _) => RefreshControls();
        cloudRotation.CheckedChanged += (_, _) => SettingsChanged();
        staggeredCloudArrivals.CheckedChanged += (_, _) => SettingsChanged();
        playerScore.CheckedChanged += (_, _) => SettingsChanged();
        rainUseZoneCloudSpeed.CheckedChanged += (_, _) => SettingsChanged();
        cloudTint.Click += (_, _) => ChooseCloudTint();
        vr.CheckedChanged += (_, _) => { if (!updating) { preferences.Desktop = desktop.Checked; SavePreferences(); } };
        browse.Click += (_, _) => Browse();
        launch.Click += async (_, _) => await LaunchAsync();
        apply.Click += async (_, _) => await RunActionAsync("configure");
        start.Click += async (_, _) => await StartRoundAsync();
        pause.Click += async (_, _) => await RunActionAsync(state?.State == "Paused" ? "resume" : "pause");
        stop.Click += async (_, _) => await RunActionAsync("end");
        resetScene.Click += async (_, _) => await RunActionAsync("resetScene");
        calibrate.Click += async (_, _) => await RunActionAsync("calibrate");
        closeGame.Click += async (_, _) => await CloseGameAsync();
        report.LinkClicked += (_, _) => OpenReport();
        reportsFolder.LinkClicked += (_, _) => OpenReportsFolder();
    }

    async void OnShown(object? sender, EventArgs e)
    {
        UiPerformance.Mark("shownEvent");
        var work = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(LogicalToDeviceUnits(680), work.Width), Math.Min(LogicalToDeviceUnits(480), work.Height));
        Size = new Size(Math.Min(Width, work.Width), Math.Min(Height, work.Height));
        if (UiPerformance.Enabled)
        {
            ReconcileLayoutNow();
            FitInitialWindowHeight();
            UiPerformance.Mark("initialLayoutReady");
            await UiPerformance.RunAsync(this);
            Close(); return;
        }
        if (capturePath != null)
        {
            if (captureFontScale != 1) ApplyFontStress(captureFontScale);
            if (captureMinimum) Size = MinimumSize;
            ReconcileLayoutNow();
            if (!captureMinimum) FitInitialWindowHeight();
            await Task.Delay(200);
            Directory.CreateDirectory(Path.GetDirectoryName(capturePath)!);
            Exception? failure = null;
            try { LayoutChecks.Verify(this); } catch (Exception exception) { failure = exception; Environment.ExitCode = 1; }
            using var bitmap = new Bitmap(Width, Height);
            DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
            bitmap.Save(capturePath, System.Drawing.Imaging.ImageFormat.Png);
            File.WriteAllText(capturePath + ".json", JsonSerializer.Serialize(new { deviceDpi = DeviceDpi, fontScale = captureFontScale,
                simulatedFontStress = captureFontScale != 1, minimumWindow = captureMinimum, passed = failure == null, error = failure?.ToString() }, WireJson.Options));
            Close(); return;
        }
        ReconcileLayoutNow();
        FitInitialWindowHeight();
        pollTimer.Start();
    }

    void FitInitialWindowHeight()
    {
        if (rootLayout == null || WindowState != FormWindowState.Normal) return;
        // The content already includes its bottom padding. Trim only the unused
        // startup height; later manual resizing remains entirely under user control.
        int contentHeight = SizeFromClientSize(new Size(ClientSize.Width, rootLayout.Height)).Height;
        int ceiling = Math.Min(Height, Screen.FromControl(this).WorkingArea.Height);
        int target = Math.Clamp(contentHeight, Math.Min(MinimumSize.Height, ceiling), ceiling);
        if (target == Height) return;
        Height = target;
        ReconcileLayoutNow();
    }

    void ApplyFontStress(double factor)
    {
        static IEnumerable<Control> Tree(Control parent)
        {
            yield return parent;
            foreach (Control child in parent.Controls) foreach (var descendant in Tree(child)) yield return descendant;
        }
        var snapshots = Tree(this).Concat(settingsControls).Concat(settingResets.Values.Select(reset => reset.Button)).Distinct().Select(control =>
            (Control: control, Family: control.Font.FontFamily, Size: control.Font.SizeInPoints, Style: control.Font.Style)).ToArray();
        SuspendLayout(); activeFontScale = factor;
        foreach (var item in snapshots) item.Control.Font = new Font(item.Family, (float)(item.Size * factor), item.Style, GraphicsUnit.Point);
        ResumeLayout(true);
        ReconcileInputHeights();
    }

    void ReconcileInputHeights()
    {
        // Native edit controls can grow taller than their cached table preferred
        // sizes after a font/DPI change. Reserve their actual native text height.
        foreach (var choice in new[] { posture, difficulty, interaction, hand, sound, cloudDirection, cloudBoxDirection })
        {
            int height = Math.Max(choice.Height, choice.PreferredHeight);
            var minimum = new Size(0, height);
            if (choice.MinimumSize != minimum) choice.MinimumSize = minimum;
            if (inputRows.TryGetValue(choice, out var row))
            {
                if (row.SizeType != SizeType.Absolute) row.SizeType = SizeType.Absolute;
                int rowHeight = Math.Max(height, settingResets[choice].Button.GetPreferredSize(Size.Empty).Height);
                if (row.Height != rowHeight) row.Height = rowHeight;
            }
        }
        foreach (var number in new[] { duration, dwell, volume, cloudSpeed, cloudMinSpeed, cloudMaxSpeed, cloudSize, cloudCount,
            rainCloudSpeed, rainGardenCloudSpacing, rainSkyCloudsPerAltitude, rainZoneCloudSpeed })
        {
            int height = Math.Max(number.Height, number.PreferredHeight);
            var minimum = new Size(0, height);
            if (number.MinimumSize != minimum) number.MinimumSize = minimum;
            if (inputRows.TryGetValue(number, out var row))
            {
                if (row.SizeType != SizeType.Absolute) row.SizeType = SizeType.Absolute;
                int rowHeight = Math.Max(height, settingResets[number].Button.GetPreferredSize(Size.Empty).Height);
                if (row.Height != rowHeight) row.Height = rowHeight;
            }
        }
    }

    void ReconcileGroupHeights()
    {
        using var measurement = UiPerformance.Measure("reconcileGroupHeights");
        // Only these five group contents need the wrapping-height correction.
        // AutoSize handles their descendants; forcing every descendant to lay
        // itself out also repeatedly lays out all of its AutoSize ancestors.
        // A second pass is needed only if a scrollbar/reflow changed group width.
        for (int pass = 0; pass < 2; pass++)
        {
            rootLayout?.PerformLayout();
            var widths = layoutGroups.Select(group => group.DisplayRectangle.Width).ToArray();
            bool changed = false;
            rootLayout?.SuspendLayout();
            try
            {
                foreach (var group in layoutGroups)
                {
                    foreach (Control content in group.Controls)
                    {
                        if (content is TableLayoutPanel table)
                            foreach (var flow in table.Controls.OfType<FlowLayoutPanel>()) flow.PerformLayout();
                        content.PerformLayout();
                    }
                    int bottom = group.Controls.Cast<Control>().Where(child => child.Visible).Select(child => child.Bottom).DefaultIfEmpty(group.DisplayRectangle.Top).Max();
                    int bottomInset = Math.Max(0, group.Height - group.DisplayRectangle.Bottom);
                    var minimum = new Size(0, bottom + bottomInset);
                    if (group.MinimumSize == minimum) continue;
                    group.MinimumSize = minimum; changed = true;
                }
            }
            finally { rootLayout?.ResumeLayout(changed); }
            if (!changed || !layoutGroups.Where((group, index) => group.DisplayRectangle.Width != widths[index]).Any()) break;
        }
    }

    void QueueLayoutReconcile()
    {
        if (initialLayout || IsDisposed || Disposing || !IsHandleCreated || layoutReconcileRunning) return;
        // Trailing-edge debounce: do not run a full correction for every native
        // SizeChanged message while the user drags the window border.
        layoutTimer.Stop(); layoutTimer.Start();
    }

    void ReconcileLayoutNow()
    {
        if (initialLayout || IsDisposed || Disposing || !IsHandleCreated || layoutReconcileRunning) return;
        layoutTimer.Stop();
        layoutReconcileRunning = true;
        try { ReconcileInputHeights(); ArrangeSettingsSections(); ReconcileGroupHeights(); }
        finally { layoutReconcileRunning = false; }
    }

    void QueueDpiReconcile()
    {
        if (IsDisposed || Disposing || !IsHandleCreated || dpiReconcileQueued) return;
        dpiReconcileQueued = true;
        try
        {
            BeginInvoke((Action)(() =>
            {
                dpiReconcileQueued = false;
                ReconcileLayoutNow();
            }));
        }
        catch (InvalidOperationException) { dpiReconcileQueued = false; }
    }

    void ArrangeSettingsSections()
    {
        if (settingsSections == null || commonSection == null || arrangingSections) return;
        int fieldWidth = new[] { posture, difficulty, interaction, hand, sound }.Max(choice =>
            choice.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), choice.Font).Width)) + D(68);
        bool stack = settingsSections.Width < 2 * (2 * fieldWidth + D(76));
        if (stack == settingsStacked) return;
        arrangingSections = true;
        try
        {
            settingsSections.SuspendLayout();
            settingsSections.ColumnCount = stack ? 1 : 2; settingsSections.RowCount = stack ? 2 : 1;
            settingsSections.ColumnStyles.Clear(); settingsSections.RowStyles.Clear();
            settingsSections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, stack ? 100 : 50));
            if (!stack) settingsSections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            settingsSections.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (stack) settingsSections.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            settingsSections.SetCellPosition(gameSettingsGroup, new TableLayoutPanelCellPosition(stack ? 0 : 1, stack ? 1 : 0));
            commonSection.Margin = stack ? new Padding(0, 0, 0, D(8)) : new Padding(0, 0, D(10), 0);
            settingsStacked = stack;
            settingsSections.ResumeLayout(true);
        }
        finally { arrangingSections = false; }
    }

    void SelectGame(string selected)
    {
        if (IsOpen || selected == game) return;
        using var measurement = UiPerformance.Measure("gameSwitch.total");
        layoutTimer.Stop();
        bool previousUpdating = updating;
        var previousBatch = switchLayoutBatch;
        var batch = new SwitchLayoutBatch(this);
        switchLayoutBatch = batch; updating = true;
        try
        {
            game = selected; preferences.LastGame = game; state = null; dirty = false;
            using (UiPerformance.Measure("gameSwitch.discovery"))
                Profile.ExecutablePath = GameLocator.Find(game, Profile.ExecutablePath, AppContext.BaseDirectory);
            using (UiPerformance.Measure("gameSwitch.render")) RenderGameSettings();
            using (UiPerformance.Measure("gameSwitch.fill")) FillSettings();
            using (UiPerformance.Measure("gameSwitch.save")) SavePreferences();
            using (UiPerformance.Measure("gameSwitch.refresh")) RefreshControls();
            SetStatus("");
        }
        finally
        {
            switchLayoutBatch = previousBatch;
            try { batch.Dispose(); }
            finally { updating = previousUpdating; }
        }
        using (UiPerformance.Measure("gameSwitch.layout")) ReconcileLayoutNow();
        gameSettingsGroup.Invalidate(true);
    }

    sealed class SwitchLayoutBatch : IDisposable
    {
        readonly List<Control> containers = new();
        readonly HashSet<Control> added = new();

        public SwitchLayoutBatch(Control root)
        {
            void Visit(Control control)
            {
                if (control is ContainerControl or Panel or GroupBox) Add(control);
                foreach (Control child in control.Controls) Visit(child);
            }
            Visit(root);
        }

        public void Add(Control control)
        {
            if (control.IsDisposed || !added.Add(control)) return;
            control.SuspendLayout(); containers.Add(control);
        }

        public void Dispose()
        {
            // All field wrappers are persistent. Resume without rendering the
            // intermediate visibility/position state; reconcile once afterward.
            for (int index = containers.Count - 1; index >= 0; index--)
                if (!containers[index].IsDisposed) containers[index].ResumeLayout(false);
        }
    }

    void FillSettings()
    {
        bool previousUpdating = updating;
        updating = true;
        try
        {
            var s = Profile.Settings!;
            dwell.Minimum = game == "Cloudreach" ? 0.5m : 1;
            bool lyingOnly = game == "Cloudreach";
            bool postureSchemaMatches = lyingOnly
                ? posture.Items.Count == 1 && Equals(posture.Items[0], "Lying down")
                : posture.Items.Count == 2 && Equals(posture.Items[0], "Seated") && Equals(posture.Items[1], "Standing");
            if (!postureSchemaMatches)
            {
                posture.BeginUpdate();
                try { posture.Items.Clear(); posture.Items.AddRange(lyingOnly ? ["Lying down"] : ["Seated", "Standing"]); }
                finally { posture.EndUpdate(); }
            }
            posture.SelectedIndex = game != "Cloudreach" && s.Posture == "Standing" ? 1 : 0;
            difficulty.SelectedIndex = s.Difficulty; interaction.SelectedIndex = s.InputMode; hand.SelectedIndex = s.LeftController ? 1 : 0;
            duration.Value = (decimal)s.DurationSeconds; dwell.Value = (decimal)s.DwellSeconds;
            roundTimer.Checked = s.RoundTimerEnabled;
            playerTimer.Checked = s.ShowPlayerTimer;
            // The native list temporarily exposes its hovered row as SelectedIndex.
            // Reapplying the polled choice while it is open sends the highlight back to the saved row.
            if (!sound.DroppedDown)
            {
                sound.SelectedIndex = s.AudioChoice;
            }
            volume.Value = (decimal)(s.AudioVolume * 100); ascent.Checked = s.AscentEnabled;
            platformSpeed.Value = (decimal)s.PlatformSpeedMultiplier;
            configurationDebug.Checked = s.ShowConfigurationDebug;
            capturePoses.Checked = s.CapturePoses;
            cloudSpeed.Value = (decimal)s.CloudSpeed; cloudSize.Value = (decimal)(s.CloudSize * 100); cloudCount.Value = s.CloudCount;
            cloudRandomSpeed.Checked = s.CloudRandomSpeed;
            cloudMinSpeed.Value = (decimal)s.CloudMinSpeed; cloudMaxSpeed.Value = (decimal)s.CloudMaxSpeed;
            if (!cloudDirection.DroppedDown)
            {
                cloudDirection.SelectedIndex = s.CloudDirection switch { "FromLeft" => 1, "FromRight" => 2, "FromTop" => 3, "FromBottom" => 4, _ => 0 };
            }
            if (!cloudBoxDirection.DroppedDown)
            {
                cloudBoxDirection.SelectedIndex = Math.Max(0, Array.IndexOf(CloudBoxDirections, s.CloudBoxDirection));
            }
            cloudRotation.Checked = s.CloudRotation;
            useCloudSpawnBoxes.Checked = s.UseCloudSpawnBoxes;
            staggeredCloudArrivals.Checked = s.StaggeredCloudArrivals;
            cloudTint.Text = s.CloudTint; playerScore.Checked = s.ShowPlayerScore; UpdateTintButton();
            rainCloudSpeed.Value = (decimal)s.RainCloudSpeed;
            rainGardenCloudSpacing.Value = (decimal)s.RainGardenCloudSpacing;
            rainSkyCloudsPerAltitude.Value = s.RainSkyCloudsPerAltitude;
            rainUseZoneCloudSpeed.Checked = s.RainUseZoneCloudSpeed;
            rainZoneCloudSpeed.Value = (decimal)s.RainZoneCloudSpeed;
            desktop.Checked = preferences.Desktop; vr.Checked = !preferences.Desktop;
        }
        finally { updating = previousUpdating; }
        if (!initialLayout) ReconcileInputHeights();
    }

    GameSettings ReadSettings() => new()
    {
        DurationSeconds = (double)duration.Value, RoundTimerEnabled = roundTimer.Checked, ShowPlayerTimer = playerTimer.Checked,
        DwellSeconds = (double)dwell.Value,
        Difficulty = game == "Cloudreach" ? 0 : Math.Max(0, difficulty.SelectedIndex), InputMode = Math.Max(0, interaction.SelectedIndex),
        LeftController = hand.SelectedIndex == 1,
        Posture = game == "Cloudreach" ? "LyingDown" : posture.SelectedIndex == 1 ? "Standing" : "Seated",
        AudioChoice = Math.Max(0, sound.SelectedIndex), AudioVolume = (double)volume.Value / 100,
        AscentEnabled = ascent.Checked, PlatformSpeedMultiplier = (double)platformSpeed.Value, ShowConfigurationDebug = configurationDebug.Checked,
        CapturePoses = capturePoses.Checked,
        CloudSpeed = (double)cloudSpeed.Value, CloudSize = (double)cloudSize.Value / 100,
        CloudRandomSpeed = cloudRandomSpeed.Checked,
        CloudMinSpeed = (double)cloudMinSpeed.Value, CloudMaxSpeed = (double)cloudMaxSpeed.Value,
        CloudCount = (int)cloudCount.Value, CloudTint = cloudTint.Text,
        CloudDirection = cloudDirection.SelectedIndex switch { 1 => "FromLeft", 2 => "FromRight", 3 => "FromTop", 4 => "FromBottom", _ => "Both" },
        CloudBoxDirection = CloudBoxDirections[Math.Max(0, cloudBoxDirection.SelectedIndex)],
        UseCloudSpawnBoxes = useCloudSpawnBoxes.Checked,
        CloudRotation = cloudRotation.Checked,
        StaggeredCloudArrivals = staggeredCloudArrivals.Checked,
        ShowPlayerScore = playerScore.Checked,
        RainCloudSpeed = (double)rainCloudSpeed.Value,
        RainGardenCloudSpacing = (double)rainGardenCloudSpacing.Value,
        RainSkyCloudsPerAltitude = (int)rainSkyCloudsPerAltitude.Value,
        RainUseZoneCloudSpeed = rainUseZoneCloudSpeed.Checked,
        RainZoneCloudSpeed = (double)rainZoneCloudSpeed.Value
    };

    void ChooseCloudTint()
    {
        using var dialog = new ColorDialog { Color = ColorTranslator.FromHtml(cloudTint.Text), FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        cloudTint.Text = "#" + dialog.Color.R.ToString("X2") + dialog.Color.G.ToString("X2") + dialog.Color.B.ToString("X2");
        UpdateTintButton(); SettingsChanged();
    }

    void UpdateTintButton()
    {
        var tint = ColorTranslator.FromHtml(cloudTint.Text);
        cloudTint.BackColor = cloudTint.Enabled ? tint : Pale;
        cloudTint.ForeColor = cloudTint.Enabled && tint.GetBrightness() < 0.45f ? Color.White : Ink;
    }

    void SettingsChanged()
    {
        if (updating) return;
        Profile.Settings = ReadSettings(); dirty = true; SavePreferences(); RefreshControls();
    }

    void CloudSpeedRangeChanged(NumericUpDown input)
    {
        if (updating) return;
        updating = true;
        try { KeepCloudSpeedRangeOrdered(input); }
        finally { updating = false; }
        SettingsChanged();
    }

    void KeepCloudSpeedRangeOrdered(Control input)
    {
        if (cloudMinSpeed.Value <= cloudMaxSpeed.Value) return;
        if (input == cloudMinSpeed) cloudMaxSpeed.Value = cloudMinSpeed.Value;
        else cloudMinSpeed.Value = cloudMaxSpeed.Value;
    }

    void Browse()
    {
        using var dialog = new OpenFileDialog { Title = "Locate " + game + ".exe", Filter = game + " executable|" + game + ".exe", CheckFileExists = true };
        if (Profile.ExecutablePath != null) dialog.InitialDirectory = Path.GetDirectoryName(Profile.ExecutablePath);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!GameLocator.IsGameBuild(dialog.FileName, game, out string reason)) { SetStatus(reason, true); return; }
        Profile.ExecutablePath = Path.GetFullPath(dialog.FileName); SavePreferences(); RefreshControls(); SetStatus("Game build selected.");
    }

    async Task LaunchAsync()
    {
        if (IsOpen || busy) return;
        if (!ParticipantCodes.IsValid(participantCode.Text))
        {
            SetStatus(ParticipantCodes.InvalidMessage, true);
            return;
        }
        string? path = GameLocator.Find(game, Profile.ExecutablePath, AppContext.BaseDirectory);
        if (path == null) { Browse(); path = Profile.ExecutablePath; }
        if (path == null || !GameLocator.IsGameBuild(path, game, out _)) return;
        busy = true; RefreshControls();
        try
        {
            string pipeName = "SkySuite-" + Guid.NewGuid().ToString("N");
            string folder = Path.Combine(LocalStore.Root, "Launches"); Directory.CreateDirectory(folder);
            launchConfig = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            Profile.Settings = ReadSettings();
            var launchSettings = Profile.Settings.Fields(game);
            launchSettings["masterControlEnabled"] = masterControl.Checked;
            File.WriteAllText(launchConfig, JsonSerializer.Serialize(launchSettings, WireJson.Options));
            var info = new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path)!, UseShellExecute = false };
            info.ArgumentList.Add("--skysuite-pipe"); info.ArgumentList.Add(pipeName);
            info.ArgumentList.Add("--skysuite-config"); info.ArgumentList.Add(launchConfig);
            if (desktop.Checked) info.ArgumentList.Add("--desktop");
            connectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            client = new PipeClient(pipeName, connectionLifetime.Token);
            process = Process.Start(info) ?? throw new IOException("Windows could not start the game.");
            process.EnableRaisingEvents = true;
            process.Exited += (_, _) => { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(OnGameExited); } catch (InvalidOperationException) { } };
            Profile.ExecutablePath = path; state = null; dirty = false; launchedUtc = DateTime.UtcNow;
            SavePreferences(); SetStatus("Connecting…");
        }
        catch (Exception exception) { ReleaseConnection(); SetStatus("Could not launch: " + exception.Message, true); }
        finally { busy = false; RefreshControls(); }
        await PollAsync();
    }

    async Task PollAsync()
    {
        if (busy || closingGameForExit || polling || client == null || !IsOpen || lifetime.IsCancellationRequested) return;
        polling = true; var current = client;
        try
        {
            var result = await current.SendAsync("state");
            if (client != current || IsDisposed || busy)
            {
                return;
            }
            if (result.Ok)
            {
                AcceptState(result);
                ShowConnectedStatus(result);
            }
            else
            {
                SetStatus(result.Error ?? "The game rejected the state request.", true);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            if (client == current && !IsDisposed && !busy)
            {
                if (state?.SceneResetting == true && exception is TimeoutException or IOException)
                {
                    SetStatus("Waiting for the scene to finish resetting…");
                }
                else
                {
                    SetStatus(state == null && (DateTime.UtcNow - launchedUtc).TotalSeconds < 20
                        ? "Connecting…"
                        : "Controls unavailable: " + exception.Message + " Use a launcher-compatible game build.", true);
                }
            }
        }
        finally { polling = false; if (!IsDisposed) RefreshControls(); }
    }

    void ShowConnectedStatus(GameState result)
    {
        if (result.SceneResetting)
        {
            string message = result.Finalizing ? "Saving the round before reset…" : "Resetting scene…";
            if (!result.Finalizing && result.Notice.StartsWith("Waiting for headset tracking", StringComparison.Ordinal))
            {
                message = result.Notice;
            }
            SetStatus(message);
        }
        else if (result.Notice.StartsWith("Scene reset", StringComparison.Ordinal))
        {
            bool failed = result.Notice.StartsWith("Scene reset failed", StringComparison.Ordinal) ||
                result.Notice.StartsWith("Scene reset canceled", StringComparison.Ordinal);
            SetStatus(result.Notice, failed);
        }
        else
        {
            SetStatus(result.Finalizing ? "Saving the completed round…" : "Connected · " + (result.IsXR ? "VR headset" : "Desktop preview"));
        }
    }

    async Task MasterControlChangedAsync()
    {
        if (syncingMasterControl || busy || closingGameForExit || !IsOpen || state?.MasterControlEnabled is not bool confirmed)
        {
            return;
        }

        bool requested = masterControl.Checked;
        busy = true;
        RefreshControls();
        try
        {
            var result = await RequestAsync("masterControl", masterControlEnabled: requested);
            if (result.MasterControlEnabled != requested)
            {
                throw new InvalidOperationException("The game did not confirm the Master control change.");
            }
            SetStatus(requested ? "Master control enabled." : "Master control disabled.");
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { SetStatus(exception.Message, true); }
        finally
        {
            busy = false;
            if (!IsDisposed)
            {
                ShowMasterControl(state?.MasterControlEnabled ?? confirmed);
                RefreshControls();
            }
        }
    }

    void ShowMasterControl(bool enabled)
    {
        syncingMasterControl = true;
        try { masterControl.Checked = enabled; }
        finally { syncingMasterControl = false; }
    }

    async Task RunActionAsync(string command)
    {
        if (busy || client == null || state?.SceneResetting == true ||
            (command == "resetScene" && state?.CanResetScene != true))
        {
            return;
        }
        busy = true; RefreshControls();
        try
        {
            if (command == "resetScene")
            {
                ShowConnectedStatus(await RequestAsync(command));
                return;
            }
            if (command == "configure" && state?.RoundActive == true)
            {
                await RequestAsync("configure", ReadSettings(), duringRound: true);
            }
            else if (command == "configure")
            {
                string code = participantCode.Text;
                var applied = await ConfigureAsync(ReadSettings(), code);
                if (!ParticipantCodes.IsConfirmed(code, applied.Settings?.ParticipantCode))
                {
                    throw new InvalidOperationException(ParticipantCodeUnconfirmed);
                }
            }
            else
            {
                await RequestAsync(command);
            }
            SetStatus(command switch
            {
                "configure" => "Applied.",
                "calibrate" => "View calibrated.",
                "pause" => "Paused.",
                "resume" => "Resumed.",
                "end" => "Stopped.",
                _ => "Updated."
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { SetStatus(exception.Message, true); }
        finally { busy = false; if (!IsDisposed) RefreshControls(); }
    }

    async Task StartRoundAsync()
    {
        var currentState = state;
        if (busy || client == null || currentState?.CanStart != true)
        {
            return;
        }
        busy = true; RefreshControls();
        try
        {
            // Apply explicitly before Start; never send an implicit mid-round change.
            var requested = ReadSettings();
            string code = participantCode.Text;
            if (!ParticipantCodes.IsValid(code))
            {
                throw new InvalidOperationException(ParticipantCodes.InvalidMessage);
            }
            var applied = currentState.CanConfigure ? await ConfigureAsync(requested, code) : currentState;
            if (!ParticipantCodes.IsConfirmed(code, applied.Settings?.ParticipantCode))
            {
                throw new InvalidOperationException(ParticipantCodeUnconfirmed);
            }
            if (!requested.CapturePoses && applied.Settings?.ConfirmsCaptureOff != true)
            {
                throw new InvalidOperationException(CaptureOffUnconfirmed);
            }
            var started = await RequestAsync("start");
            SetStatus(started.State == "Playing" ? "Round started." : "The round did not start. " + started.Notice, started.State != "Playing");
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { SetStatus(exception.Message, true); }
        finally { busy = false; if (!IsDisposed) RefreshControls(); }
    }

    Task<GameState> ConfigureAsync(GameSettings values, string code)
    {
        if (!ParticipantCodes.IsValid(code))
        {
            throw new InvalidOperationException(ParticipantCodes.InvalidMessage);
        }
        return RequestAsync("configure", values, code);
    }

    async Task<GameState> RequestAsync(string command, GameSettings? values = null, string? code = null,
        bool duringRound = false, bool? masterControlEnabled = null)
    {
        var current = client ?? throw new IOException("The game is not connected.");
        var result = await current.SendAsync(command, values, game, code, duringRound, masterControlEnabled);
        if (client != current || IsDisposed) throw new OperationCanceledException();
        if (!result.Ok) throw new InvalidOperationException(result.Error ?? "The game rejected the command.");
        if (command == "configure") dirty = false;
        AcceptState(result); return result;
    }

    async Task CloseGameAsync()
    {
        if (busy || !IsOpen) return;
        busy = true; RefreshControls();
        try
        {
            if (state != null) await RequestAsync("quit");
            else if (!process!.CloseMainWindow()) throw new IOException("The game window is not ready to close yet. Try again in a moment.");
            SetStatus("Closing game…");
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { SetStatus(exception.Message, true); }
        finally { busy = false; if (!IsDisposed) RefreshControls(); }
    }

    async void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (capturePath != null || allowWindowClose || !IsOpen) return;
        e.Cancel = true;
        if (closingGameForExit) return;
        closingGameForExit = true;
        RefreshControls();
        SetStatus("Closing game…");
        try
        {
            // Let an existing command finish, then ask the game to save and quit.
            var waitForCommand = DateTime.UtcNow.AddSeconds(4);
            while (busy && IsOpen && DateTime.UtcNow < waitForCommand) await Task.Delay(50);
            if (busy && IsOpen) throw new TimeoutException("A game command is still in progress. Try closing again in a moment.");
            busy = true;
            Exception? quitError = null;
            try
            {
                if (IsOpen)
                {
                    if (state != null) await RequestAsync("quit");
                    else if (!process!.CloseMainWindow()) throw new IOException("The game window is not ready to close yet.");
                }
            }
            catch (Exception exception) { quitError = exception; }
            var exitDeadline = DateTime.UtcNow.AddSeconds(5);
            while (IsOpen && DateTime.UtcNow < exitDeadline) await Task.Delay(100);
            if (IsOpen)
                throw new IOException("The game has not closed. The launcher will stay open. " + (quitError?.Message ?? "Try Close game again; no process was forcibly stopped."));
            allowWindowClose = true;
            Close();
        }
        catch (Exception exception) { SetStatus(exception.Message, true); }
        finally
        {
            closingGameForExit = false; busy = false;
            if (!IsDisposed) RefreshControls();
        }
    }

    void AcceptState(GameState result)
    {
        if (result.SceneResetting)
        {
            // The new scene may briefly report loading without the existing settings or report.
            result.ReportPath ??= state?.ReportPath;
            state = result;
            RefreshControls();
            return;
        }
        state = result;
        if (!busy && result.MasterControlEnabled is bool masterEnabled)
        {
            ShowMasterControl(masterEnabled);
        }
        if (!dirty && result.Settings != null)
        {
            result.Settings.Normalize(game);
            var settings = result.Settings.CopyToProfile();
            // Only the launcher operator can change the saved recording choice.
            settings.CapturePoses = Profile.Settings!.CapturePoses;
            if (!result.Settings.ReportsStaggeredCloudArrivals)
            {
                settings.StaggeredCloudArrivals = Profile.Settings.StaggeredCloudArrivals;
            }
            if (!result.Settings.ReportsCloudBoxDirection)
            {
                settings.CloudBoxDirection = Profile.Settings.CloudBoxDirection;
            }
            if (!result.Settings.ReportsUseCloudSpawnBoxes)
            {
                settings.UseCloudSpawnBoxes = Profile.Settings.UseCloudSpawnBoxes;
            }
            if (!result.Settings.ReportsShowPlayerTimer)
            {
                settings.ShowPlayerTimer = Profile.Settings.ShowPlayerTimer;
            }
            Profile.Settings = settings;
            FillSettings();
            SavePreferences();
        }
        RefreshControls();
    }

    void OnGameExited()
    {
        if (process != null && !HasExited(process)) return;
        int? code = null; try { code = process?.ExitCode; } catch (InvalidOperationException) { }
        ReleaseConnection();
        RefreshControls();
        SetStatus(code is null or 0 ? "Game closed." : "Game closed with exit code " + code + ".", code is not null and not 0);
    }

    void ReleaseConnection()
    {
        connectionLifetime?.Cancel(); connectionLifetime?.Dispose(); connectionLifetime = null;
        client?.Dispose(); client = null; process?.Dispose(); process = null;
        if (launchConfig != null) { try { File.Delete(launchConfig); } catch (IOException) { } catch (UnauthorizedAccessException) { } launchConfig = null; }
    }

    void RefreshControls()
    {
        bool randomSpeed = game == "Cloudreach" && cloudRandomSpeed.Checked;
        bool zoneSpeed = game == "Rainkeeper" && rainUseZoneCloudSpeed.Checked;
        if ((game == "Cloudreach" && activeGameSettings.Contains(cloudMinSpeed) != randomSpeed) ||
            (game == "Rainkeeper" && activeGameSettings.Contains(rainZoneCloudSpeed) != zoneSpeed))
        {
            RenderGameSettings();
            QueueLayoutReconcile();
        }
        bool open = IsOpen;
        bool resetting = open && state?.SceneResetting == true;
        bool blocked = busy || closingGameForExit || resetting;
        bool roundActive = open && state?.RoundActive == true;
        bool liveConfiguration = roundActive && state?.MasterControlEnabled == true && masterControl.Checked;
        bool configurable = !blocked && (!open || state?.CanConfigure == true && !state.Finalizing && (!roundActive || liveConfiguration));
        bool betweenRounds = configurable && !roundActive;
        bool masterUnavailable = open && state?.WorldReady == true && state.MasterControlEnabled == null;
        masterControl.Enabled = !blocked && (!open || state?.WorldReady == true && !state.Finalizing && !masterUnavailable);
        bool captureUnavailable = open && state?.WorldReady == true && !capturePoses.Checked &&
            state.Settings?.ReportsCapturePoses != true;
        string code = participantCode.Text;
        string? appliedCode = state?.Settings?.ParticipantCode;
        bool codeValid = ParticipantCodes.IsValid(code);
        bool codeUnavailable = open && state?.WorldReady == true && code.Length > 0 && appliedCode == null;
        bool codePending = open && !roundActive && appliedCode != null && !ParticipantCodes.IsConfirmed(code, appliedCode);
        participantCode.Enabled = betweenRounds;
        participantHelp.Text = !codeValid ? ParticipantCodes.InvalidMessage
            : codeUnavailable ? "Update the game build or clear the code to start."
            : ParticipantCodeHelp;
        participantHelp.ForeColor = codeValid && !codeUnavailable ? Muted : Color.FromArgb(153, 81, 40);
        foreach (var item in settingsControls) item.Enabled = configurable;
        useCloudSpawnBoxes.Enabled = configurable && (!open || state?.Settings?.ReportsUseCloudSpawnBoxes == true);
        playerTimer.Enabled = configurable && (!open || state?.Settings?.ReportsShowPlayerTimer == true);
        capturePoses.Enabled = betweenRounds;
        duration.Enabled = configurable && roundTimer.Checked;
        cloudSpeed.Enabled = configurable && game == "Cloudreach" && !randomSpeed;
        cloudMinSpeed.Enabled = cloudMaxSpeed.Enabled = configurable && randomSpeed;
        rainZoneCloudSpeed.Enabled = configurable && zoneSpeed;
        UpdateTintButton();
        posture.Enabled = betweenRounds && game != "Cloudreach";
        ascent.Enabled = configurable;
        dwell.Enabled = configurable && interaction.SelectedIndex != 0;
        hand.Enabled = configurable && interaction.SelectedIndex != 1;
        foreach (var item in gameButtons)
        {
            item.Value.Enabled = !open && !blocked;
            item.Value.BackColor = !item.Value.Enabled ? Color.FromArgb(239, 243, 237) : item.Key == game ? Teal : Pale;
            item.Value.ForeColor = !item.Value.Enabled ? Muted : item.Key == game ? Color.White : Ink;
            item.Value.FlatAppearance.BorderColor = item.Key == game ? Teal : Color.FromArgb(212, 224, 215);
        }
        vr.Enabled = desktop.Enabled = browse.Enabled = !open && !blocked;
        executable.Text = Profile.ExecutablePath == null ? "Build not found. Use Locate build to select the game executable." : "Build: " + Profile.ExecutablePath;
        apply.Enabled = open && configurable && (roundActive || codeValid && !codeUnavailable);
        launch.Enabled = !open && !blocked && codeValid;
        launch.Text = open ? "Game open" : "Launch game";
        start.Enabled = !blocked && open && !roundActive && state?.CanStart == true && state.WorldReady && !state.Finalizing && !captureUnavailable &&
            codeValid && !codeUnavailable;
        pause.Enabled = !blocked && open && state?.State is "Playing" or "Paused";
        pause.Text = state?.State == "Paused" ? "Resume" : "Pause";
        stop.Enabled = !blocked && open && state?.CanStop == true;
        resetScene.Enabled = !blocked && open && state?.CanResetScene == true && !state.Finalizing;
        calibrate.Enabled = !blocked && open && !roundActive && state?.CanConfigure == true && state.WorldReady && state.HeadTracked;
        closeGame.Enabled = !busy && !closingGameForExit && open;
        report.Enabled = !string.IsNullOrEmpty(state?.ReportPath);
        settingsHint.Text = resetting ? "Resetting scene…"
            : open && state?.Finalizing == true ? "Saving report…"
            : masterUnavailable && masterControl.Checked ? MasterControlUnsupported
            : roundActive && !liveConfiguration ? "Settings locked."
            : captureUnavailable ? "Update the game build or enable motion recording to start."
            : open && (dirty || codePending) ? "Changes pending."
            : open ? "Applied."
            : dirty ? "Saved." : "";
        selectedGame.Text = game;
        stateLabel.Text = !open ? "Not running" : state == null ? "Opening " + game + "…" : resetting ? "Resetting scene…" : state.Finalizing ? "Saving report…" : state.State;
        stateLabel.ForeColor = !resetting && state?.State == "Playing" && open ? Teal : Ink;
        metrics.Text = state == null ? "Score: 0     Elapsed: 00:00" : string.Format(CultureInfo.InvariantCulture, "Score: {0}     Elapsed: {1:00}:{2:00}     World targets: {3}", state.Score, (int)state.ElapsedSeconds / 60, (int)state.ElapsedSeconds % 60, state.WorldTargets);
        notice.Text = !open || state == null ? ""
            : state.Notice.StartsWith("Report could not be saved:", StringComparison.Ordinal) ||
              state.Notice.StartsWith("Launch settings could not be loaded:", StringComparison.Ordinal) ||
              state.Notice.StartsWith("Tracking origin changed.", StringComparison.Ordinal) ? state.Notice
            : resetting ? ""
            : !state.WorldReady ? state.IsXR && !state.HeadTracked ? "Waiting for headset tracking…" : "Loading…"
            : "";
        UpdateStatusLayout();
        RefreshSettingResets();
    }

    void SavePreferences()
    {
        if (capturePath != null) return;
        try { LocalStore.Save(preferences); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { SetStatus("Settings could not be saved: " + exception.Message, true); }
    }

    void SetStatus(string value, bool error = false)
    {
        if (IsDisposed) return;
        status.Text = value; status.ForeColor = error ? Color.FromArgb(153, 81, 40) : Muted;
        UpdateStatusLayout();
    }

    void UpdateStatusLayout()
    {
        notice.Visible = !string.IsNullOrEmpty(notice.Text);
        status.Visible = !string.IsNullOrEmpty(status.Text);
    }

    void OpenReport()
    {
        string? path = state?.ReportPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { SetStatus("The report file is not available yet.", true); return; }
        try { Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute = true }); }
        catch (Exception exception) { SetStatus("Could not open the report: " + exception.Message, true); }
    }

    void OpenReportsFolder()
    {
        try
        {
            string folder = ReportFolders.ForGame(game);
            Directory.CreateDirectory(folder);
            using var explorer = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            SetStatus("Could not open the reports folder: " + exception.Message, true);
        }
    }

    static Panel Card() => new() { BackColor = Color.White, Padding = new Padding(20, 16, 20, 12), Dock = DockStyle.Fill, Margin = Padding.Empty };
    static Label LabelText(string text, float size, bool bold, Color color) => new() { Text = text, AutoSize = true, Dock = DockStyle.Top, ForeColor = color, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = Padding.Empty, UseCompatibleTextRendering = false };
    static ComboBox Choice(params string[] values)
    {
        var value = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill, IntegralHeight = false, DropDownHeight = 220, Margin = Padding.Empty };
        value.Items.AddRange(values); value.SelectedIndex = 0; return value;
    }
    static NumericUpDown Number(decimal min, decimal max, decimal value, int decimals, decimal step) => new() { Minimum = min, Maximum = max, Value = value, DecimalPlaces = decimals, Increment = step, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = Padding.Empty };
    int D(int logical) => initialLayout ? logical : LogicalToDeviceUnits(logical);

    Control Field(string label, Control input)
    {
        var field = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 0, D(18), D(10)) };
        switchLayoutBatch?.Add(field);
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        field.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var inputRow = new RowStyle(SizeType.AutoSize); field.RowStyles.Add(inputRow); inputRows[input] = inputRow;
        var caption = LabelText(label, 9, false, Muted); caption.Dock = DockStyle.Fill; caption.Margin = new Padding(0, 0, 0, D(4));
        fieldCaptions[input] = caption;
        if (activeFontScale != 1) caption.Font = new Font(caption.Font.FontFamily, (float)(9 * activeFontScale), caption.Font.Style);
        input.Dock = DockStyle.Top;
        var reset = SettingResetButton(input);
        field.Controls.Add(caption, 0, 0); field.SetColumnSpan(caption, 2);
        field.Controls.Add(input, 0, 1); field.Controls.Add(reset, 1, 1); return field;
    }

    Control CheckField(CheckBox input)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Margin = new Padding(0, D(5), D(18), 0) };
        switchLayoutBatch?.Add(row);
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        input.Margin = Padding.Empty; input.Anchor = AnchorStyles.Left;
        row.Controls.Add(input, 0, 0); row.Controls.Add(SettingResetButton(input), 1, 0);
        return row;
    }

    Button SettingResetButton(Control input)
    {
        var button = settingResets[input].Button;
        button.Margin = new Padding(D(6), 0, 0, 0); button.MinimumSize = new Size(D(24), D(24));
        return button;
    }

    sealed record SettingReset(Button Button, Func<GameSettings, object> Value, Action<GameSettings> Restore, Func<GameSettings, string> DefaultText);

    void BuildSettingResets()
    {
        void Add(Control input, string label, Func<GameSettings, object> value, Action<GameSettings> restore, Func<GameSettings, string> text)
        {
            var button = new ResetIconButton { Anchor = AnchorStyles.Right,
                ForeColor = Teal, AccessibleName = "Reset " + label + " to default" };
            button.Click += (_, _) => ResetSetting(input);
            settingResets.Add(input, new(button, value, restore, text));
        }
        Add(posture, "posture", s => s.Posture, s => posture.SelectedIndex = game != "Cloudreach" && s.Posture == "Standing" ? 1 : 0,
            s => s.Posture == "LyingDown" ? "Lying down" : s.Posture);
        Add(duration, "round duration", s => s.DurationSeconds, s => duration.Value = (decimal)s.DurationSeconds, s => $"{s.DurationSeconds:0} seconds");
        Add(roundTimer, "round time limit", s => s.RoundTimerEnabled,
            s => roundTimer.Checked = s.RoundTimerEnabled, s => s.RoundTimerEnabled ? "On" : "Off");
        Add(playerTimer, "player timer", s => s.ShowPlayerTimer,
            s => playerTimer.Checked = s.ShowPlayerTimer, s => s.ShowPlayerTimer ? "On" : "Off");
        Add(interaction, "interaction", s => s.InputMode, s => interaction.SelectedIndex = s.InputMode, s => interaction.Items[s.InputMode]!.ToString()!);
        Add(hand, "controller", s => s.LeftController, s => hand.SelectedIndex = s.LeftController ? 1 : 0, s => s.LeftController ? "Left controller" : "Right controller");
        Add(sound, "soundscape", s => s.AudioChoice, s => sound.SelectedIndex = s.AudioChoice, s => sound.Items[s.AudioChoice]!.ToString()!);
        Add(volume, "audio volume", s => s.AudioVolume, s => volume.Value = (decimal)(s.AudioVolume * 100), s => $"{s.AudioVolume * 100:0}%");
        Add(configurationDebug, "configuration debug panel", s => s.ShowConfigurationDebug, s => configurationDebug.Checked = s.ShowConfigurationDebug, s => s.ShowConfigurationDebug ? "On" : "Off");
        Add(capturePoses, "motion recording", s => s.CapturePoses,
            s => capturePoses.Checked = s.CapturePoses, s => s.CapturePoses ? "On" : "Off");
        Add(difficulty, "difficulty", s => s.Difficulty, s => difficulty.SelectedIndex = s.Difficulty, s => difficulty.Items[s.Difficulty]!.ToString()!);
        Add(dwell, "head dwell time", s => s.DwellSeconds, s => dwell.Value = (decimal)s.DwellSeconds, s => $"{s.DwellSeconds:0.0} seconds");
        Add(ascent, "gentle ascent", s => s.AscentEnabled, s => ascent.Checked = s.AscentEnabled, s => s.AscentEnabled ? "On" : "Off");
        Add(platformSpeed, "platform speed", s => s.PlatformSpeedMultiplier,
            s => platformSpeed.Value = (decimal)s.PlatformSpeedMultiplier, s => $"{s.PlatformSpeedMultiplier:0.##}×");
        Add(cloudSpeed, "cloud speed", s => s.CloudSpeed, s => cloudSpeed.Value = (decimal)s.CloudSpeed, s => $"{s.CloudSpeed:0.00} m/s");
        Add(cloudRandomSpeed, "random speed", s => s.CloudRandomSpeed, s => cloudRandomSpeed.Checked = s.CloudRandomSpeed, s => s.CloudRandomSpeed ? "On" : "Off");
        Add(cloudMinSpeed, "minimum speed", s => s.CloudMinSpeed, s => cloudMinSpeed.Value = (decimal)s.CloudMinSpeed, s => $"{s.CloudMinSpeed:0.00} m/s");
        Add(cloudMaxSpeed, "maximum speed", s => s.CloudMaxSpeed, s => cloudMaxSpeed.Value = (decimal)s.CloudMaxSpeed, s => $"{s.CloudMaxSpeed:0.00} m/s");
        Add(cloudSize, "cloud size", s => s.CloudSize, s => cloudSize.Value = (decimal)(s.CloudSize * 100), s => $"{s.CloudSize * 100:0}%");
        Add(cloudCount, "cloud density", s => s.CloudCount, s => cloudCount.Value = s.CloudCount, s => $"{s.CloudCount} clouds");
        Add(cloudDirection, "cloud direction", s => s.CloudDirection, s => cloudDirection.SelectedIndex = s.CloudDirection switch { "FromLeft" => 1, "FromRight" => 2, "FromTop" => 3, "FromBottom" => 4, _ => 0 },
            s => s.CloudDirection switch { "FromLeft" => "Left", "FromRight" => "Right", "FromTop" => "Top", "FromBottom" => "Bottom", _ => "Both sides" });
        Add(cloudBoxDirection, "cloud box direction", s => s.CloudBoxDirection,
            s => cloudBoxDirection.SelectedIndex = Math.Max(0, Array.IndexOf(CloudBoxDirections, s.CloudBoxDirection)),
            s => cloudBoxDirection.Items[Math.Max(0, Array.IndexOf(CloudBoxDirections, s.CloudBoxDirection))]!.ToString()!);
        Add(useCloudSpawnBoxes, "use cloud spawn boxes", s => s.UseCloudSpawnBoxes,
            s => useCloudSpawnBoxes.Checked = s.UseCloudSpawnBoxes, s => s.UseCloudSpawnBoxes ? "On" : "Off");
        Add(cloudTint, "cloud tint", s => s.CloudTint, s => { cloudTint.Text = s.CloudTint; UpdateTintButton(); }, s => s.CloudTint);
        Add(cloudRotation, "cloud rotation", s => s.CloudRotation, s => cloudRotation.Checked = s.CloudRotation, s => s.CloudRotation ? "On" : "Off");
        Add(staggeredCloudArrivals, "staggered cloud arrivals", s => s.StaggeredCloudArrivals,
            s => staggeredCloudArrivals.Checked = s.StaggeredCloudArrivals, s => s.StaggeredCloudArrivals ? "On" : "Off");
        Add(playerScore, "player score", s => s.ShowPlayerScore, s => playerScore.Checked = s.ShowPlayerScore, s => s.ShowPlayerScore ? "On" : "Off");
        Add(rainCloudSpeed, "shared cloud speed", s => s.RainCloudSpeed, s => rainCloudSpeed.Value = (decimal)s.RainCloudSpeed, s => $"{s.RainCloudSpeed:0.00} m/s");
        Add(rainGardenCloudSpacing, "garden cloud spacing", s => s.RainGardenCloudSpacing, s => rainGardenCloudSpacing.Value = (decimal)s.RainGardenCloudSpacing, s => $"{s.RainGardenCloudSpacing:0.#} m");
        Add(rainSkyCloudsPerAltitude, "sky clouds per altitude", s => s.RainSkyCloudsPerAltitude, s => rainSkyCloudsPerAltitude.Value = s.RainSkyCloudsPerAltitude, s => $"{s.RainSkyCloudsPerAltitude} clouds");
        Add(rainUseZoneCloudSpeed, "separate watering zone speed", s => s.RainUseZoneCloudSpeed,
            s => rainUseZoneCloudSpeed.Checked = s.RainUseZoneCloudSpeed, s => s.RainUseZoneCloudSpeed ? "Use separate speed" : "Use shared speed");
        Add(rainZoneCloudSpeed, "watering zone speed", s => s.RainZoneCloudSpeed, s => rainZoneCloudSpeed.Value = (decimal)s.RainZoneCloudSpeed, s => $"{s.RainZoneCloudSpeed:0.00} m/s");
    }

    void RefreshSettingResets()
    {
        var defaults = GameSettings.Default(game); var current = ReadSettings();
        foreach (var pair in settingResets)
        {
            var reset = pair.Value;
            reset.Button.Enabled = pair.Key.Enabled && !Equals(reset.Value(current), reset.Value(defaults));
            string tooltip = "Reset to default: " + reset.DefaultText(defaults);
            if (tooltips.GetToolTip(reset.Button) != tooltip) tooltips.SetToolTip(reset.Button, tooltip);
            if (tooltips.GetToolTip(pair.Key) != tooltip) tooltips.SetToolTip(pair.Key, tooltip);
            reset.Button.AccessibleDescription = tooltip;
        }
    }

    void ResetSetting(Control input)
    {
        var reset = settingResets[input];
        if (!input.Enabled || !reset.Button.Enabled) return;
        updating = true;
        try
        {
            reset.Restore(GameSettings.Default(game));
            if (input == cloudMinSpeed || input == cloudMaxSpeed) KeepCloudSpeedRangeOrdered(input);
        }
        finally { updating = false; }
        SettingsChanged();
    }
    static Button ActionButton(string label, bool primary)
    {
        var button = new RoundedButton { Text = label, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(108, 0), Padding = new Padding(12, 6, 12, 6), FlatStyle = FlatStyle.Flat, BackColor = primary ? Teal : Pale, ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9, FontStyle.Bold), UseVisualStyleBackColor = false, UseCompatibleTextRendering = false, TextAlign = ContentAlignment.MiddleCenter };
        button.EnabledChanged += (_, _) =>
        {
            button.BackColor = !button.Enabled ? Color.FromArgb(239, 243, 237) : primary ? Teal : Pale;
            button.ForeColor = !button.Enabled ? Muted : primary ? Color.White : Ink;
        };
        button.FlatAppearance.BorderSize = 0; return button;
    }
}
