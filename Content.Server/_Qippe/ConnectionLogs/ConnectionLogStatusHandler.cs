using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Web;
using Content.Server.Database;
using Content.Shared.Database;
using Content.Shared._Qippe.QVars;
using Robust.Server.ServerStatus;
using Robust.Shared.Configuration;

namespace Content.Server._Qippe.ConnectionLogs;

/// <summary>
/// Exposes the connection log over the status host as JSON, for external tooling.
/// </summary>
/// <remarks>
/// <para>
/// The status host has no authentication of its own, so this endpoint refuses every request unless
/// an api key is configured and matches. That matters more here than for the other status
/// endpoints: connection logs identify players by address and hardware id.
/// </para>
/// <para>
/// Addresses and hardware ids are additionally withheld unless a second cvar is turned on, so
/// publishing player data always takes two deliberate steps.
/// </para>
/// </remarks>
public sealed partial class ConnectionLogStatusHandler
{
    private const string Path = "/connectionlogs";
    private const string ApiKeyHeader = "X-Api-Key";

    [Dependency] private IStatusHost _statusHost = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private ILogManager _log = default!;

    private ISawmill _sawmill = default!;

    public void Initialize()
    {
        _sawmill = _log.GetSawmill("connections");
        _statusHost.AddHandler(HandleConnectionLogs);
    }

    private async Task<bool> HandleConnectionLogs(IStatusHandlerContext context)
    {
        if (!context.IsGetLike || context.Url.AbsolutePath is not Path)
            return false;

        if (!_cfg.GetCVar(QVars.StatusConnectionLogs))
        {
            await context.RespondErrorAsync(HttpStatusCode.Forbidden);
            return true;
        }

        if (!IsAuthorized(context))
        {
            _sawmill.Warning("Rejected unauthenticated connection log request from {RemoteEndPoint}.",
                context.RemoteEndPoint);
            await context.RespondErrorAsync(HttpStatusCode.Forbidden);
            return true;
        }

        var query = ParseQuery(context.Url, out var problem);
        if (query == null)
        {
            await context.RespondAsync(problem!, HttpStatusCode.BadRequest);
            return true;
        }

        // Addresses and hardware ids need the api key above and this switch, both.
        var includePii = _cfg.GetCVar(QVars.StatusConnectionLogsIncludePii);

        var logs = await _db.GetConnectionLogsAsync(query);

        var entries = new JsonArray();
        foreach (var log in logs)
        {
            entries.Add(new JsonObject
            {
                ["id"] = log.Id,
                ["userId"] = log.UserId.ToString(),
                ["userName"] = log.UserName,
                ["time"] = log.Time.ToString("O"),
                ["denied"] = log.Denied?.ToString(),
                ["server"] = log.ServerName,
                ["trust"] = log.Trust,
                ["banHits"] = log.BanHitIds.Length,
                ["address"] = includePii ? log.Address.ToString() : null,
                ["hwid"] = includePii ? log.HwId?.ToString() : null,
            });
        }

        var root = new JsonObject
        {
            ["count"] = entries.Count,
            ["includePii"] = includePii,
            ["entries"] = entries,
        };

        await context.RespondJsonAsync(root);
        return true;
    }

    /// <summary>
    /// Checks the api key header against the configured key.
    /// </summary>
    /// <remarks>
    /// Compared in constant time, and an unconfigured key never matches, so the endpoint cannot be
    /// opened by simply turning the feature on.
    /// </remarks>
    private bool IsAuthorized(IStatusHandlerContext context)
    {
        var expected = _cfg.GetCVar(QVars.StatusConnectionLogsApiKey);
        if (string.IsNullOrWhiteSpace(expected))
            return false;

        if (!context.RequestHeaders.TryGetValue(ApiKeyHeader, out var provided))
            return false;

        var providedBytes = Encoding.UTF8.GetBytes(provided.ToString());
        var expectedBytes = Encoding.UTF8.GetBytes(expected);

        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }

    /// <summary>
    /// Reads the filter from the query string.
    /// </summary>
    /// <remarks>
    /// Returns null and sets <paramref name="problem"/> when a value cannot be understood, so the
    /// caller can answer with a 400 instead of silently ignoring the filter.
    /// </remarks>
    private ConnectionLogQuery? ParseQuery(Uri url, out string? problem)
    {
        problem = null;

        var parameters = HttpUtility.ParseQueryString(url.Query);
        var maxEntries = _cfg.GetCVar(QVars.ConnectionLogsMaxEntries);

        var query = new ConnectionLogQuery { Limit = maxEntries };

        if (parameters["player"] is { Length: > 0 } player)
            query = query with { UserNameContains = player };

        if (parameters["denied"] is { Length: > 0 } deniedText)
        {
            if (!Enum.TryParse<ConnectionDenyReason>(deniedText, true, out var denied))
            {
                problem = $"Unknown denial reason '{deniedText}'.";
                return null;
            }

            query = query with { Denied = denied };
        }

        if (parameters["from"] is { Length: > 0 } fromText)
        {
            if (!DateTime.TryParse(fromText, null, DateTimeStyles.AdjustToUniversal, out var from))
            {
                problem = "Could not parse 'from' as a date.";
                return null;
            }

            query = query with { From = DateTime.SpecifyKind(from, DateTimeKind.Utc) };
        }

        if (parameters["to"] is { Length: > 0 } toText)
        {
            if (!DateTime.TryParse(toText, null, DateTimeStyles.AdjustToUniversal, out var to))
            {
                problem = "Could not parse 'to' as a date.";
                return null;
            }

            query = query with { To = DateTime.SpecifyKind(to, DateTimeKind.Utc) };
        }

        if (parameters["limit"] is { Length: > 0 } limitText)
        {
            if (!int.TryParse(limitText, out var limit) || limit <= 0)
            {
                problem = "Could not parse 'limit' as a positive number.";
                return null;
            }

            // Never let a caller exceed the configured cap.
            query = query with { Limit = Math.Min(limit, maxEntries) };
        }

        return query;
    }
}
