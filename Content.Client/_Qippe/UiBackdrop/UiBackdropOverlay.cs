using Content.Shared._Qippe.QVars;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Qippe.UiBackdrop;

/// <summary>
/// Blurs the world behind open windows, giving UI a frosted-glass backdrop.
/// </summary>
/// <remarks>
/// <para>
/// This is a <see cref="OverlaySpace.ScreenSpace"/> overlay on purpose. Screen-space overlays are drawn
/// from inside <c>ViewportContainer.Draw</c>, which runs after the world has been composited onto the
/// screen but before any window in the UI tree paints. That ordering means
/// <see cref="Overlay.ScreenTexture"/> holds the world, and anything drawn here ends up underneath every
/// window. A world-space overlay would be covered by the world itself; there is no overlay space that
/// draws after the UI.
/// </para>
/// <para>
/// Only the world is blurred. Blurring UI behind other UI would need a capture taken after each control
/// draws, which the overlay pipeline does not offer.
/// </para>
/// <para>
/// The effect accumulates rather than snapping on: opening a window ramps <see cref="_amount"/> up to 1
/// and closing the last one ramps it back down, with independent durations. The ramp is driven from
/// <see cref="FrameUpdate"/> because <see cref="BeforeDraw"/> is called once per viewport, so animating
/// there would run the fade at a viewport-dependent speed.
/// </para>
/// </remarks>
public sealed partial class UiBackdropOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> ShaderProto = "UiBackdropBlur";

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    /// <summary>
    /// Drawing here needs the world texture, which is exactly what <see cref="Overlay.ScreenTexture"/>
    /// provides in this space.
    /// </summary>
    public override bool RequestScreenTexture => true;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    private readonly ShaderInstance _shader;

    private bool _enabled;
    private float _strength;
    private float _tint;
    private float _fadeIn;
    private float _fadeOut;

    /// <summary>
    /// How far the blur has accumulated, 0 (none) to 1 (full). Drives the mix in the shader.
    /// </summary>
    private float _amount;

    public UiBackdropOverlay()
    {
        IoCManager.InjectDependencies(this);

        _enabled = _cfg.GetCVar(QVars.UiBackdropBlurEnabled);
        _strength = _cfg.GetCVar(QVars.UiBackdropBlurStrength);
        _tint = _cfg.GetCVar(QVars.UiBackdropTint);
        _fadeIn = _cfg.GetCVar(QVars.UiBackdropFadeIn);
        _fadeOut = _cfg.GetCVar(QVars.UiBackdropFadeOut);

        _cfg.OnValueChanged(QVars.UiBackdropBlurEnabled, value => _enabled = value);
        _cfg.OnValueChanged(QVars.UiBackdropBlurStrength, value => _strength = value);
        _cfg.OnValueChanged(QVars.UiBackdropTint, value => _tint = value);
        _cfg.OnValueChanged(QVars.UiBackdropFadeIn, value => _fadeIn = value);
        _cfg.OnValueChanged(QVars.UiBackdropFadeOut, value => _fadeOut = value);

        _shader = _protoMan.Index(ShaderProto).InstanceUnique();
    }

    /// <summary>
    /// Ramps the blur in while a window is open and out once the last one closes.
    /// </summary>
    protected override void FrameUpdate(FrameEventArgs args)
    {
        var open = _enabled && HasVisibleWindow();

        // Clamped so a long hitch (asset load, alt-tab) does not jump the ramp straight to its target
        // and skip the transition.
        var delta = MathF.Min(args.DeltaSeconds, 0.1f);

        // The ramp always resumes from the current amount rather than restarting, so opening a second
        // window mid-fade does not visibly reset the effect.
        if (open)
        {
            _amount = _fadeIn <= 0f
                ? 1f
                : MathF.Min(1f, _amount + delta / _fadeIn);
        }
        else
        {
            _amount = _fadeOut <= 0f
                ? 0f
                : MathF.Max(0f, _amount - delta / _fadeOut);
        }
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _enabled && _amount > 0f;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture is null)
            return;

        var bounds = args.ViewportBounds;

        _shader.SetParameter("strength", _strength);
        _shader.SetParameter("tint", _tint);
        _shader.SetParameter("amount", _amount);
        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        var handle = args.ScreenHandle;

        handle.UseShader(_shader);
        handle.DrawRect(UIBox2.FromDimensions(bounds.Left, bounds.Top, bounds.Width, bounds.Height), Color.White);
        handle.UseShader(null);
    }

    /// <summary>
    /// Whether any window is currently on screen.
    /// </summary>
    private bool HasVisibleWindow()
    {
        foreach (var control in _ui.WindowRoot.Children)
        {
            if (control.VisibleInTree)
                return true;
        }

        return false;
    }
}
