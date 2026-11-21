namespace SkySuiteLauncher;

internal static class GameLocator
{
    public static readonly string[] Games = ["Cloudreach", "Rainkeeper", "Skyward"];

    public static bool IsGameBuild(string path, string game, out string reason)
    {
        reason = "";
        try
        {
            if (!string.Equals(Path.GetFileName(path), game + ".exe", StringComparison.OrdinalIgnoreCase))
                reason = "Choose " + game + ".exe from its complete Windows build folder.";
            else if (!File.Exists(path)) reason = "The game executable was not found.";
            else if (!Directory.Exists(Path.Combine(Path.GetDirectoryName(path)!, game + "_Data")))
                reason = "The " + game + "_Data folder is missing. Keep the complete game build together.";
            else if (!File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "UnityPlayer.dll")))
                reason = "UnityPlayer.dll is missing. Keep the complete game build together.";
            return reason.Length == 0;
        }
        catch (Exception exception) { reason = exception.Message; return false; }
    }

    public static string? Find(string game, string? remembered, string baseDirectory)
    {
        // A valid explicit/remembered choice must be the executable that launches.
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(remembered)) candidates.Add(remembered);
        candidates.Add(Path.Combine(baseDirectory, "Games", game, game + ".exe"));
        candidates.Add(Path.Combine(baseDirectory, game, game + ".exe"));
        var ancestor = new DirectoryInfo(baseDirectory);
        for (int i = 0; i < 6 && ancestor != null; i++, ancestor = ancestor.Parent)
        {
            candidates.Add(Path.Combine(ancestor.FullName, "Games", game, game + ".exe"));
            candidates.Add(Path.Combine(ancestor.FullName, game, "Builds", "Windows", game + ".exe"));
        }
        foreach (string candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            if (IsGameBuild(candidate, game, out _)) return Path.GetFullPath(candidate);
        return null;
    }
}
