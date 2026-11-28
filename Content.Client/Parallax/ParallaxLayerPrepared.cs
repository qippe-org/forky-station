using System;
using Robust.Client.Graphics;
using Content.Client.Parallax.Data;
using Robust.Shared.Graphics;

namespace Content.Client.Parallax;

/// <summary>
/// A 'prepared' (i.e. texture loaded and ready to use) parallax layer.
/// </summary>
public struct ParallaxLayerPrepared
{
    /// <summary>
    /// The loaded texture for this layer.
    /// </summary>
    public Texture Texture { get; set; }

    /// <summary>
    /// The configuration for this layer.
    /// </summary>
    public ParallaxLayerConfig Config { get; set; }

    /// <summary>
    /// A mutable shader instance owned by this layer, with its samplers and parameters already bound.
    /// </summary>
    /// <remarks>
    /// Null when the layer only needs the shared, immutable shader instance from the prototype.
    /// This instance is owned by the parallax manager and must not be disposed by draw code.
    /// </remarks>
    public ShaderInstance? Shader { get; set; }

    /// <summary>
    /// The loaded textures for <see cref="Content.Client.Parallax.Data.ParallaxLayerConfig.Samplers"/>,
    /// keyed by uniform name.
    /// </summary>
    /// <remarks>
    /// Kept so they can be unloaded alongside the layer.
    /// </remarks>
    public Dictionary<string, Texture> Samplers { get; set; }
}

