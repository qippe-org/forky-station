using System;
using System.Numerics;
using Content.Client.Movement.Systems;
using Content.Shared._Qippe.QVars;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Log;

namespace Content.Client._Qippe.PhotoMode;

/// <summary>
///     Client-side zoom service used by photo mode.
/// </summary>
/// <remarks>
///     <para>
///         Photo mode v1 is magnify-only: every target zoom is clamped between
///         <see cref="SharedContentEyeSystem.MinZoom"/> and <see cref="SharedContentEyeSystem.DefaultZoom"/>, so the
///         view can only become narrower than the normal player view. Nothing here touches PVS or asks the server for
///         elevated limits; zoom requests go through <see cref="ContentEyeSystem.RequestZoom"/> with
///         <c>ignoreLimit: false</c> and <c>scalePvs: false</c> and the existing eye lerping smooths the change.
///     </para>
///     <para>
///         Entering photo mode remembers the local player's target zoom and resets the view to the normal zoom. Leaving
///         photo mode, changing the local player and shutting the client down all restore that remembered zoom.
///     </para>
/// </remarks>
public sealed partial class PhotoModeZoomManager
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    private ISawmill _sawmill = default!;
    private bool _initialized;

    /// <summary>
    ///     The target zoom the local player had before photo mode was enabled, together with the player it belongs to.
    /// </summary>
    private EntityUid _savedPlayer;
    private Vector2 _savedZoom;
    private bool _hasSavedZoom;

    /// <summary>
    ///     The target zoom to return to when the middle mouse hold ends.
    /// </summary>
    private Vector2 _holdReturnZoom;
    private bool _holding;

    /// <summary>
    ///     Whether the middle mouse button is currently holding the zoom at maximum magnification.
    /// </summary>
    public bool HoldActive => _holding;

    /// <summary>
    ///     Whether photo mode zoom is currently active.
    /// </summary>
    public bool IsActive => _initialized && _cfg.GetCVar(QVars.PhotoModeEnabled);

    /// <summary>
    ///     Current magnification relative to the normal view, e.g. <c>1.6</c> means 1.6x closer than normal.
    /// </summary>
    public float Magnification
    {
        get
        {
            if (!TryGetLocalEye(out _, out var content) || content.TargetZoom.X <= 0f)
                return 1f;

            return 1f / content.TargetZoom.X;
        }
    }

    public void Initialize()
    {
        if (_initialized)
            return;

        _initialized = true;
        _sawmill = Logger.GetSawmill("photo_mode.zoom");

        _cfg.OnValueChanged(QVars.PhotoModeEnabled, OnPhotoModeChanged, invokeImmediately: true);
        _playerManager.LocalPlayerAttached += OnLocalPlayerAttached;
        _playerManager.LocalPlayerDetached += OnLocalPlayerDetached;
    }

    public void Shutdown()
    {
        if (!_initialized)
            return;

        _initialized = false;
        _cfg.UnsubValueChanged(QVars.PhotoModeEnabled, OnPhotoModeChanged);
        _playerManager.LocalPlayerAttached -= OnLocalPlayerAttached;
        _playerManager.LocalPlayerDetached -= OnLocalPlayerDetached;

        _holding = false;
        RestoreSavedZoom();
    }

    /// <summary>
    ///     Applies one or more mouse wheel notches while photo mode is active. Scrolling up (positive delta) magnifies,
    ///     scrolling down returns towards the normal zoom.
    /// </summary>
    /// <param name="notches">The vertical wheel delta.</param>
    /// <returns><see langword="true"/> when the wheel input was consumed by photo mode zoom.</returns>
    public bool ZoomByWheel(float notches)
    {
        if (!IsActive)
            return false;

        if (_holding)
            return true;

        if (!float.IsFinite(notches) || notches == 0f)
            return false;

        if (!TryGetLocalEye(out var player, out var content))
            return false;

        var step = _cfg.GetCVar(QVars.PhotoModeZoomStep);
        if (!float.IsFinite(step) || step <= 0f)
            return false;

        var current = content.TargetZoom;
        var factor = MathF.Pow(step, -notches);
        var target = ClampMagnify(current * factor);
        if (target == current)
            return true;

        RequestZoom(player, target, content);
        return true;
    }

    /// <summary>
    ///     Starts holding the zoom at maximum magnification (minimum eye zoom). The zoom that was active before the hold
    ///     is remembered and restored by <see cref="EndHold"/>.
    /// </summary>
    /// <returns><see langword="true"/> when the hold was started.</returns>
    public bool BeginHold()
    {
        if (!IsActive || _holding)
            return false;

        if (!TryGetLocalEye(out var player, out var content))
            return false;

        _holdReturnZoom = content.TargetZoom;
        _holding = true;
        RequestZoom(player, SharedContentEyeSystem.MinZoom, content);
        return true;
    }

    /// <summary>
    ///     Ends a zoom hold and restores the zoom that was active before <see cref="BeginHold"/>.
    /// </summary>
    public void EndHold()
    {
        if (!_holding)
            return;

        _holding = false;

        if (!IsActive)
            return;

        if (TryGetLocalEye(out var player, out var content))
            RequestZoom(player, ClampMagnify(_holdReturnZoom), content);
    }

    private void OnPhotoModeChanged(bool enabled)
    {
        if (enabled)
        {
            if (!TryGetLocalEye(out var player, out var content))
                return;

            // Remember the player's normal gameplay zoom and start framing from the standard view.
            _savedPlayer = player;
            _savedZoom = content.TargetZoom;
            _hasSavedZoom = true;
            _holding = false;
            RequestZoom(player, SharedContentEyeSystem.DefaultZoom, content);
            return;
        }

        _holding = false;
        RestoreSavedZoom();
    }

    private void OnLocalPlayerAttached(EntityUid uid)
    {
        if (!IsActive)
            return;

        // The previously saved zoom belonged to the old player; give it back before remembering the new player.
        RestoreSavedZoom();

        if (!_entityManager.TryGetComponent<ContentEyeComponent>(uid, out var content))
            return;

        _savedPlayer = uid;
        _savedZoom = content.TargetZoom;
        _hasSavedZoom = true;
        _holding = false;
    }

    private void OnLocalPlayerDetached(EntityUid uid)
    {
        // The detached entity is no longer the local player, so a predictive zoom request would be addressed to the
        // wrong entity. Drop the hold and the saved zoom; if photo mode is still on, the next attached player gets
        // their own zoom saved by OnLocalPlayerAttached.
        _holding = false;
        _hasSavedZoom = false;
        _savedPlayer = default;
        _savedZoom = default;
    }

    private void RestoreSavedZoom()
    {
        if (!_hasSavedZoom)
            return;

        var player = _savedPlayer;
        var zoom = _savedZoom;
        _hasSavedZoom = false;
        _savedPlayer = default;
        _savedZoom = default;

        if (!_entityManager.TryGetComponent<ContentEyeComponent>(player, out var content))
            return;

        RequestZoom(player, zoom, content);
    }

    private bool TryGetLocalEye(out EntityUid player, out ContentEyeComponent content)
    {
        content = default!;

        if (_playerManager.LocalEntity is not { Valid: true } local)
        {
            player = default;
            return false;
        }

        if (!_entityManager.TryGetComponent<ContentEyeComponent>(local, out var eye))
        {
            player = default;
            return false;
        }

        player = local;
        content = eye;
        return true;
    }

    /// <summary>
    ///     Photo mode only magnifies: the requested target zoom never leaves
    ///     [<see cref="SharedContentEyeSystem.MinZoom"/>, <see cref="SharedContentEyeSystem.DefaultZoom"/>].
    /// </summary>
    private static Vector2 ClampMagnify(Vector2 zoom)
    {
        return Vector2.Clamp(zoom, SharedContentEyeSystem.MinZoom, SharedContentEyeSystem.DefaultZoom);
    }

    private void RequestZoom(EntityUid player, Vector2 zoom, ContentEyeComponent content)
    {
        if (_playerManager.LocalSession == null)
            return;

        if (!_entityManager.EntityExists(player))
            return;

        if (!float.IsFinite(zoom.X) || !float.IsFinite(zoom.Y) || zoom.X <= 0f || zoom.Y <= 0f)
        {
            _sawmill.Warning($"Ignoring invalid photo mode zoom target {zoom}.");
            return;
        }

        _entityManager.System<ContentEyeSystem>().RequestZoom(player, zoom, ignoreLimit: false, scalePvs: false, content);
    }
}
