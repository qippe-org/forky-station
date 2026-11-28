using System.Numerics;
using Content.Client.Parallax.Data;

namespace Content.Client._Qippe.Parallax;

/// <summary>
/// Shared maths for positioning parallax layers, used by both the in-game overlay and the menu control.
/// </summary>
public static class ParallaxMaths
{
    /// <summary>
    /// How far this layer has been shifted by parallax, in world/pixel units.
    /// </summary>
    /// <remarks>
    /// The "home" position is the effective origin of a layer. Parallax shifting is relative to the home,
    /// and shifts away from the home and towards the viewer's position. The effects of this are such that a
    /// slowness of 1 anchors the layer to the viewer, while a slowness of 0 anchors the layer to the world.
    /// (For values 0.0 to 1.0 this is in effect a lerp, but it is deliberately unclamped.)
    /// </remarks>
    public static Vector2 GetShift(ParallaxLayerConfig config, Vector2 position, Vector2 parallaxAnchor, float realTime)
    {
        var home = config.WorldHomePosition + parallaxAnchor;
        var scrolled = config.Scrolling * realTime;

        return (position - home) * config.Slowness + scrolled;
    }

    /// <summary>
    /// The UV offset that reproduces this layer's parallax shift when the layer fills the whole viewport.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A normal layer is parallaxed by placing its quad at <see cref="GetShift"/>. A fullscreen layer can't do
    /// that without leaving gaps at the screen edges, so instead the quad stays put and the UVs are scrolled.
    /// Scrolling the UVs forwards moves the visible content backwards, hence the inversion below.
    /// </para>
    /// <para>
    /// Expands to <c>((position - home) * (1 - slowness) - scrolling * time) / viewportSize</c>, which reproduces
    /// the quad path exactly: a slowness of 1 leaves the content glued to the screen, a slowness of 0 leaves it
    /// glued to the world.
    /// </para>
    /// <para>
    /// <see cref="ParallaxLayerConfig.WorldAdjustPosition"/> is ignored, as a fullscreen layer has no placement.
    /// </para>
    /// </remarks>
    public static Vector2 GetUVOffset(ParallaxLayerConfig config, Vector2 position, Vector2 parallaxAnchor,
        float realTime, Vector2 viewportSize)
    {
        if (viewportSize.X <= 0f || viewportSize.Y <= 0f)
            return Vector2.Zero;

        var home = config.WorldHomePosition + parallaxAnchor;
        var shift = GetShift(config, position, parallaxAnchor, realTime);

        return (position - home - shift) / viewportSize;
    }
}
