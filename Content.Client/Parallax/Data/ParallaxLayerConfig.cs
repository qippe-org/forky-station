using System.Collections.Generic;
using System.Numerics;

namespace Content.Client.Parallax.Data;

/// <summary>
/// The configuration for a parallax layer.
/// </summary>
[DataDefinition]
public sealed partial class ParallaxLayerConfig
{
    /// <summary>
    /// The texture source for this layer.
    /// </summary>
    [DataField("texture", required: true)]
    public IParallaxTextureSource Texture { get; set; } = default!;

    /// <summary>
    /// A scaling factor for the texture.
    /// In the interest of simplifying maths, this is rounded down to integer for ParallaxControl, so be careful.
    /// </summary>
    [DataField("scale")]
    public Vector2 Scale { get; set; } = Vector2.One;

    /// <summary>
    /// If true, this layer is tiled as the camera scrolls around.
    /// If false, this layer only shows up around it's home position.
    /// </summary>
    [DataField("tiled")]
    public bool Tiled { get; set; } = true;

    /// <summary>
    /// A position relative to the centre of a ParallaxControl that this parallax should be drawn at, in pixels.
    /// Used for menus.
    /// Note that this is ignored if the parallax layer is tiled - in that event a random pixel offset is used and slowness is applied.
    /// </summary>
    [DataField("controlHomePosition")]
    public Vector2 ControlHomePosition { get; set; }

    /// <summary>
    /// The "relative to ParallaxAnchor" starting world position for this layer.
    /// Essentially, an unclamped lerp occurs between here and the eye position, with Slowness as the factor.
    /// Used for in-game.
    /// </summary>
    [DataField("worldHomePosition")]
    public Vector2 WorldHomePosition { get; set; }

    /// <summary>
    /// An adjustment performed to the world position of this layer after parallax shifting.
    /// Used for in-game.
    /// Useful for moving around Slowness = 1.0 objects (which can't otherwise be moved from screen centre).
    /// </summary>
    [DataField("worldAdjustPosition")]
    public Vector2 WorldAdjustPosition { get; set; }

    /// <summary>
    /// Multiplier of parallax shift.
    /// A slowness of 0.0f anchors this layer to the world.
    /// A slowness of 1.0f anchors this layer to the camera.
    /// </summary>
    [DataField("slowness")]
    public float Slowness { get; set; } = 0.5f;

    /// <summary>
    /// Should the parallax scroll at a specific rate per second.
    /// </summary>
    [DataField("scrolling")] public Vector2 Scrolling = Vector2.Zero;

    [DataField("shader")] public string? Shader = "unshaded";

    /// <summary>
    /// Extra sampler2D uniforms for <see cref="Shader"/>, mapping uniform name to texture source.
    /// </summary>
    /// <remarks>
    /// Layers whose shader needs input textures (noise maps, gradients, ...) bind them here.
    /// A layer with any samplers gets its own shader instance, so binding is free per-layer.
    /// </remarks>
    [DataField("samplers")]
    public Dictionary<string, IParallaxTextureSource> Samplers { get; set; } = new();

    /// <summary>
    /// Scalar/vector uniform overrides for <see cref="Shader"/>, mapping uniform name to a value.
    /// </summary>
    /// <remarks>
    /// Accepts the same formats as <see cref="ShaderPrototype"/>: floats, ints, bools, colours and vectors.
    /// </remarks>
    [DataField("shaderParams")]
    public Dictionary<string, string>? ShaderParams { get; set; }

    /// <summary>
    /// If true, this layer is drawn once across the whole viewport with UVs spanning 0-1
    /// rather than being tiled.
    /// </summary>
    /// <remarks>
    /// Intended for full-screen procedural shaders. Use <see cref="UVOffsetUniform"/> to keep the
    /// parallax shift, since the quad itself never moves.
    /// </remarks>
    [DataField("fullscreen")]
    public bool Fullscreen { get; set; }

    /// <summary>
    /// Uniform that receives the layer's parallax shift, in UV units.
    /// </summary>
    /// <remarks>
    /// Only used when <see cref="Fullscreen"/> is set. Set to null to disable.
    /// </remarks>
    [DataField("uvOffsetUniform")]
    public string? UVOffsetUniform { get; set; } = "uv_offset";

    /// <summary>
    /// Uniform that receives the viewport's rotation, in radians.
    /// </summary>
    /// <remarks>
    /// Only used when <see cref="Fullscreen"/> is set. Set to null to disable.
    /// A fullscreen layer's quad is drawn in world space, so its texture-driven detail already rotates
    /// with the camera. Shaders that generate detail from <c>SCREEN_UV</c>/<c>FRAGCOORD</c> need this
    /// to rotate that detail the same way, otherwise it stays pinned to the screen.
    /// </remarks>
    [DataField("rotationUniform")]
    public string? RotationUniform { get; set; } = "rotation";
}

