using System;
using GaplessGear.Helpers;
using GaplessGear.Services;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace GaplessGear.Patches;

/// <summary>Draws the character's own hands or feet where nothing worn does.</summary>
[HarmonyPatch(typeof(MBEquipmentMissionExtensions), nameof(MBEquipmentMissionExtensions.GetSkinMeshesMask))]
internal static class SkinMaskPatch
{
    /// <summary>The mask the game itself gives, for callers that judge the set again.</summary>
    [ThreadStatic] internal static SkinMask Original;

    private static void Postfix(Equipment equipment, ref SkinMask __result)
    {
        Original = __result;
        try
        {
            var fix = GearGaps.Judge(equipment, __result);
            if (fix.ShowHands) __result |= SkinMask.HandsVisible;
            if (fix.ShowLegs) __result |= SkinMask.LegsVisible;
        }
        catch (Exception e) { GearLog.Once("Skin", e); }
    }
}
