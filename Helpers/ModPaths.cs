using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace GaplessGear.Helpers;

/// <summary>Pure path and file-name logic: settings and logs sit in the game's Configs folder, each in a folder named for the mod. No game types, so it stands alone.</summary>
internal static class ModPaths
{
    public const string ModName = "Gapless Gear";
    public const int KeepLogs = 5;

    private static readonly string[] ConfigsParts = { "UserData", "Documents", "Configs" };
    private static readonly Regex LogName = new(@"^\d{8} - \d{6} - " + Regex.Escape(ModName) + @"\.log$", RegexOptions.CultureInvariant);

    /// <summary>The running install's root from the game's base path: a BEM instance keeps the game in its Game folder with its
    /// UserData beside it, so the instance folder is the root then; any other base path is used as is.</summary>
    public static string InstallRoot(string basePath)
    {
        var root = Path.GetFullPath(basePath);
        try
        {
            var trimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var parent = Path.GetDirectoryName(trimmed);
            if (parent != null && string.Equals(Path.GetFileName(trimmed), "Game", StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(Path.Combine(parent, "UserData")))
                return parent;
        }
        catch { }
        return root;
    }

    /// <summary>The Configs folder the game and MCM use. <paramref name="gameConfigs"/> is what the game's own path API reports (correct on Steam, GOG, Epic and BEM alike); when it is missing or not a full path, the BEM layout under the install is used.</summary>
    public static string ConfigsRoot(string? gameConfigs, string installRoot)
    {
        if (!string.IsNullOrWhiteSpace(gameConfigs) && Path.IsPathRooted(gameConfigs))
        {
            try { return Path.GetFullPath(gameConfigs); } catch { }
        }
        return FallbackConfigs(installRoot);
    }

    /// <summary>The BEM-instance layout: UserData\Documents\Configs under the install root.</summary>
    public static string FallbackConfigs(string installRoot)
    {
        if (string.IsNullOrWhiteSpace(installRoot)) throw new ArgumentException("install root is empty", nameof(installRoot));
        var p = Path.GetFullPath(installRoot);
        foreach (var part in ConfigsParts) p = Path.Combine(p, part);
        return p;
    }

    public static string LogFolder(string configsRoot) => Folder(configsRoot, "ModLogs");

    public static string SettingsFolder(string configsRoot) => Folder(configsRoot, "ModSettings");

    public static string LogFileName(DateTime localStart) =>
        localStart.ToString("yyyyMMdd - HHmmss", System.Globalization.CultureInfo.InvariantCulture) + " - " + ModName + ".log";

    public static string LogFile(string configsRoot, DateTime localStart) => Path.Combine(LogFolder(configsRoot), LogFileName(localStart));

    /// <summary>Names to delete so only the latest <paramref name="keep"/> launch logs remain; the timestamp prefix sorts by time. Names not in the launch-log form are never listed.</summary>
    public static List<string> LogsToDelete(IEnumerable<string> fileNames, int keep = KeepLogs) =>
        fileNames.Where(n => LogName.IsMatch(n)).OrderByDescending(n => n, StringComparer.Ordinal).Skip(Math.Max(keep, 0)).ToList();

    private static string Folder(string configsRoot, string kind)
    {
        if (string.IsNullOrWhiteSpace(configsRoot)) throw new ArgumentException("configs folder is empty", nameof(configsRoot));
        return Path.Combine(Path.GetFullPath(configsRoot), kind, ModName);
    }
}
