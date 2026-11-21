namespace SkySuiteLauncher;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--self-test")) return SelfTests.Run().GetAwaiter().GetResult();
        int profileIndex = Array.IndexOf(args, "--profile-ui");
        string? profilePath = profileIndex >= 0 && profileIndex + 1 < args.Length ? Path.GetFullPath(args[profileIndex + 1]) : null;
        if (profilePath != null) UiPerformance.Start(profilePath);
        ApplicationConfiguration.Initialize();
        UiPerformance.Mark("applicationInitialized");
        if (args.Contains("--self-test-ui"))
        {
            bool passed = false; string? error = null;
            try
            {
                // A non-null capture path disables preference writes. The form is
                // never shown and this test never launches or connects to a game.
                using var form = new MainForm(Path.Combine(AppContext.BaseDirectory, "unused-ui-test.png"));
                form.VerifyGameSwitches(); form.VerifySettingResets(); form.VerifyGameSwitchProfiles(); passed = true;
            }
            catch (Exception exception) { error = exception.ToString(); }
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-test-results.json"), System.Text.Json.JsonSerializer.Serialize(new { passed, error }, WireJson.Options));
            return passed ? 0 : 1;
        }
        string? capture = null;
        int index = Array.IndexOf(args, "--capture-ui");
        if (index >= 0 && index + 1 < args.Length) capture = Path.GetFullPath(args[index + 1]);
        if (profilePath != null) capture = profilePath + ".unused.png";
        int gameIndex = Array.IndexOf(args, "--capture-game");
        string? captureGame = gameIndex >= 0 && gameIndex + 1 < args.Length ? args[gameIndex + 1] : null;
        int scaleIndex = Array.IndexOf(args, "--capture-font-scale");
        double fontScale = scaleIndex >= 0 && scaleIndex + 1 < args.Length && double.TryParse(args[scaleIndex + 1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double parsedScale) && parsedScale is >= 1 and <= 2 ? parsedScale : 1;
        var mainWindow = new MainForm(capture, captureGame, fontScale, args.Contains("--capture-minimum"));
        UiPerformance.Mark("formConstructed");
        Application.Run(mainWindow);
        return Environment.ExitCode;
    }
}
