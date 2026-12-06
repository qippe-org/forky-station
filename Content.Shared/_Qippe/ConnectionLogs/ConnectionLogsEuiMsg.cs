using Content.Shared.Database;
using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._Qippe.ConnectionLogs;

public static class ConnectionLogsEuiMsg
{
    /// <summary>
    /// Sent by an admin to reload the listing with a new filter.
    /// </summary>
    /// <remarks>
    /// Every field is optional, an empty filter just returns the most recent entries.
    /// </remarks>
    [Serializable, NetSerializable]
    public sealed class RefreshRequest : EuiMessageBase
    {
        /// <summary>
        /// Matches against the stored user name, case insensitive.
        /// </summary>
        public string? Player { get; set; }

        /// <summary>
        /// Only show attempts rejected for this reason.
        /// </summary>
        public ConnectionDenyReason? Denied { get; set; }

        /// <summary>
        /// Lower bound on the attempt time, inclusive.
        /// </summary>
        public DateTime? From { get; set; }

        /// <summary>
        /// Upper bound on the attempt time, inclusive.
        /// </summary>
        public DateTime? To { get; set; }
    }
}
