using Robust.Shared.Configuration;

namespace Content.Shared._Qippe.QVars;

public sealed partial class QVars
{
    /// <summary>
    /// Hard cap on how many connection log rows any single query may return.
    /// </summary>
    /// <remarks>
    /// The connection log table grows with every connection attempt, so every read path
    /// is bounded. Keep this in step with the index on the time column.
    /// </remarks>
    public static readonly CVarDef<int> ConnectionLogsMaxEntries =
        CVarDef.Create("connection_logs.max_entries", 500, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>
    /// Exposes the connection log over the status host. Off by default.
    /// </summary>
    public static readonly CVarDef<bool> StatusConnectionLogs =
        CVarDef.Create("status.connection_logs", false, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>
    /// Key the caller has to send in the X-Api-Key header to read the connection log endpoint.
    /// </summary>
    /// <remarks>
    /// The status host has no authentication of its own, and connection logs contain addresses
    /// and hardware ids. While this is empty the endpoint refuses every request.
    /// </remarks>
    public static readonly CVarDef<string> StatusConnectionLogsApiKey =
        CVarDef.Create("status.connection_logs.api_key", string.Empty, CVar.SERVERONLY | CVar.CONFIDENTIAL);

    /// <summary>
    /// Includes addresses and hardware ids in connection log responses.
    /// </summary>
    /// <remarks>
    /// Only ever honoured together with a matching api key, so this is a second, deliberate opt in
    /// rather than a way to accidentally publish player data.
    /// </remarks>
    public static readonly CVarDef<bool> StatusConnectionLogsIncludePii =
        CVarDef.Create("status.connection_logs.include_pii", false, CVar.SERVERONLY | CVar.CONFIDENTIAL);
}
