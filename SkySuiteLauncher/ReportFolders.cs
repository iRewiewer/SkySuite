using System.Runtime.InteropServices;

namespace SkySuiteLauncher;

internal static class ReportFolders
{
    static readonly Guid LocalLowFolderId = new("A520A1A4-1780-4FF6-BD18-167343C5AF16");
    const uint DontVerify = 0x00004000;
    const string UnityCompany = "TRAVEE Prototypes";

    internal static string ForGame(string game)
    {
        if (!GameLocator.Games.Contains(game))
        {
            throw new ArgumentException("Unknown SkySuite game.", nameof(game));
        }

        // Unity uses the Windows LocalLow known folder for persistent player data.
        Application.OleRequired();
        int result = SHGetKnownFolderPath(in LocalLowFolderId, DontVerify, IntPtr.Zero, out IntPtr path);
        try
        {
            Marshal.ThrowExceptionForHR(result);
            string localLow = Marshal.PtrToStringUni(path) ??
                throw new InvalidOperationException("Windows did not return a LocalLow folder.");
            if (!Path.IsPathFullyQualified(localLow))
            {
                throw new InvalidOperationException("Windows did not return a full LocalLow folder path.");
            }
            return Path.Combine(localLow, UnityCompany, game, "Sessions");
        }
        finally
        {
            Marshal.FreeCoTaskMem(path);
        }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHGetKnownFolderPath(in Guid folderId, uint flags, IntPtr token, out IntPtr path);
}
