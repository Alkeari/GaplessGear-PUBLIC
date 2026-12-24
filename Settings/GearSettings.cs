using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using TaleWorlds.Localization;

namespace GaplessGear.Settings;

public class GearSettings : AttributeGlobalSettings<GearSettings>
{
    public override string Id => Helpers.PresetPath.SettingsId;
    public override string DisplayName => new TextObject("{=GPG_settings_title}Gapless Gear").ToString();
    /// <summary>MCM joins this onto Configs\ModSettings\Global\ as a plain string, so stepping up one folder puts the file in Configs\ModSettings\Gapless Gear\ with MCM still loading and saving it.</summary>
    public override string FolderName => "..\\" + Helpers.ModPaths.ModName;
    public override string FormatType => "json2";

    [SettingPropertyGroup("{=GPG_settings_group_general}General")]
    [SettingPropertyBool("{=GPG_settings_update_notice}Update Notice", RequireRestart = false,
        HintText = "{=GPG_settings_update_notice_hint}Once per game start, asks alkeari.com which version of Gapless Gear is newest and shows a message when a newer one is out. Sends nothing about you or your game.")]
    public bool UpdateNotice { get; set; } = true;
}
