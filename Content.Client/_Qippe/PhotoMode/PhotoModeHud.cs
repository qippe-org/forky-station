using System;
using System.Globalization;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared._Qippe.QVars;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Robust.Shared.Timing;

namespace Content.Client._Qippe.PhotoMode;

/// <summary>
///     Small non-interactive indicator shown while photo mode is enabled. Displays the active preset and the
///     current magnification, plus a line reminding the player of the photo mode controls.
/// </summary>
/// <remarks>
///     This is an ordinary HUD widget, so the engine's HideUI (Shift+F4) hides it together with the rest of the
///     interface while the fullscreen shader keeps rendering.
/// </remarks>
public sealed class PhotoModeHud : UIWidget
{
    private const float ScreenMargin = 10f;

    private readonly Label _statusLabel;
    private readonly Label _hintLabel;

    public PhotoModeHud()
    {
        Orientation = LayoutOrientation.Vertical;
        MouseFilter = MouseFilterMode.Ignore;
        HorizontalAlignment = HAlignment.Center;

        var panel = new PanelContainer
        {
            MouseFilter = MouseFilterMode.Ignore,
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = new Color(0.045f, 0.045f, 0.06f, 0.82f),
                BorderColor = new Color(1f, 1f, 1f, 0.14f),
                BorderThickness = new Thickness(1f),
                ContentMarginLeftOverride = 10f,
                ContentMarginRightOverride = 10f,
                ContentMarginTopOverride = 6f,
                ContentMarginBottomOverride = 6f,
            },
        };

        var content = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            MouseFilter = MouseFilterMode.Ignore,
            SeparationOverride = 2,
        };

        _statusLabel = new Label
        {
            Align = Label.AlignMode.Center,
            MouseFilter = MouseFilterMode.Ignore,
            FontColorOverride = Color.FromHex("#F2F2F6"),
        };
        _statusLabel.StyleClasses.Add(StyleClass.LabelHeading);

        _hintLabel = new Label
        {
            Align = Label.AlignMode.Center,
            MouseFilter = MouseFilterMode.Ignore,
            FontColorOverride = Color.FromHex("#B8B9C6"),
        };
        _hintLabel.StyleClasses.Add(StyleClass.LabelSubText);

        content.AddChild(_statusLabel);
        content.AddChild(_hintLabel);
        panel.AddChild(content);
        AddChild(panel);

        // Pin to the top centre. Zero horizontal margins plus GrowDirection.Both keep the widget centred as its
        // text changes width; the bottom margin is negative space, so GrowDirection.End makes it grow downwards.
        LayoutContainer.SetAnchorPreset(this, LayoutContainer.LayoutPreset.CenterTop);
        LayoutContainer.SetMarginLeft(this, 0f);
        LayoutContainer.SetMarginRight(this, 0f);
        LayoutContainer.SetMarginTop(this, ScreenMargin);
        LayoutContainer.SetMarginBottom(this, -ScreenMargin);
        LayoutContainer.SetGrowHorizontal(this, LayoutContainer.GrowDirection.Both);
        LayoutContainer.SetGrowVertical(this, LayoutContainer.GrowDirection.End);
    }

    /// <summary>
    ///     Updates the displayed texts, skipping the layout work when nothing changed.
    /// </summary>
    public void UpdateDisplay(string status, string hint)
    {
        if (_statusLabel.Text != status)
            _statusLabel.Text = status;

        if (_hintLabel.Text != hint)
            _hintLabel.Text = hint;
    }
}

/// <summary>
///     Attaches the photo mode HUD to the active gameplay screen and keeps it in sync with the photo mode CVars,
///     the local player's eye zoom and the current key bindings.
/// </summary>
public sealed partial class PhotoModeHudController : UIController
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private PhotoModePresetManager _presets = default!;
    [Dependency] private PhotoModeZoomManager _zoom = default!;

    private PhotoModeHud? _hud;
    private UIScreen? _screen;
    private string? _lastStatus;
    private string? _lastHint;

    public override void Initialize()
    {
        base.Initialize();

        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += OnScreenLoad;
        gameplayStateLoad.OnScreenUnload += OnScreenUnload;

        _cfg.OnValueChanged(QVars.PhotoModeEnabled, OnPhotoModeChanged);
        _cfg.OnValueChanged(QVars.PhotoModePreset, OnPresetChanged);
        _cfg.OnValueChanged(QVars.PhotoModePresetIntensity, OnIntensityChanged);

        _input.OnKeyBindingAdded += OnKeyBindingChanged;
        _input.OnKeyBindingRemoved += OnKeyBindingChanged;
        _input.OnInputModeChanged += OnInputModeChanged;
    }

    private void OnScreenLoad()
    {
        var screen = UIManager.ActiveScreen;
        if (screen == null)
            return;

        _screen = screen;
        _hud = screen.GetOrAddWidget<PhotoModeHud>();
        _lastStatus = null;
        _lastHint = null;
        UpdateHud();
    }

    private void OnScreenUnload()
    {
        _screen?.RemoveWidget<PhotoModeHud>();
        _screen = null;
        _hud = null;
        _lastStatus = null;
        _lastHint = null;
    }

    private void OnPhotoModeChanged(bool _)
    {
        UpdateHud();
    }

    private void OnPresetChanged(int _)
    {
        UpdateHud();
    }

    private void OnIntensityChanged(float _)
    {
        UpdateHud();
    }

    private void OnKeyBindingChanged(IKeyBinding _)
    {
        UpdateHud();
    }

    private void OnInputModeChanged()
    {
        UpdateHud();
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_hud is not { Visible: true })
            return;

        // The eye lerps towards its target zoom every frame, so the magnification has to be polled while the HUD is
        // visible. UpdateHud only touches the labels when the rounded value actually changes.
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (_hud == null)
            return;

        if (!_cfg.GetCVar(QVars.PhotoModeEnabled))
        {
            _hud.Visible = false;
            _lastStatus = null;
            _lastHint = null;
            return;
        }

        _hud.Visible = true;

        var preset = _presets.CurrentPreset;
        var presetName = Loc.GetString(PhotoPresets.NameKey(preset));
        var zoom = _zoom.Magnification.ToString("0.0", CultureInfo.InvariantCulture);
        var intensity = _cfg.GetCVar(QVars.PhotoModePresetIntensity);

        var status = MathF.Abs(intensity - 1f) < 0.005f
            ? Loc.GetString("photo-mode-hud-status", ("preset", presetName), ("zoom", zoom))
            : Loc.GetString("photo-mode-hud-status-intensity",
                ("preset", presetName),
                ("zoom", zoom),
                ("intensity", MathF.Round(intensity * 100f).ToString(CultureInfo.InvariantCulture)));

        var hint = Loc.GetString("photo-mode-hud-hint",
            ("toggle", KeyName(ContentKeyFunctions.TogglePhotoMode)),
            ("next", KeyName(ContentKeyFunctions.PhotoModePresetNext)),
            ("previous", KeyName(ContentKeyFunctions.PhotoModePresetPrevious)),
            ("hold", KeyName(ContentKeyFunctions.PhotoModeZoomHold)));

        if (status == _lastStatus && hint == _lastHint)
            return;

        _lastStatus = status;
        _lastHint = hint;
        _hud.UpdateDisplay(status, hint);
    }

    private string KeyName(BoundKeyFunction function)
    {
        return _input.GetKeyFunctionButtonString(function);
    }
}
