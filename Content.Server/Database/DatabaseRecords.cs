using System.Collections.Immutable;
using System.Net;
using Content.Shared.Database;
using Robust.Shared.Network;

namespace Content.Server.Database;

// This file contains copies of records returned from the database.
// We can't return the raw EF Core entities as they are often unsuited.
// (e.g. datetime handling of Microsoft.Data.Sqlite)

public interface IAdminRemarksRecord
{
    public int Id { get; }

    public ImmutableArray<RoundRecord> Rounds { get; }

    public ImmutableArray<PlayerRecord> Players { get; }
    public TimeSpan PlaytimeAtNote { get; }

    public string Message { get; }

    public PlayerRecord? CreatedBy { get; }

    public DateTimeOffset CreatedAt { get; }

    public PlayerRecord? LastEditedBy { get; }

    public DateTimeOffset? LastEditedAt { get; }
    public DateTimeOffset? ExpirationTime { get; }

    public bool Deleted { get; }
}

public sealed record BanNoteRecord(
    int Id,
    BanType Type,
    ImmutableArray<RoundRecord> Rounds,
    ImmutableArray<PlayerRecord> Players,
    TimeSpan PlaytimeAtNote,
    string Message,
    NoteSeverity Severity,
    PlayerRecord? CreatedBy,
    DateTimeOffset CreatedAt,
    PlayerRecord? LastEditedBy,
    DateTimeOffset? LastEditedAt,
    DateTimeOffset? ExpirationTime,
    bool Deleted,
    PlayerRecord? UnbanningAdmin,
    DateTime? UnbanTime,
    ImmutableArray<BanRoleDef> Roles) : IAdminRemarksRecord;

public sealed record AdminNoteRecord(
    int Id,
    RoundRecord? Round,
    PlayerRecord? Player,
    TimeSpan PlaytimeAtNote,
    string Message,
    NoteSeverity Severity,
    PlayerRecord? CreatedBy,
    DateTimeOffset CreatedAt,
    PlayerRecord? LastEditedBy,
    DateTimeOffset? LastEditedAt,
    DateTimeOffset? ExpirationTime,
    bool Deleted,
    PlayerRecord? DeletedBy,
    DateTimeOffset? DeletedAt,
    bool Secret) : IAdminRemarksRecord
{
    ImmutableArray<RoundRecord> IAdminRemarksRecord.Rounds => Round != null ? [Round] : [];
    ImmutableArray<PlayerRecord> IAdminRemarksRecord.Players => Player != null ? [Player] : [];
}

public sealed record AdminWatchlistRecord(
    int Id,
    RoundRecord? Round,
    PlayerRecord? Player,
    TimeSpan PlaytimeAtNote,
    string Message,
    PlayerRecord? CreatedBy,
    DateTimeOffset CreatedAt,
    PlayerRecord? LastEditedBy,
    DateTimeOffset? LastEditedAt,
    DateTimeOffset? ExpirationTime,
    bool Deleted,
    PlayerRecord? DeletedBy,
    DateTimeOffset? DeletedAt) : IAdminRemarksRecord
{
    ImmutableArray<RoundRecord> IAdminRemarksRecord.Rounds => Round != null ? [Round] : [];
    ImmutableArray<PlayerRecord> IAdminRemarksRecord.Players => Player != null ? [Player] : [];
}

public sealed record AdminMessageRecord(
    int Id,
    RoundRecord? Round,
    PlayerRecord? Player,
    TimeSpan PlaytimeAtNote,
    string Message,
    PlayerRecord? CreatedBy,
    DateTimeOffset CreatedAt,
    PlayerRecord? LastEditedBy,
    DateTimeOffset? LastEditedAt,
    DateTimeOffset? ExpirationTime,
    bool Deleted,
    PlayerRecord? DeletedBy,
    DateTimeOffset? DeletedAt,
    bool Seen,
    bool Dismissed) : IAdminRemarksRecord
{
    ImmutableArray<RoundRecord> IAdminRemarksRecord.Rounds => Round != null ? [Round] : [];
    ImmutableArray<PlayerRecord> IAdminRemarksRecord.Players => Player != null ? [Player] : [];
}

public sealed record PlayerRecord(
    NetUserId UserId,
    DateTimeOffset FirstSeenTime,
    string LastSeenUserName,
    DateTimeOffset LastSeenTime,
    IPAddress? LastSeenAddress,
    ImmutableTypedHwid? HWId);

public sealed record RoundRecord(int Id, DateTimeOffset? StartDate, ServerRecord Server);

public sealed record ServerRecord(int Id, string Name);

/// <summary>
/// A connection attempt as returned from the database.
/// </summary>
/// <remarks>
/// <para>
/// Like the rest of this file this is a copy rather than the raw EF entity, because the raw
/// entity has datetime and address handling that does not survive the trip to the caller.
/// </para>
/// <para>
/// <see cref="Address"/> and <see cref="HwId"/> are personally identifying information. Callers
/// are responsible for withholding them from anyone who is not allowed to see them.
/// </para>
/// </remarks>
public sealed record ConnectionLogRecord(
    int Id,
    NetUserId UserId,
    string UserName,
    DateTime Time,
    IPAddress Address,
    TypedHwid? HwId,
    ConnectionDenyReason? Denied,
    int ServerId,
    string ServerName,
    float Trust,
    ImmutableArray<int> BanHitIds);

/// <summary>
/// Filter for <see cref="IServerDbManager.GetConnectionLogsAsync"/>.
/// </summary>
/// <remarks>
/// Every field is optional. <see cref="Limit"/> is always applied, because the connection log
/// table grows with every connection attempt and an unbounded read would be a liability.
/// </remarks>
public sealed record ConnectionLogQuery
{
    /// <summary>
    /// Only return attempts from this player.
    /// </summary>
    public NetUserId? UserId { get; init; }

    /// <summary>
    /// Only return attempts whose stored user name contains this, case insensitively.
    /// </summary>
    public string? UserNameContains { get; init; }

    /// <summary>
    /// Only return attempts rejected for this reason.
    /// </summary>
    public ConnectionDenyReason? Denied { get; init; }

    /// <summary>
    /// Lower bound on the attempt time, inclusive.
    /// </summary>
    public DateTime? From { get; init; }

    /// <summary>
    /// Upper bound on the attempt time, inclusive.
    /// </summary>
    public DateTime? To { get; init; }

    /// <summary>
    /// Maximum number of rows to return. Clamped to at least one.
    /// </summary>
    public int Limit { get; init; } = 500;
}
