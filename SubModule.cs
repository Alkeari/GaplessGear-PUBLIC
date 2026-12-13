using System;
using System.Collections.Generic;
using GaplessGear.Helpers;
using GaplessGear.Patches;
using GaplessGear.Services;
using GaplessGear.Settings;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace GaplessGear;

public class SubModule : MBSubModuleBase
{
    internal const string HarmonyId = "com.alkeari.gaplessgear";

    private readonly UpdateNoticeService _updateNotice = new(typeof(SubModule).Assembly.GetName().Version ?? new Version(1, 0, 0));

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        // Only the enabled modules, in load order and wherever installed (Steam Workshop included).
        var modules = new List<string>();
        foreach (var id in TaleWorlds.Engine.Utilities.GetModulesNames())
            try { modules.Add(TaleWorlds.ModuleManager.ModuleHelper.GetModuleFullPath(id)); }
            catch (Exception e) { GearLog.Once("Module " + id, e); }
        MeshFiles.Start(modules);
        GearLog.Info("Loaded, version " + typeof(SubModule).Assembly.GetName().Version);
        foreach (var patch in new[] { typeof(SkinMaskPatch), typeof(VisualsArmorPatch), typeof(MissionArmorPatch), typeof(BodyArmorPatch), typeof(McmPresetFolderPatch) })
        {
            try
            {
                var patched = new Harmony(HarmonyId).CreateClassProcessor(patch).Patch();
                GearLog.Info(patch.Name + (patched is { Count: > 0 } ? " applied" : " not needed or its target is missing"));
            }
            catch (Exception e) { GearLog.Error(patch.Name + " failed", e); }
        }
    }

    public override void OnGameEnd(Game game)
    {
        base.OnGameEnd(game);
        GearGaps.Forget();
    }

    private bool _menuReached;

    protected override void OnBeforeInitialModuleScreenSetAsRoot()
    {
        base.OnBeforeInitialModuleScreenSetAsRoot();
        _menuReached = true;
    }

    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        if (_menuReached)
        {
            // a tick later than the menu callback, so MCM has loaded the player's choice whatever the load order
            _menuReached = false;
            if (GearOptions.UpdateNotice) _updateNotice.Start();
        }
        _updateNotice.ShowIfReady();
    }
}
