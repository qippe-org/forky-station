using System.Collections.Generic;
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Qippe.PhotoMode;

/// <summary>
///     The photo mode presets available to the player.
/// </summary>
/// <remarks>
///     The numeric values are persisted in <see cref="Content.Shared._Qippe.QVars.QVars.PhotoModePreset"/>,
///     so do not reorder or renumber existing members.
/// </remarks>
public enum PhotoPreset : byte
{
    None = 0,
    Vhs = 1,
    Lofi = 2,
    Bodycam = 3,
    DamagedBodycam = 4,
    Vaporwave = 5,
    CheapDigicam = 6,
    DisposableFilm = 7,
}

/// <summary>
///     A single screen shader that makes up part of a photo mode preset.
/// </summary>
/// <param name="Shader">The shader prototype to run fullscreen.</param>
/// <param name="ZIndex">
///     Draw order. Overlays with the same ZIndex are drawn in an unspecified order,
///     so every effect in a preset must use a unique value.
/// </param>
/// <param name="Params">Uniforms handed to the shader. An <c>intensity</c> entry is scaled by the preset intensity CVar.</param>
/// <param name="VectorParams">Vector uniforms handed to the shader.</param>
/// <param name="UsesNoiseTextures">
///     Whether the shader samples the generated <c>lineNoiseTexture</c> / <c>randomTexture</c> lookups.
/// </param>
public readonly record struct PhotoEffect(
    ProtoId<ShaderPrototype> Shader,
    int ZIndex,
    IReadOnlyDictionary<string, float>? Params = null,
    IReadOnlyDictionary<string, Vector2>? VectorParams = null,
    bool UsesNoiseTextures = false);

/// <summary>
///     Static definitions of every photo mode preset.
/// </summary>
public static class PhotoPresets
{
    /// <summary>
    ///     Base ZIndex for preset effects. Kept well above regular gameplay overlays so photos render predictably.
    /// </summary>
    public const int BaseZIndex = 100;

    /// <summary>
    ///     Localisation key for the given preset's display name.
    /// </summary>
    public static string NameKey(PhotoPreset preset)
    {
        return $"photo-preset-{CaseConversion.PascalToKebab(preset.ToString())}";
    }

    /// <summary>
    ///     Returns the preset that comes <paramref name="direction"/> steps after <paramref name="current"/>
    ///     in <see cref="Order"/>, wrapping around in both directions. Unknown values are treated as
    ///     <see cref="PhotoPreset.None"/>.
    /// </summary>
    public static PhotoPreset Cycle(PhotoPreset current, int direction)
    {
        var order = Order;
        var index = System.Array.IndexOf(order, current);
        if (index < 0)
            index = 0;

        var next = index + (direction >= 0 ? 1 : -1);
        if (next >= order.Length)
            next = 0;
        else if (next < 0)
            next = order.Length - 1;

        return order[next];
    }

    /// <summary>
    ///     Every preset, in cycle order.
    /// </summary>
    public static readonly PhotoPreset[] Order =
    {
        PhotoPreset.None,
        PhotoPreset.Vhs,
        PhotoPreset.Lofi,
        PhotoPreset.Bodycam,
        PhotoPreset.DamagedBodycam,
        PhotoPreset.Vaporwave,
        PhotoPreset.CheapDigicam,
        PhotoPreset.DisposableFilm,
    };

    public static readonly IReadOnlyDictionary<PhotoPreset, IReadOnlyList<PhotoEffect>> All =
        new Dictionary<PhotoPreset, IReadOnlyList<PhotoEffect>>
        {
            [PhotoPreset.None] = System.Array.Empty<PhotoEffect>(),

            [PhotoPreset.Vhs] = new[]
            {
                new PhotoEffect("PhotoVhs", BaseZIndex, VectorParams: new Dictionary<string, Vector2>
                {
                    // The overlay fills the whole screen, so there is no unreached edge to fade out.
                    ["uEdgeFade"] = Vector2.Zero,
                }),
            },

            [PhotoPreset.Lofi] = new[]
            {
                new PhotoEffect("PhotoLofi", BaseZIndex, new Dictionary<string, float>
                {
                    ["uSignalScale"] = 1f,
                }, UsesNoiseTextures: true),
            },

            [PhotoPreset.Bodycam] = new[]
            {
                new PhotoEffect("PhotoBodycam", BaseZIndex),
            },

            [PhotoPreset.DamagedBodycam] = new[]
            {
                new PhotoEffect("PhotoBodycamDamaged", BaseZIndex),
            },

            [PhotoPreset.Vaporwave] = new[]
            {
                new PhotoEffect("PhotoVaporwave", BaseZIndex, new Dictionary<string, float>
                {
                    // Lo-fi ghost drift and bloom sample the generated noise textures.
                    ["uSignalScale"] = 1f,
                }, UsesNoiseTextures: true),
            },

            [PhotoPreset.CheapDigicam] = new[]
            {
                new PhotoEffect("PhotoCheapDigicam", BaseZIndex),
            },

            [PhotoPreset.DisposableFilm] = new[]
            {
                new PhotoEffect("PhotoDisposableFilm", BaseZIndex),
            },
        };
}
