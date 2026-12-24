using System;

namespace GaplessGear.Helpers;

/// <summary>What a character wears, as measured from the pieces: metres in the pose armor is modelled in. Sleeves and
/// gloves are distances out from the middle of the body, hems and boots are heights.</summary>
public struct Worn
{
    public bool BodySkin, HandSkin, LegSkin;
    /// <summary>Null when no body armor is worn.</summary>
    public float? Hem;
    public float Sleeve;
    /// <summary>Reach of the thin sleeve the game draws under gloves; null when the armor has none or it is not used.</summary>
    public float? SlimSleeve;
    /// <summary>Where that slim sleeve narrows into a cord (<see cref="SleeveShape.NarrowsAt"/>); null when it is a real
    /// sleeve or its shape could not be read.</summary>
    public float? SlimNarrows;
    /// <summary>Null when no glove is drawn.</summary>
    public float? GloveStart;
    /// <summary>0 when no boot is drawn.</summary>
    public float BootTop;
}

/// <summary>A piece of the mod's own cloth lining, from one of its cuts to a later one.</summary>
public struct Span
{
    public int From, To;
    /// <summary>The outer end is worn over the bare shin or wrist, so it is a little wider than the skin. Otherwise it is
    /// narrower, to stay inside the boot or glove.</summary>
    public bool OverSkin;
    public string Name => From + "_" + To + (OverSkin ? "_skin" : "");
}

public struct Fix
{
    public bool ShowHands, ShowLegs, FullSleeve;
    /// <summary>Cloth drawn where the armor hides the body and leaves part of a limb missing. The whole body is never
    /// drawn back: armor that hides it is shaped without it, so skin came through.</summary>
    public Span? LegLining, ArmLining;
    public bool Any => ShowHands || ShowLegs || FullSleeve || LegLining != null || ArmLining != null;
}

/// <summary>Decides from measurements alone how a set must be drawn so no limb is missing and no wrist is a thin cord.
/// No item, family or module name is read, so armor from any mod is judged the same way.</summary>
public static class GapRules
{
    // The game's own skin: the body mesh holds the thighs and the arms to the wrist, the "legs" mesh only the feet to the knee.
    public const float BodySkinHem = 0.381f, BodySkinReach = 0.59f, FeetSkinTop = 0.397f, HandSkinStart = 0.55f;
    // Vanilla-style armor passes the boot or feet skin by 1 to 2 cm, so a leg is missing only where the two do not meet.
    public const float LegOverlap = 0f, ArmOverlap = 0.03f;
    /// <summary>A glove that starts this far past where the slim sleeve narrows leaves the cord showing.</summary>
    public const float CordShows = 0.02f;
    /// <summary>Armor that reaches the ground or the fingers has its own feet or hands.</summary>
    public const float OwnFeetHem = 0.1f, OwnHandsReach = 0.75f;

    /// <summary>Where the lining can start and end: heights for the legs, distances out for the arms. One mesh is shipped
    /// for each pair, so only what bridges the gap is drawn. Changing one needs tools/Build-Lining.ps1 run again.</summary>
    public static readonly float[] LegCuts = { 0.09f, 0.17f, 0.25f, 0.33f, 0.41f, 0.53f, 0.65f, 0.77f, 0.89f, 1.05f },
        ArmCuts = { 0.24f, 0.33f, 0.42f, 0.51f, 0.57f, 0.63f, 0.66f };
    /// <summary>How far the lining runs on inside the pieces it joins. A hem is loose and seen from below, so it needs more.</summary>
    public const float InBoot = 0.04f, InHem = 0.12f, InSleeve = 0.08f, InGlove = 0.04f, InSkin = 0.02f;

    /// <summary>A mesh box spans both hands, so it cannot give where a glove starts; its top can, as the arms slope
    /// down to the hands (fitted on 119 glove meshes, at most 4 cm out).</summary>
    public static float GloveStart(float gloveTop) => 2.144f - 1.322f * gloveTop;

    public static Fix Judge(Worn w)
    {
        var fix = new Fix();
        if (w.Hem == null && !w.BodySkin) return fix; // something other than body armor replaces the body: not ours to judge

        float sleeve = w.Sleeve;
        if (w.SlimSleeve is { } slim)
        {
            // the full sleeve lies over a glove that already hides the cord, and the glove shows through it
            if (w.SlimNarrows is { } narrows && (w.GloveStart ?? float.MaxValue) > narrows + CordShows) fix.FullSleeve = true;
            else sleeve = slim;
        }

        // The lining is joined to the body armor, so without one the game's own hands or feet must do. With gloves or
        // boots on they are the last resort: fingers came through a mitten.
        if (ArmGap(w, sleeve))
        {
            float start = Start(w);
            fix.ShowHands = !w.HandSkin && (w.Hem == null || w.GloveStart == null || start > ArmCuts[ArmCuts.Length - 1]);
            if (fix.ShowHands) start = HandSkinStart;
            if (w.Hem != null && !w.BodySkin) fix.ArmLining = Cover(ArmCuts, sleeve - InSleeve, start + InGlove, start == HandSkinStart);
            else if (!fix.ShowHands) fix.ArmLining = Cover(ArmCuts, Math.Max(sleeve, BodySkinReach) - InSkin, start + InGlove);
        }

        if (LegGap(w))
        {
            float top = Math.Max(w.BootTop, w.LegSkin ? FeetSkinTop : 0f);
            fix.ShowLegs = !w.LegSkin && (w.Hem == null || top <= 0f);
            if (fix.ShowLegs) top = FeetSkinTop;
            if (w.Hem is { } hem && !w.BodySkin) { if (top < hem) fix.LegLining = Cover(LegCuts, top - InBoot, hem + InHem, top == FeetSkinTop); }
            else if (!fix.ShowLegs) fix.LegLining = Cover(LegCuts, top - InBoot, BodySkinHem + InSkin);
        }
        return fix;
    }

    /// <summary>The outer end of every span that is worn over skin: the shin skin and the wrist skin always end in the same place.</summary>
    public static readonly int SkinLegFrom = Cover(LegCuts, FeetSkinTop - InBoot, 1f).From, SkinArmTo = Cover(ArmCuts, 0f, HandSkinStart + InGlove).To;

    /// <summary>The shortest span that holds both ends, as far as the cuts reach.</summary>
    private static Span Cover(float[] cuts, float from, float to, bool overSkin = false)
    {
        int a = cuts.Length - 2, b = 1;
        while (a > 0 && cuts[a] > from) a--;
        while (b < cuts.Length - 1 && cuts[b] < to) b++;
        return new Span { From = Math.Min(a, b - 1), To = b, OverSkin = overSkin };
    }

    private static float Start(Worn w) => Math.Min(w.GloveStart ?? float.MaxValue, w.HandSkin ? HandSkinStart : float.MaxValue);

    private static bool ArmGap(Worn w, float sleeve)
    {
        if (sleeve >= OwnHandsReach) return false;
        return Start(w) > (w.BodySkin ? Math.Max(sleeve, BodySkinReach) : sleeve) - ArmOverlap;
    }

    private static bool LegGap(Worn w)
    {
        if (w.BodySkin && w.LegSkin) return false;
        float hem = w.Hem ?? float.MaxValue;
        if (hem <= OwnFeetHem) return false;
        if (w.BodySkin) hem = Math.Min(hem, BodySkinHem);
        return Math.Max(w.BootTop, w.LegSkin ? FeetSkinTop : 0f) - hem < LegOverlap;
    }
}
