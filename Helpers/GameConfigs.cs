using System;
using System.IO;
using TaleWorlds.Engine;
using Path = System.IO.Path;
using TaleWorlds.Library;

namespace GaplessGear.Helpers;

/// <summary>Reads the Configs folder from the game's own path API, so settings and logs go where the game and MCM keep theirs on every install (Steam, GOG, Epic, BEM). Falls back to the BEM layout when the API gives nothing.</summary>
internal static class GameConfigs
{
    private static string? _cached;

    public static string Root
    {
        get
        {
            if (_cached != null) return _cached;
            string? fromGame = null;
            try { fromGame = Path.GetDirectoryName(Common.PlatformFileHelper.GetFileFullPath(new PlatformFilePath(EngineFilePaths.ConfigsPath, "x"))); }
            catch (Exception) { }
            return _cached = ModPaths.ConfigsRoot(fromGame, ModPaths.InstallRoot(BasePath.Name));
        }
    }
}
