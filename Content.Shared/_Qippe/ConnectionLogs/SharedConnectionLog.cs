using Content.Shared.Database;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Qippe.ConnectionLogs;

/// <summary>
/// A single connection attempt as shown to an admin or an external tool.
/// </summary>
/// <remarks>
/// <para>
/// The address and hardware id are already reduced to strings here, because they are only
/// populated when the viewer is allowed to see personally identifying information. The server
/// makes that decision, the client just renders whatever it was given.
/// </para>
/// </remarks>
[Serializable, NetSerializable]
public sealed record SharedConnectionLog(
    int Id,
    NetUserId UserId,
    string UserName,
    DateTime Time,
    string? Address,
    string? Hwid,
    ConnectionDenyReason? Denied,
    string ServerName,
    float Trust);
