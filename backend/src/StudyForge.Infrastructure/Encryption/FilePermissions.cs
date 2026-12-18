using System.Runtime.InteropServices;

namespace StudyForge.Infrastructure.Encryption;

/// <summary>Keeps other accounts of the computer out of the files of StudyForge. On Windows the rights of the user's folder apply.</summary>
public static class FilePermissions
{
    /// <summary>Read and write for the owner only (0600).</summary>
    public const UnixFileMode OwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>Everything for the owner only (0700).</summary>
    public const UnixFileMode OwnerFolder = OwnerFile | UnixFileMode.UserExecute;

    private const uint GroupAndOthers = 0x3F; // 0077

    /// <summary>
    /// From now on every file and folder this program creates is for its owner only. Done for the whole process, because SQLite creates the
    /// database and its journal itself.
    /// </summary>
    public static void RestrictNewFiles()
    {
        if (!OperatingSystem.IsWindows())
        {
            _ = SetMask(GroupAndOthers);
        }
    }

    /// <summary>Takes the rights of others away from a file or folder that already exists.</summary>
    public static void Tighten(string path)
    {
        if (!OperatingSystem.IsWindows() && (File.Exists(path) || Directory.Exists(path)))
        {
            File.SetUnixFileMode(path, Directory.Exists(path) ? OwnerFolder : OwnerFile);
        }
    }

    /// <summary>Whether anybody but the owner has rights to a file.</summary>
    public static bool IsOpenToOthers(string path) => !OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & ~OwnerFolder) != 0;

    [DllImport("libc", EntryPoint = "umask")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern uint SetMask(uint mask);
}
