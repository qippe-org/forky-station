using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Content.Client.Parallax.Data;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Configuration;

namespace Content.Client.Parallax.Managers;

public sealed partial class ParallaxManager : IParallaxManager
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IDependencyCollection _deps = null!;

    private ISawmill _sawmill = Logger.GetSawmill("parallax");

    public Vector2 ParallaxAnchor { get; set; }

    private readonly Dictionary<string, ParallaxLayerPrepared[]> _parallaxesLQ = new();
    private readonly Dictionary<string, ParallaxLayerPrepared[]> _parallaxesHQ = new();

    private readonly Dictionary<string, CancellationTokenSource> _loadingParallaxes = new();

    public bool IsLoaded(string name) => _parallaxesLQ.ContainsKey(name);

    public ParallaxLayerPrepared[] GetParallaxLayers(string name)
    {
        if (_configurationManager.GetCVar(CCVars.ParallaxLowQuality))
        {
            return !_parallaxesLQ.TryGetValue(name, out var lq) ? Array.Empty<ParallaxLayerPrepared>() : lq;
        }

        return !_parallaxesHQ.TryGetValue(name, out var hq) ? Array.Empty<ParallaxLayerPrepared>() : hq;
    }

    public void UnloadParallax(string name)
    {
        if (_loadingParallaxes.TryGetValue(name, out var loading))
        {
            _sawmill.Debug($"Cancelling loading parallax {name}");
            loading.Cancel();
            _loadingParallaxes.Remove(name, out _);
            return;
        }

        _sawmill.Debug($"Unloading parallax {name}");

        if (_parallaxesLQ.Remove(name, out var layers))
        {
            foreach (var layer in layers)
            {
                UnloadLayer(layer);
            }
        }

        if (_parallaxesHQ.Remove(name, out layers))
        {
            foreach (var layer in layers)
            {
                UnloadLayer(layer);
            }
        }
    }

    public async void LoadDefaultParallax()
    {
        _sawmill.Level = LogLevel.Info;
        await LoadParallaxByName("Default");
    }

    public async Task LoadParallaxByName(string name)
    {
        if (_parallaxesLQ.ContainsKey(name) || _loadingParallaxes.ContainsKey(name)) return;

        // Cancel any existing load and setup the new cancellation token
        var token = new CancellationTokenSource();
        _loadingParallaxes[name] = token;
        var cancel = token.Token;

        // Begin (for real)
        _sawmill.Debug($"Loading parallax {name}");

        // Keep a list of layers we did successfully load, in case we have to cancel the load.
        var loadedLayers = new List<ParallaxLayerPrepared>();

        try
        {
            var parallaxPrototype = _prototypeManager.Index<ParallaxPrototype>(name);

            ParallaxLayerPrepared[][] layers;

            if (parallaxPrototype.LayersLQUseHQ)
            {
                layers = new ParallaxLayerPrepared[2][];
                layers[0] = layers[1] = await LoadParallaxLayers(parallaxPrototype.Layers, loadedLayers, cancel);
            }
            else
            {
                // Explicitly allocate params array to avoid sandbox violation since C# 14.
                var tasks = new[]
                {
                    LoadParallaxLayers(parallaxPrototype.Layers, loadedLayers, cancel),
                    LoadParallaxLayers(parallaxPrototype.LayersLQ, loadedLayers, cancel),
                };
                layers = await Task.WhenAll(tasks);
            }

            cancel.ThrowIfCancellationRequested();

            _loadingParallaxes.Remove(name);

            _parallaxesLQ[name] = layers[1];
            _parallaxesHQ[name] = layers[0];

            _sawmill.Verbose($"Loading parallax {name} completed");
        }
        catch (OperationCanceledException)
        {
            _sawmill.Verbose($"Loading parallax {name} cancelled");

            foreach (var loadedLayer in loadedLayers)
            {
                UnloadLayer(loadedLayer);
            }
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to loaded parallax {name}: {ex}");
        }
    }

    private async Task<ParallaxLayerPrepared[]> LoadParallaxLayers(
        List<ParallaxLayerConfig> layersIn,
        List<ParallaxLayerPrepared> loadedLayers,
        CancellationToken cancel = default)
    {
        // Because this is async, make sure it doesn't change (prototype reloads could muck this up)
        // Since the tasks aren't awaited until the end, this should be fine
        var tasks = new Task<ParallaxLayerPrepared>[layersIn.Count];
        for (var i = 0; i < layersIn.Count; i++)
        {
            tasks[i] = LoadParallaxLayer(layersIn[i], loadedLayers, cancel);
        }
        return await Task.WhenAll(tasks);
    }

    private async Task<ParallaxLayerPrepared> LoadParallaxLayer(
        ParallaxLayerConfig config,
        List<ParallaxLayerPrepared> loadedLayers,
        CancellationToken cancel = default)
    {
        var prepared = new ParallaxLayerPrepared()
        {
            Texture = await config.Texture.GenerateTexture(cancel),
            Config = config
        };

        // Load any extra sampler textures this layer's shader needs.
        if (config.Samplers.Count > 0)
        {
            prepared.Samplers = new Dictionary<string, Texture>(config.Samplers.Count);
            foreach (var (name, source) in config.Samplers)
            {
                prepared.Samplers[name] = await source.GenerateTexture(cancel);
            }
        }

        // Layers that need per-instance parameters get their own mutable shader instance, cached here.
        if (!string.IsNullOrEmpty(config.Shader) && (config.Samplers.Count > 0 || config.ShaderParams != null))
        {
            prepared.Shader = CreateShaderInstance(config, prepared.Samplers);
        }

        loadedLayers.Add(prepared);

        return prepared;
    }

    /// <summary>
    /// Builds a mutable shader instance for a layer and binds its samplers and parameters.
    /// </summary>
    /// <remarks>
    /// Returns null if the shader is unknown, so a bad prototype can't take out the whole parallax.
    /// </remarks>
    private ShaderInstance? CreateShaderInstance(ParallaxLayerConfig config, Dictionary<string, Texture>? samplers)
    {
        if (!_prototypeManager.TryIndex<ShaderPrototype>(config.Shader!, out var prototype))
        {
            _sawmill.Error($"Parallax layer references unknown shader '{config.Shader}'");
            return null;
        }

        var instance = prototype.InstanceUnique();

        if (samplers != null)
        {
            foreach (var (name, texture) in samplers)
            {
                instance.SetParameter(name, texture);
            }
        }

        if (config.ShaderParams != null)
        {
            foreach (var (name, value) in config.ShaderParams)
            {
                if (!TryParseShaderParam(value, out var parsed))
                {
                    _sawmill.Error($"Could not parse '{value}' for shader param '{name}' on shader '{prototype.ID}'");
                    continue;
                }

                SetShaderParameter(instance, name, parsed);
            }
        }

        return instance;
    }

    /// <summary>
    /// Parses a <see cref="ParallaxLayerConfig.ShaderParams"/> entry into a value suitable for
    /// <see cref="ShaderInstance.SetParameter(string, float)"/> and its siblings.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The uniform's declared type can't be queried from content: Robust keeps <c>ParsedShader</c>
    /// internal to <c>Robust.Client</c>, and it isn't exposed to the <c>Content.*</c> assemblies. The
    /// type is therefore inferred from the shape of the value.
    /// </para>
    /// <para>
    /// Scalars are parsed as <see cref="float"/> rather than <see cref="int"/> on purpose. Clyde
    /// dispatches on the boxed CLR type, uploading an <see cref="int"/> with <c>glUniform1i</c>; that
    /// is an error against a GLSL <c>float</c> uniform and leaves it silently unset. Every scalar
    /// uniform in the parallax shaders is a float, so a float is both the safe and the intended choice.
    /// </para>
    /// <para>
    /// Parsing is culture-invariant so a locale using a comma decimal separator can't misread
    /// <c>0.55</c> as <c>55</c>.
    /// </para>
    /// </remarks>
    private static bool TryParseShaderParam(string raw, out object parsed)
    {
        parsed = default!;
        var value = raw.Trim();

        if (value.Length == 0)
            return false;

        // Colours, e.g. "#FF8800" or "#FF8800AA".
        if (value[0] == '#')
        {
            if (!Color.TryFromHex(value, out var color))
                return false;

            parsed = color;
            return true;
        }

        if (bool.TryParse(value, out var boolean))
        {
            parsed = boolean;
            return true;
        }

        // Vectors, e.g. "1.5, 1.5".
        if (value.Contains(','))
        {
            var parts = value.Split(',');
            var components = new float[parts.Length];

            for (var i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out components[i]))
                    return false;
            }

            switch (components.Length)
            {
                case 2:
                    parsed = new Vector2(components[0], components[1]);
                    return true;
                case 3:
                    parsed = new Vector3(components[0], components[1], components[2]);
                    return true;
                case 4:
                    parsed = new Vector4(components[0], components[1], components[2], components[3]);
                    return true;
                default:
                    return false;
            }
        }

        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var scalar))
        {
            parsed = scalar;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Applies a parsed uniform value, dispatching to the matching <see cref="ShaderInstance"/> overload.
    /// </summary>
    private static void SetShaderParameter(ShaderInstance instance, string name, object parsed)
    {
        switch (parsed)
        {
            case float f:
                instance.SetParameter(name, f);
                break;
            case int i:
                instance.SetParameter(name, i);
                break;
            case bool b:
                instance.SetParameter(name, b);
                break;
            case Vector2 v2:
                instance.SetParameter(name, v2);
                break;
            case Vector3 v3:
                instance.SetParameter(name, v3);
                break;
            case Vector4 v4:
                instance.SetParameter(name, v4);
                break;
            case Color color:
                instance.SetParameter(name, color);
                break;
            case Texture texture:
                instance.SetParameter(name, texture);
                break;
        }
    }

    /// <summary>
    /// Releases the resources this manager owns for a single layer.
    /// </summary>
    private void UnloadLayer(ParallaxLayerPrepared layer)
    {
        layer.Config.Texture.Unload(_deps);

        if (layer.Samplers == null)
            return;

        foreach (var (name, _) in layer.Samplers)
        {
            if (layer.Config.Samplers.TryGetValue(name, out var source))
                source.Unload(_deps);
        }
    }
}
