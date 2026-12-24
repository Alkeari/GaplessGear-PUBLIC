using System;
using System.Linq;
using System.Runtime.CompilerServices;
using GaplessGear.Helpers;

namespace GaplessGear.Settings;

/// <summary>The setting in use: MCM's when MCM is loaded, otherwise the built-in default.</summary>
internal static class GearOptions
{
    public static bool UpdateNotice
    {
        get
        {
            try
            {
                if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name is { } n && (n == "MCM" || n.StartsWith("MCMv5", StringComparison.Ordinal))))
                    return ReadFromMcm();
            }
            catch (Exception ex)
            {
                GearLog.Error("Reading MCM settings (falling back to defaults)", ex);
            }
            return true;
        }
    }

    // Kept in its own method so the JIT never resolves an MCM type unless MCM is present.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ReadFromMcm() => GearSettings.Instance?.UpdateNotice ?? true;
}
