using Robust.Shared.Configuration;

namespace Content.Shared._Qippe.QVars;

public sealed partial class QVars
{
    /// <summary>
    /// When false, the world is no longer blurred behind open windows.
    /// </summary>
    public static readonly CVarDef<bool> UiBackdropBlurEnabled =
        CVarDef.Create("ui.backdrop_blur_enabled", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Strength of the backdrop blur, as a multiplier on the shader's base sample radius.
    /// </summary>
    public static readonly CVarDef<float> UiBackdropBlurStrength =
        CVarDef.Create("ui.backdrop_blur_strength", 0.10f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// How much of the original world is blended back over the blur.
    /// 0 leaves a fully blurred backdrop, 1 leaves the world untouched.
    /// </summary>
    public static readonly CVarDef<float> UiBackdropTint =
        CVarDef.Create("ui.backdrop_tint", 0f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// How see-through window backgrounds are. Higher values let more of the backdrop blur show
    /// through; 0 restores the opaque upstream panels.
    /// </summary>
    /// <remarks>
    /// Expressed as transparency rather than opacity on purpose. The first version of this shipped an
    /// opacity CVar, and because the obvious instinct when you want a stronger effect is to raise the
    /// slider, players would drag it to 100%, get fully opaque panels, and conclude the effect was
    /// broken. Raising this now correctly means "show me more backdrop".
    /// </remarks>
    public static readonly CVarDef<float> UiBackdropPanelTransparency =
        CVarDef.Create("ui.backdrop_panel_transparency", 0.25f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Seconds the blur takes to accumulate after a window opens.
    /// </summary>
    public static readonly CVarDef<float> UiBackdropFadeIn =
        CVarDef.Create("ui.backdrop_fade_in", 0.25f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Seconds the blur takes to deaccumulate after the last window closes.
    /// </summary>
    public static readonly CVarDef<float> UiBackdropFadeOut =
        CVarDef.Create("ui.backdrop_fade_out", 0.35f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
