using System;
using System.IO;
using System.Linq;
using TaleWorlds.Library;

namespace GaplessGear.Helpers;

/// <summary>Writes to the game's own debug log and to ModLogs\Gapless Gear\<YYYYMMDD> - <HHMMSS> - Gapless Gear.log, one file per launch; a failure here never reaches the game.</summary>
internal static class GearLog
{
    private static readonly object Gate = new();
    private static string? _file;
    private static bool _folderFailed;

    public static void Info(string message)
    {
        try { Debug.Print("[Gapless Gear] " + message); }
        catch (Exception) { }
        ToFile("INFO " + message);
    }

    public static void Error(string message, Exception? e = null)
    {
        var text = "ERROR " + message + (e == null ? "" : ": " + e);
        try { Debug.Print("[Gapless Gear] " + text); }
        catch (Exception) { }
        ToFile(text);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> Seen = new();

    /// <summary>For code that runs on every character drawn: the first failure of each kind is logged, the rest are not.</summary>
    public static void Once(string what, Exception e)
    {
        if (Seen.TryAdd(what + e.GetType(), 0)) Error(what + " failed", e);
    }

    /// <summary>One log per launch; keeps the latest 5 including this one.</summary>
    private static void Prune(string dir)
    {
        try
        {
            var names = Directory.GetFiles(dir, "*.log").Select(Path.GetFileName).Where(n => n != null).Select(n => n!).ToList();
            foreach (var n in ModPaths.LogsToDelete(names, ModPaths.KeepLogs - 1)) File.Delete(Path.Combine(dir, n));
        }
        catch (Exception) { }
    }

    private static void ToFile(string line)
    {
        try
        {
            lock (Gate)
            {
                if (_folderFailed) return;
                if (_file == null)
                {
                    _file = ModPaths.LogFile(GameConfigs.Root, DateTime.Now);
                    var dir = Path.GetDirectoryName(_file)!;
                    Directory.CreateDirectory(dir);
                    Prune(dir); // runs before this launch's file exists, so it keeps KeepLogs - 1 old logs and 5 remain
                }
                File.AppendAllText(_file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + Environment.NewLine);
            }
        }
        catch (Exception) { _folderFailed = true; }
    }
}
