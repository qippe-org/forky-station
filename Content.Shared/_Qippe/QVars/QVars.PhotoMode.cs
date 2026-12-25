using Robust.Shared.Configuration;

namespace Content.Shared._Qippe.QVars;

public sealed partial class QVars
{
    /// <summary>
    ///     Whether photo mode is currently active. Toggled in game with F4.
    /// </summary>
    /// <remarks>
    ///     Runtime only: these CVars deliberately have no <see cref="CVar.ARCHIVE"/> flag, so they are never
    ///     written to the user's config file, even when the options tab is saved.
    /// </remarks>
    public static readonly CVarDef<bool> PhotoModeEnabled =
        CVarDef.Create("photo_mode.enabled", false, CVar.CLIENTONLY);

    /// <summary>
    ///     Currently selected preset, stored as the numeric value of the photo mode preset enum.
    /// </summary>
    public static readonly CVarDef<int> PhotoModePreset =
        CVarDef.Create("photo_mode.preset", 0, CVar.CLIENTONLY);

    /// <summary>
    ///     Multiplier applied to the intensity uniform of the selected preset.
    /// </summary>
    public static readonly CVarDef<float> PhotoModePresetIntensity =
        CVarDef.Create("photo_mode.preset_intensity", 1f, CVar.CLIENTONLY);

    /// <summary>
    ///     Magnification factor applied per mouse wheel notch while photo mode is active.
    /// </summary>
    public static readonly CVarDef<float> PhotoModeZoomStep =
        CVarDef.Create("photo_mode.zoom_step", 1.25f, CVar.CLIENTONLY);
}
