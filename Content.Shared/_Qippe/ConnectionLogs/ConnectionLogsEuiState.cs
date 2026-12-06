using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._Qippe.ConnectionLogs;

/// <summary>
/// State of the admin connection log window.
/// </summary>
[Serializable, NetSerializable]
public sealed class ConnectionLogsEuiState(
    List<SharedConnectionLog> logs,
    int total,
    bool canSeePii,
    bool isLoading)
    : EuiStateBase
{
    /// <summary>
    /// The entries for the current filter, newest first.
    /// </summary>
    public List<SharedConnectionLog> Logs { get; } = logs;

    /// <summary>
    /// How many entries the filter matched, which may exceed <see cref="Logs"/> once the cap applies.
    /// </summary>
    public int Total { get; } = total;

    /// <summary>
    /// Whether addresses and hardware ids were included. The server decides this, not the client.
    /// </summary>
    public bool CanSeePii { get; } = canSeePii;

    /// <summary>
    /// True while the first query is still running, so the window can show a placeholder.
    /// </summary>
    public bool IsLoading { get; } = isLoading;
}
