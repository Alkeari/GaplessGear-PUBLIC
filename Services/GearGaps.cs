using System;
using System.Collections.Concurrent;
using System.Linq;
using GaplessGear.Helpers;
using TaleWorlds.Core;
using TaleWorlds.Engine;

namespace GaplessGear.Services;

/// <summary>Measures the worn pieces' own meshes and asks <see cref="GapRules"/> how the set must be drawn.</summary>
internal static class GearGaps
{
    private readonly struct Box
    {
        public Box(float reach, float bottom, float top, float legTop) { Reach = reach; Bottom = bottom; Top = top; LegTop = legTop; }
        public readonly float Reach, Bottom, Top;
        /// <summary>The lower of the left and right tops, so a greave on one leg counts as its bare side.</summary>
        public readonly float LegTop;
    }

    private const float SideMargin = 0.02f;
    /// <summary>The lining's meshes are its levels of detail, nearest first; this many cast a shadow.</summary>
    private const int NearLods = 2;

    private static readonly ConcurrentDictionary<string, Box?> Boxes = new();
    private static readonly ConcurrentDictionary<string, byte> Logged = new();
    // A battle draws the same few sets over and over, so each is judged once.
    private static readonly ConcurrentDictionary<(ItemObject?, ItemObject?, ItemObject?, ItemObject?, SkinMask, bool), Fix> Fixes = new();

    /// <summary>Each game loads its own items, so the last game's are let go.</summary>
    public static void Forget() => Fixes.Clear();

    /// <summary>The fix for either sex: the skin mask is asked for without one.</summary>
    public static Fix Judge(Equipment equipment, SkinMask mask)
    {
        var fix = Judge(equipment, mask, false);
        var female = Judge(equipment, mask, true);
        fix.ShowHands |= female.ShowHands;
        fix.ShowLegs |= female.ShowLegs;
        return fix;
    }

    public static Fix Judge(Equipment equipment, SkinMask mask, bool female)
    {
        var body = Shown(equipment, EquipmentIndex.Body);
        var gloves = Shown(equipment, EquipmentIndex.Gloves);
        var boots = Shown(equipment, EquipmentIndex.Leg);
        // the game picks the slim sleeve by the real gloves, not by a cosmetic over them
        var realGloves = equipment[EquipmentIndex.Gloves].Item;
        var key = (body, gloves, boots, realGloves, mask, female);
        if (Fixes.TryGetValue(key, out var fix)) return fix;
        fix = Judge(body, gloves, boots, realGloves, mask, female);
        if (MeshFiles.Ready) Fixes[key] = fix; // judged again once the packages are read
        return fix;
    }

    private static Fix Judge(ItemObject? body, ItemObject? gloves, ItemObject? boots, ItemObject? realGloves, SkinMask mask, bool female)
    {
        var worn = new Worn
        {
            BodySkin = (mask & SkinMask.BodyVisible) != 0,
            HandSkin = (mask & SkinMask.HandsVisible) != 0,
            LegSkin = (mask & SkinMask.LegsVisible) != 0,
        };

        if (body != null)
        {
            if (Measure(body, female, false) is not { } full) return default; // no readable mesh, nothing to go by
            worn.Hem = full.Bottom;
            worn.Sleeve = full.Reach;
            if (realGloves?.ArmorComponent is { IsNoSlim: false } && Measure(body, female, true) is { } slim)
            {
                worn.SlimSleeve = slim.Reach;
                if (MeshFiles.Arm(MeshName(body, female, true)!) is { } s && MeshFiles.Arm(MeshName(body, female, false)!) is { } f)
                    worn.SlimNarrows = SleeveShape.NarrowsAt(s, f);
            }
        }
        if (gloves != null && Measure(gloves, female, false) is { } glove)
            // read from the glove's own points where its package can be read; the box's estimate is up to 4 cm out
            worn.GloveStart = MeshName(gloves, female, false) is { } g && MeshFiles.Arm(g) is { Length: > 0 } hand ? hand.Min(p => p.X) : GapRules.GloveStart(glove.Top);
        if (boots != null && Measure(boots, female, false) is { } boot) worn.BootTop = boot.LegTop;

        var fix = GapRules.Judge(worn);
        if (fix.Any)
        {
            string set = (body?.StringId ?? "none") + " + " + (gloves?.StringId ?? "none") + " + " + (boots?.StringId ?? "none");
            if (Logged.Count < 500 && Logged.TryAdd(set, 0))
                GearLog.Info("Fixed " + set + ":" + (fix.FullSleeve ? " full sleeve" : "") + (fix.LegLining != null ? " leg lining" : "") + (fix.ArmLining != null ? " arm lining" : "")
                    + (fix.ShowHands ? " hands" : "") + (fix.ShowLegs ? " legs" : ""));
        }
        return fix;
    }

    /// <summary>The lining meshes tools/Lining.cs builds, by the names it gives them.</summary>
    public static void AddLining(MetaMesh armor, Fix fix, bool female)
    {
        Add("legs", fix.LegLining);
        Add("arms", fix.ArmLining);

        void Add(string limb, Span? span)
        {
            if (span is not { } s) return;
            string name = "gapless_gear_" + limb + (female ? "_female_" : "_male_") + s.Name;
            if (MetaMesh.GetCopy(name, false, true) is { } lining)
            {
                // far away its shadow is not worth a second draw for each soldier
                for (int i = NearLods; i < lining.MeshCount; i++) lining.GetMeshAtIndex(i).SetVisibilityMask(VisibilityMaskFlags.Final);
                armor.MergeMultiMeshes(lining);
            }
            else if (Logged.TryAdd(name, 0)) GearLog.Info("ERROR: no mesh " + name);
        }
    }

    public static ItemObject? Shown(Equipment equipment, EquipmentIndex slot) =>
        equipment[slot].CosmeticItem ?? equipment[slot].Item;

    /// <summary>The mesh the game draws, looked up in the order ItemObjectViewExtensions.GetMultiMeshCopyWithGenderData
    /// uses; for <paramref name="slim"/>, null unless a slim mesh is what it would draw.</summary>
    private static Box? Measure(ItemObject item, bool female, bool slim) =>
        MeshName(item, female, slim) is { } name ? Boxes.GetOrAdd(name, n => Read(MetaMesh.GetCopy(n, false, true))) : null;

    private static readonly ConcurrentDictionary<string, string?> Names = new();

    /// <summary>The name of the mesh the game draws, found in the order ItemObjectViewExtensions.GetMultiMeshCopyWithGenderData
    /// uses; for <paramref name="slim"/>, null unless a slim mesh is what it would draw.</summary>
    private static string? MeshName(ItemObject item, bool female, bool slim)
    {
        string? name = item.MultiMeshName;
        if (string.IsNullOrEmpty(name)) return null;
        bool variant = female && item.ArmorComponent?.MultiMeshHasGenderVariations == true;
        return Names.GetOrAdd(name + (variant ? "|f" : "|m") + (slim ? "|slim" : ""), _ =>
        {
            string? Have(string n) => MetaMesh.GetCopy(n, false, true) != null ? n : null;
            var sexed = Have(name + (variant ? "_female" : "_male"));
            if (slim) return sexed != null ? null : Have(name + (variant ? "_converted_slim" : "_slim"));
            return sexed ?? (variant ? Have(name + "_converted") : null) ?? Have(name);
        });
    }

    private static Box? Read(MetaMesh? meta)
    {
        if (meta == null) return null;
        float reach = 0f, bottom = float.MaxValue, top = float.MinValue, left = float.MinValue, right = float.MinValue;
        for (int i = 0; i < meta.MeshCount; i++)
        {
            if ((meta.GetLodMaskForMeshAtIndex(i) & 1) == 0) continue;
            var mesh = meta.GetMeshAtIndex(i);
            var lo = mesh.GetBoundingBoxMin();
            var hi = mesh.GetBoundingBoxMax();
            reach = Math.Max(reach, Math.Max(-lo.x, hi.x));
            bottom = Math.Min(bottom, lo.z);
            top = Math.Max(top, hi.z);
            bool both = lo.x < -SideMargin && hi.x > SideMargin;
            if (both || lo.x + hi.x < 0) left = Math.Max(left, hi.z);
            if (both || lo.x + hi.x >= 0) right = Math.Max(right, hi.z);
        }
        return bottom > top ? null : new Box(reach, bottom, top, Math.Max(bottom, Math.Min(left, right)));
    }
}
