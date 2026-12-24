using System;
using System.Collections.Generic;
using System.Linq;

namespace GaplessGear.Helpers;

/// <summary>Reads a sleeve's shape from its points (distance out, depth front to back), with no game types, so
/// <c>tests/</c> covers it.</summary>
public static class SleeveShape
{
    /// <summary>Slices are this wide along the arm.</summary>
    public const float Slice = 0.01f;
    /// <summary>A slim sleeve counts as narrowed where it is less than half as deep as the full sleeve at the same place.</summary>
    public const float Narrowed = 0.5f;

    /// <summary>How far out the slim sleeve narrows into a cord, or null when it never does (it is a real sleeve).
    /// Only the arm on the positive side is read; slices with no point on either mesh are skipped, and between two
    /// read slices the depth is taken to change evenly, as a long face does.</summary>
    public static float? NarrowsAt(IEnumerable<(float X, float Y)> slim, IEnumerable<(float X, float Y)> full, float from = 0.4f)
    {
        var s = Depths(slim, from);
        var f = Depths(full, from);
        (float X, float Ratio)? last = null;
        foreach (var kv in s.OrderBy(k => k.Key))
        {
            if (!f.TryGetValue(kv.Key, out float fd) || fd <= 0f) continue;
            float x = kv.Key * Slice, ratio = kv.Value / fd;
            if (ratio < Narrowed)
                return last is { } p ? p.X + (p.Ratio - Narrowed) / (p.Ratio - ratio) * (x - p.X) : x;
            last = (x, ratio);
        }
        return null;
    }

    private static Dictionary<int, float> Depths(IEnumerable<(float X, float Y)> points, float from)
    {
        var lo = new Dictionary<int, float>();
        var hi = new Dictionary<int, float>();
        foreach (var (x, y) in points)
        {
            if (x < from) continue;
            int k = (int)Math.Round(x / Slice);
            lo[k] = lo.TryGetValue(k, out float l) ? Math.Min(l, y) : y;
            hi[k] = hi.TryGetValue(k, out float h) ? Math.Max(h, y) : y;
        }
        return lo.ToDictionary(kv => kv.Key, kv => hi[kv.Key] - kv.Value);
    }
}
