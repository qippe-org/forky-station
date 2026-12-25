using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Shared.Movement.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client._Qippe.PhotoMode;

/// <summary>
///     Fullscreen overlay that runs a single photo preset shader over the screen texture.
/// </summary>
/// <remarks>
///     <para>
///         Uses <see cref="OverlaySpace.WorldSpace"/> so the effect is baked into the viewport render target,
///         which means it also shows up in no-UI screenshots taken via the screenshot hook.
///     </para>
///     <para>
///         <see cref="IOverlayManager"/> keys overlays by their concrete type, so every effect in a preset
///         needs its own subclass (see <see cref="PhotoSlot1"/> and friends). Instantiating this type twice
///         would result in only the first instance being drawn.
///     </para>
/// </remarks>
public abstract partial class PhotoPresetOverlay : Overlay
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    /// <summary>
    ///     Side length of the generated lofi lookup textures.
    /// </summary>
    private const int NoiseTextureSize = 256;

    /// <summary>
    ///     Phase advance in radians per second at normal walking speed, tuned so a full stride cycle
    ///     (left step + right step) takes about a second at <see cref="MovementSpeedModifierComponent.DefaultBaseWalkSpeed"/>.
    /// </summary>
    private const float WalkPhaseRate = 2.2f;

    /// <summary>
    ///     How quickly the walk amount follows the player's speed. Higher = snappier start/stop.
    /// </summary>
    private const float WalkAmountSmoothing = 10f;

    private readonly ProtoId<ShaderPrototype> _shaderId;
    private readonly Dictionary<string, float> _params;
    private readonly Dictionary<string, Vector2> _vectorParams;
    private readonly bool _usesNoiseTextures;
    private float _intensity;

    private ShaderInstance? _shader;
    private ISawmill? _sawmill;
    private bool _resolveFailed;

    private OwnedTexture? _lineNoiseTexture;
    private OwnedTexture? _randomTexture;

    private float _walkPhase;
    private float _walkAmount;

    /// <summary>
    ///     Multiplier applied to the preset. Changing this does not rebuild the shader.
    /// </summary>
    /// <remarks>
    ///     The converted shaders have no <c>intensity</c> uniform, so the multiplier is applied as the
    ///     quad's alpha modulation: Robust blends the shader output over the screen texture, and the
    ///     shader multiplies its colour by that modulation. 0 leaves the screen untouched, 1 is full strength.
    /// </remarks>
    public float Intensity
    {
        get => _intensity;
        set => _intensity = value;
    }

    /// <param name="effect">Preset effect describing the shader prototype, draw order and uniforms.</param>
    /// <param name="intensity">Current preset intensity.</param>
    protected PhotoPresetOverlay(PhotoEffect effect, float intensity)
    {
        IoCManager.InjectDependencies(this);

        ZIndex = effect.ZIndex;
        _shaderId = effect.Shader;
        _params = effect.Params == null
            ? new Dictionary<string, float>()
            : new Dictionary<string, float>(effect.Params);
        _vectorParams = effect.VectorParams == null
            ? new Dictionary<string, Vector2>()
            : new Dictionary<string, Vector2>(effect.VectorParams);
        _usesNoiseTextures = effect.UsesNoiseTextures;
        _intensity = intensity;
    }

    /// <summary>
    ///     Creates the shader instance on demand rather than in the constructor.
    /// </summary>
    /// <remarks>
    ///     Overlays are created from a CVar callback during <c>EntryPoint.Init</c>, which runs before prototypes
    ///     are loaded, so <see cref="IPrototypeManager.Index{T}"/> would throw there. Drawing cannot happen until
    ///     the game is running, at which point the shader prototype is guaranteed to exist.
    /// </remarks>
    private ShaderInstance? ResolveShader()
    {
        if (_shader != null)
            return _shader;

        if (_resolveFailed)
            return null;

        try
        {
            _shader = _prototypeManager.Index(_shaderId).InstanceUnique();
            return _shader;
        }
        catch (Exception e)
        {
            _resolveFailed = true;
            _sawmill ??= _logManager.GetSawmill("photo_mode");
            _sawmill.Error($"Could not create a shader instance for {_shaderId}, photo preset effect disabled: {e}");
            return null;
        }
    }

    /// <summary>
    ///     Advances the bodycam walking motion from the local player's velocity.
    /// </summary>
    protected override void FrameUpdate(FrameEventArgs args)
    {
        var dt = MathF.Min(args.DeltaSeconds, 0.1f);
        var targetAmount = 0f;
        var speed = 0f;

        if (_playerManager.LocalEntity is { Valid: true } player
            && _entityManager.TryGetComponent<PhysicsComponent>(player, out var physics))
        {
            speed = physics.LinearVelocity.Length();

            var walkSpeed = MovementSpeedModifierComponent.DefaultBaseWalkSpeed;
            if (_entityManager.TryGetComponent<MovementSpeedModifierComponent>(player, out var movement)
                && movement.BaseWalkSpeed > 0.01f)
            {
                walkSpeed = movement.BaseWalkSpeed;
            }

            targetAmount = MathHelper.Clamp(speed / walkSpeed, 0f, 1f);
        }

        // Only advance the phase while actually moving, so stopping freezes the bob instead of drifting.
        _walkPhase += speed * WalkPhaseRate * dt;

        // Exponential smoothing so the bob eases in/out instead of snapping on when a step starts.
        var blend = 1f - MathF.Exp(-dt * WalkAmountSmoothing);
        _walkAmount = MathHelper.Lerp(_walkAmount, targetAmount, blend);
    }

    private void EnsureNoiseTextures()
    {
        if (_lineNoiseTexture != null && _randomTexture != null)
            return;

        var loadParams = new TextureLoadParameters
        {
            SampleParameters = new TextureSampleParameters
            {
                Filter = true,
                WrapMode = TextureWrapMode.Repeat,
            },
            // Raw data lookups, not colour: must not go through sRGB decoding.
            Srgb = false,
            Preload = true,
        };

        var rng = new Random(0x104F1);

        if (_lineNoiseTexture == null)
        {
            // One random value per row, repeated across the row: the shader subtracts a sample from a
            // fixed row to get horizontal line/scanline noise.
            var image = new Image<Rgba32>(Configuration.Default, NoiseTextureSize, NoiseTextureSize, new Rgba32(0, 0, 0, 255));
            for (var y = 0; y < NoiseTextureSize; y++)
            {
                var v = (byte) rng.Next(256);
                var pixel = new Rgba32(v, v, v, 255);
                for (var x = 0; x < NoiseTextureSize; x++)
                {
                    image[x, y] = pixel;
                }
            }

            _lineNoiseTexture = _clyde.LoadTextureFromImage(image, "photo_lofi_line_noise", loadParams);
        }

        if (_randomTexture == null)
        {
            // White noise: the shader indexes it as a random source for drift, dropouts and speckle.
            var image = new Image<Rgba32>(Configuration.Default, NoiseTextureSize, NoiseTextureSize, new Rgba32(0, 0, 0, 255));
            for (var y = 0; y < NoiseTextureSize; y++)
            {
                for (var x = 0; x < NoiseTextureSize; x++)
                {
                    var v = (byte) rng.Next(256);
                    image[x, y] = new Rgba32(v, v, v, 255);
                }
            }

            _randomTexture = _clyde.LoadTextureFromImage(image, "photo_lofi_random", loadParams);
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture is null)
            return;

        var shader = ResolveShader();
        if (shader is null)
            return;

        var handle = args.WorldHandle;

        shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        foreach (var (name, value) in _params)
        {
            shader.SetParameter(name, name == "intensity" ? value * _intensity : value);
        }

        foreach (var (name, value) in _vectorParams)
        {
            shader.SetParameter(name, value);
        }

        // Bodycam shaders use these for the walking bob; setting them on the others is a no-op
        // because the GL program simply has no such uniform.
        shader.SetParameter("uWalkPhase", _walkPhase);
        shader.SetParameter("uWalkAmount", _walkAmount);

        if (_usesNoiseTextures)
        {
            EnsureNoiseTextures();
            shader.SetParameter("lineNoiseTexture", _lineNoiseTexture!);
            shader.SetParameter("randomTexture", _randomTexture!);
        }

        handle.UseShader(shader);
        // The default blend is alpha blending, so the modulation alpha cross-fades the effect over the screen.
        handle.DrawRect(args.WorldBounds, Color.White.WithAlpha(MathHelper.Clamp(_intensity, 0f, 1f)));
        handle.UseShader(null);
    }

    protected override void DisposeBehavior()
    {
        _shader?.Dispose();
        _lineNoiseTexture?.Dispose();
        _randomTexture?.Dispose();
        _lineNoiseTexture = null;
        _randomTexture = null;
        base.DisposeBehavior();
    }
}

// One subclass per stacking slot. The engine keys overlays by concrete type, so these exist purely to give
// each slot a distinct type. Do not collapse them.
public sealed partial class PhotoSlot1 : PhotoPresetOverlay
{
    public PhotoSlot1(PhotoEffect effect, float intensity)
        : base(effect, intensity) { }
}

public sealed partial class PhotoSlot2 : PhotoPresetOverlay
{
    public PhotoSlot2(PhotoEffect effect, float intensity)
        : base(effect, intensity) { }
}

public sealed partial class PhotoSlot3 : PhotoPresetOverlay
{
    public PhotoSlot3(PhotoEffect effect, float intensity)
        : base(effect, intensity) { }
}

public sealed partial class PhotoSlot4 : PhotoPresetOverlay
{
    public PhotoSlot4(PhotoEffect effect, float intensity)
        : base(effect, intensity) { }
}

/// <summary>
///     Maximum number of shaders that can be stacked within a single preset.
/// </summary>
public static class PhotoOverlaySlots
{
    public const int Max = 4;

    private static readonly Func<PhotoEffect, float, PhotoPresetOverlay>[] Factories =
    {
        (effect, i) => new PhotoSlot1(effect, i),
        (effect, i) => new PhotoSlot2(effect, i),
        (effect, i) => new PhotoSlot3(effect, i),
        (effect, i) => new PhotoSlot4(effect, i),
    };

    /// <summary>
    ///     Creates the overlay for the given slot index. Slot indices must be unique within a preset.
    /// </summary>
    public static PhotoPresetOverlay Create(int slot, PhotoEffect effect, float intensity)
    {
        return Factories[slot](effect, intensity);
    }
}
