using System;
using System.Linq;
using System.Reflection;
using GaplessGear.Helpers;
using GaplessGear.Services;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.Screens;

namespace GaplessGear.Patches;

/// <summary>Remembers whose armor is being drawn while the game fetches each piece's mesh.</summary>
internal static class Drawing
{
    /// <summary>The age from which the game draws a woman's armor on a woman.</summary>
    internal const float AdultAge = 14f;
    /// <summary>Null for a child: the rules are measured on adult skin.</summary>
    [ThreadStatic] internal static Equipment? Set;
    /// <summary>The wearer's sex. The mesh call is told "male" for a woman whose armor has no female version.</summary>
    [ThreadStatic] internal static bool Female;
}

[HarmonyPatch(typeof(AgentVisuals), nameof(AgentVisuals.AddArmorMultiMeshesToAgentEntity))]
internal static class VisualsArmorPatch
{
    private static void Prefix(AgentVisualsData ____data)
    {
        Drawing.Female = ____data?.SkeletonTypeData == SkeletonType.Female;
        Drawing.Set = ____data?.BodyPropertiesData.Age >= Drawing.AdultAge ? ____data.EquipmentData : null;
    }

    private static void Finalizer() => Drawing.Set = null;
}

[HarmonyPatch]
internal static class MissionArmorPatch
{
    // an explicit interface method: its name carries the interface's
    private static MethodBase TargetMethod() =>
        AccessTools.GetDeclaredMethods(typeof(MissionScreen)).Single(m => m.Name.EndsWith(".OnEquipItemsFromSpawnEquipment", StringComparison.Ordinal));

    private static void Prefix(Agent agent)
    {
        Drawing.Female = agent?.IsFemale == true;
        Drawing.Set = agent?.Age >= Drawing.AdultAge ? agent.SpawnEquipment : null;
    }

    private static void Finalizer() => Drawing.Set = null;
}

/// <summary>Draws the full sleeve instead of the slim one where the gloves are too short to hide it, and joins the
/// lining to the body armor where a limb is missing.</summary>
[HarmonyPatch(typeof(ItemObjectViewExtensions), nameof(ItemObjectViewExtensions.GetMultiMeshCopyWithGenderData))]
internal static class BodyArmorPatch
{
    private static void Prefix(ItemObject itemObject, bool isFemale, ref bool useSlimVersion, out Fix __state)
    {
        __state = default;
        if (Drawing.Set is not { } set || GearGaps.Shown(set, EquipmentIndex.Body) != itemObject) return;
        try
        {
            set.GetSkinMeshesMask(); // sets Original
            __state = GearGaps.Judge(set, SkinMaskPatch.Original, Drawing.Female);
            if (__state.FullSleeve) useSlimVersion = false;
        }
        catch (Exception e) { GearLog.Once("Sleeve", e); }
    }

    private static void Postfix(MetaMesh? __result, bool isFemale, Fix __state)
    {
        if (__result == null) return;
        // the lining's shape follows the armor it is joined to, not the wearer
        try { GearGaps.AddLining(__result, __state, isFemale); }
        catch (Exception e) { GearLog.Once("Lining", e); }
    }
}
