using System;
using System.Collections.Generic;
using Content.Client.Options.UI;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Screens;
using Content.Shared._Qippe.QVars;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.IoC;
using Robust.Shared.Log;

namespace Content.Client._Qippe.PhotoMode;

/// <summary>
///     Applies photo mode preset overlays based on client CVars, and handles the in-game photo mode keys.
/// </summary>
/// <remarks>
///     Photo mode is deliberately <b>not</b> an input context: <c>InputSystem.SetEntityContextActive</c> resets the
///     active context whenever the local player attaches or detaches (respawn, ghost, admin ghost), which would
///     silently drop photo mode keys. Instead the photo mode functions live in the <c>common</c> context and are
///     intercepted in <see cref="IInputManager.FirstChanceOnKeyEvent"/> only while photo mode is enabled.
/// </remarks>
public sealed partial class PhotoModePresetManager
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IUserInterfaceManager _uiManager = default!;
    [Dependency] private PhotoModeZoomManager _zoom = default!;

    private readonly List<PhotoPresetOverlay> _active = new();
    private ISawmill _sawmill = default!;
    private bool _initialized;

    public void Initialize()
    {
        if (_initialized)
            return;

        _initialized = true;
        _sawmill = Logger.GetSawmill("photo_mode");

        // The zoom service owns the photo mode zoom state (saved gameplay zoom, wheel zoom and middle-hold).
        _zoom.Initialize();

        _cfg.OnValueChanged(QVars.PhotoModeEnabled, OnEnabledChanged, invokeImmediately: true);
        _cfg.OnValueChanged(QVars.PhotoModePreset, OnPresetChanged);
        // Intensity only needs to adjust the existing overlays, no need to tear down shader instances.
        _cfg.OnValueChanged(QVars.PhotoModePresetIntensity, UpdateIntensity);

        _inputManager.FirstChanceOnKeyEvent += OnKeyEvent;

        // Register no-op commands so the engine does not forward photo-mode-only functions to the server.
        // The actual behaviour is driven from FirstChanceOnKeyEvent above.
        _inputManager.SetInputCommand(ContentKeyFunctions.TogglePhotoMode, InputCmdHandler.FromDelegate());
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModePresetNext, InputCmdHandler.FromDelegate());
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModePresetPrevious, InputCmdHandler.FromDelegate());
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModeZoomHold, InputCmdHandler.FromDelegate());
    }

    public void Shutdown()
    {
        if (!_initialized)
            return;

        _initialized = false;
        _cfg.UnsubValueChanged(QVars.PhotoModeEnabled, OnEnabledChanged);
        _cfg.UnsubValueChanged(QVars.PhotoModePreset, OnPresetChanged);
        _cfg.UnsubValueChanged(QVars.PhotoModePresetIntensity, UpdateIntensity);
        _inputManager.FirstChanceOnKeyEvent -= OnKeyEvent;
        _inputManager.SetInputCommand(ContentKeyFunctions.TogglePhotoMode, null);
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModePresetNext, null);
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModePresetPrevious, null);
        _inputManager.SetInputCommand(ContentKeyFunctions.PhotoModeZoomHold, null);
        _zoom.Shutdown();
        Clear();
    }

    private void OnEnabledChanged(bool _)
    {
        Refresh();
    }

    private void OnPresetChanged(int _)
    {
        Refresh();
    }

    /// <summary>
    ///     Currently selected preset, clamped to a valid enum value.
    /// </summary>
    public PhotoPreset CurrentPreset
    {
        get
        {
            var raw = _cfg.GetCVar(QVars.PhotoModePreset);
            foreach (var preset in PhotoPresets.Order)
            {
                if ((int) preset == raw)
                    return preset;
            }

            return PhotoPreset.None;
        }
    }

    /// <summary>
    ///     Toggles photo mode on or off. F4 by default.
    /// </summary>
    public void Toggle()
    {
        _cfg.SetCVar(QVars.PhotoModeEnabled, !_cfg.GetCVar(QVars.PhotoModeEnabled));
    }

    /// <summary>
    ///     Moves the selection forward/backward through <see cref="PhotoPresets.Order"/>, wrapping around.
    /// </summary>
    public void CyclePreset(int direction)
    {
        if (!_cfg.GetCVar(QVars.PhotoModeEnabled))
            return;

        var next = PhotoPresets.Cycle(CurrentPreset, direction);
        _cfg.SetCVar(QVars.PhotoModePreset, (int) next);
    }

    /// <summary>
    ///     Removes every active preset overlay and re-applies the currently selected preset.
    /// </summary>
    public void Refresh()
    {
        Clear();

        if (!_cfg.GetCVar(QVars.PhotoModeEnabled))
            return;

        var preset = CurrentPreset;
        if (!PhotoPresets.All.TryGetValue(preset, out var effects))
        {
            _sawmill.Error($"Photo mode preset {preset} has no effects defined.");
            return;
        }

        if (effects.Count == 0)
            return;

        var intensity = _cfg.GetCVar(QVars.PhotoModePresetIntensity);

        if (effects.Count > PhotoOverlaySlots.Max)
        {
            _sawmill.Error($"Photo mode preset {preset} has {effects.Count} effects but only {PhotoOverlaySlots.Max} can be stacked.");
            return;
        }

        // Slot index must be unique within a preset because the overlay manager keys by concrete type.
        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            var overlay = PhotoOverlaySlots.Create(i, effect, intensity);

            if (!_overlayManager.AddOverlay(overlay))
            {
                _sawmill.Error($"Failed to add photo mode overlay for {effect.Shader}, slot {i} already in use.");
                overlay.Dispose();
                continue;
            }

            _active.Add(overlay);
        }
    }

    /// <summary>
    ///     Applies the current intensity CVar to live overlays without rebuilding their shaders.
    /// </summary>
    private void UpdateIntensity(float intensity)
    {
        foreach (var overlay in _active)
        {
            overlay.Intensity = intensity;
        }
    }

    /// <summary>
    ///     Removes every active preset overlay.
    /// </summary>
    public void Clear()
    {
        foreach (var overlay in _active)
        {
            _overlayManager.RemoveOverlay(overlay);
            overlay.Dispose();
        }

        _active.Clear();
    }

    /// <summary>
    ///     Intercepts the photo mode functions before the regular binding pipeline, so Q/E do not also drop the
    ///     held item or activate something in the world while photo mode is on.
    /// </summary>
    private void OnKeyEvent(KeyEventArgs keyEvent, KeyEventType type)
    {
        if (keyEvent.Handled)
            return;

        // A zoom hold must always be released, even if focus moved to a text field while the button was held.
        if (type == KeyEventType.Up && _zoom.HoldActive)
        {
            _zoom.EndHold();
            keyEvent.Handle();
            return;
        }

        if (!IsGameplayInputAvailable())
            return;

        // F4 must be able to switch photo mode on as well as off, so the toggle is handled before the enabled check.
        if (type == KeyEventType.Down && !keyEvent.IsRepeat && MatchesBinding(ContentKeyFunctions.TogglePhotoMode, keyEvent))
        {
            Toggle();
            keyEvent.Handle();
            return;
        }

        if (!_cfg.GetCVar(QVars.PhotoModeEnabled))
            return;

        if (type == KeyEventType.Down && !keyEvent.IsRepeat)
        {
            if (MatchesBinding(ContentKeyFunctions.PhotoModePresetNext, keyEvent))
            {
                CyclePreset(1);
                keyEvent.Handle();
                return;
            }

            if (MatchesBinding(ContentKeyFunctions.PhotoModePresetPrevious, keyEvent))
            {
                CyclePreset(-1);
                keyEvent.Handle();
                return;
            }
        }

        if (!MatchesBinding(ContentKeyFunctions.PhotoModeZoomHold, keyEvent))
            return;

        if (type == KeyEventType.Down)
        {
            if (keyEvent.IsRepeat)
                return;

            // Middle mouse is also used by the storage UI, so only start a zoom hold while the pointer is over
            // the actual game viewport and nothing else on top of it wants the mouse.
            if (!IsPointerOverMainViewport())
                return;

            if (_zoom.BeginHold())
                keyEvent.Handle();
        }
    }

    private bool IsGameplayInputAvailable()
    {
        // Do not react while the player is typing in chat or any other text field.
        if (_uiManager.KeyboardFocused != null)
            return false;

        if (_uiManager.ActiveScreen is not InGameScreen)
            return false;

        // While the options window is open (including while capturing a new key binding) the keys belong to the UI.
        foreach (var child in _uiManager.WindowRoot.Children)
        {
            if (child is OptionsMenu { IsOpen: true })
                return false;
        }

        return true;
    }

    private bool IsPointerOverMainViewport()
    {
        var viewport = _uiManager.ActiveScreen?.GetWidget<MainViewport>()?.Viewport;
        if (viewport == null)
            return false;

        return ReferenceEquals(_uiManager.MouseGetControl(_inputManager.MouseScreenPosition), viewport);
    }

    /// <summary>
    ///     Checks whether <paramref name="keyEvent"/> is an exact match for one of the current bindings of
    ///     <paramref name="function"/>. Unlike the engine's own matching this rejects extra modifiers, so Shift+F4
    ///     (HideUI) can never also toggle photo mode, and Shift+MouseMiddle (Point) never starts a zoom hold.
    /// </summary>
    private bool MatchesBinding(BoundKeyFunction function, KeyEventArgs keyEvent)
    {
        foreach (var binding in _inputManager.GetKeyBindings(function))
        {
            if (binding.BaseKey != keyEvent.Key)
                continue;

            if (keyEvent.Shift != HasModifier(binding, Keyboard.Key.Shift))
                continue;
            if (keyEvent.Control != HasModifier(binding, Keyboard.Key.Control))
                continue;
            if (keyEvent.Alt != HasModifier(binding, Keyboard.Key.Alt))
                continue;
            if (keyEvent.System != (HasModifier(binding, Keyboard.Key.LSystem) || HasModifier(binding, Keyboard.Key.RSystem)))
                continue;

            return true;
        }

        return false;
    }

    private static bool HasModifier(IKeyBinding binding, Keyboard.Key modifier)
    {
        return binding.Mod1 == modifier || binding.Mod2 == modifier || binding.Mod3 == modifier;
    }
}
