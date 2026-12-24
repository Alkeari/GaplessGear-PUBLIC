using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GaplessGear.Helpers;
using TpacTool.Lib;

namespace GaplessGear.Services;

/// <summary>Reads armor meshes' points from the modules' asset packages, which the running game does not hand out.
/// The packages' tables are read once in the background (about 12 s for 130 GB of mods); a mesh's points only when
/// first asked for.</summary>
internal static class MeshFiles
{
    private static readonly ConcurrentDictionary<string, Metamesh> Index = new();
    private static readonly ConcurrentDictionary<string, (float X, float Y)[]?> Points = new();
    private static volatile bool _ready;

    /// <summary>False until every package has been read; until then nothing is known.</summary>
    public static bool Ready => _ready;

    /// <summary>Reads the given module folders in load order; a mesh a later module also holds is taken from it, as the
    /// game draws it.</summary>
    public static void Start(IReadOnlyList<string> modules) => Task.Run(() =>
    {
        try
        {
            int files = 0;
            foreach (var dir in modules)
            {
                var packages = Path.Combine(dir, "AssetPackages");
                if (!Directory.Exists(packages)) continue;
                foreach (var file in Directory.GetFiles(packages, "*.tpac", SearchOption.AllDirectories))
                {
                    try
                    {
                        foreach (var m in new AssetPackage(file).Items.OfType<Metamesh>()) Index[m.Name] = m;
                        files++;
                    }
                    catch (Exception e) { GearLog.Once("Package " + Path.GetFileName(file), e); }
                }
            }
            GearLog.Info($"Read {Index.Count} meshes from {files} packages");
        }
        catch (Exception e) { GearLog.Error("Reading the packages failed", e); }
        _ready = true;
    });

    /// <summary>The nearest level of detail's points on the positive side (one arm), as distance out and depth; null
    /// when no package holds the mesh.</summary>
    public static (float X, float Y)[]? Arm(string name) => !_ready ? null : Points.GetOrAdd(name, n =>
    {
        if (!Index.TryGetValue(n, out var m)) return null;
        try
        {
            lock (m)
                return m.Meshes.Where(x => x.Lod == 0).SelectMany(x => x.EditData.Data.Positions)
                    .Where(p => p.X > 0f).Select(p => (p.X, p.Y)).ToArray();
        }
        catch (Exception e) { GearLog.Once("Mesh " + n, e); return null; }
    });
}
