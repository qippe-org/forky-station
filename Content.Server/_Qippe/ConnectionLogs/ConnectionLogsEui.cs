using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Eui;
using Content.Shared._Qippe.ConnectionLogs;
using Content.Shared._Qippe.QVars;
using Robust.Shared.Configuration;
using static Content.Shared._Qippe.ConnectionLogs.ConnectionLogsEuiMsg;

namespace Content.Server._Qippe.ConnectionLogs;

/// <summary>
/// Admin window listing connection attempts, with a filter.
/// </summary>
/// <remarks>
/// Addresses and hardware ids are only included for admins holding the PII flag. The client is told
/// whether it may show them, but the server decides what it actually sends.
/// </remarks>
public sealed partial class ConnectionLogsEui : BaseEui
{
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ILogManager _log = default!;

    private readonly ISawmill _sawmill;

    private List<SharedConnectionLog> _logs = [];
    private int _total;
    private bool _isLoading = true;
    private ConnectionLogQuery _filter = new();

    public ConnectionLogsEui()
    {
        IoCManager.InjectDependencies(this);
        _sawmill = _log.GetSawmill("connections");
    }

    public override void Opened()
    {
        base.Opened();

        if (!_admins.HasAdminFlag(Player, AdminFlags.Logs))
        {
            _sawmill.Warning("{Player} tried to open the connection log without the logs flag.", Player.UserId);
            Close();
            return;
        }

        _admins.OnPermsChanged += OnPermsChanged;

        _filter = _filter with { Limit = _cfg.GetCVar(QVars.ConnectionLogsMaxEntries) };
        _ = Reload();
    }

    public override void Closed()
    {
        base.Closed();

        _admins.OnPermsChanged -= OnPermsChanged;
    }

    public override EuiStateBase GetNewState()
    {
        return new ConnectionLogsEuiState(_logs, _total, CanSeePii(), _isLoading);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        // Re-check on every message, a demoted admin may still have the window open.
        if (!CanSeeLogs())
            return;

        switch (msg)
        {
            case RefreshRequest request:
                _filter = new ConnectionLogQuery
                {
                    UserNameContains = string.IsNullOrWhiteSpace(request.Player) ? null : request.Player,
                    Denied = request.Denied,
                    From = request.From,
                    To = request.To,
                    Limit = _cfg.GetCVar(QVars.ConnectionLogsMaxEntries),
                };

                _isLoading = true;
                StateDirty();
                _ = Reload();
                break;
        }
    }

    private bool CanSeeLogs()
    {
        return _admins.HasAdminFlag(Player, AdminFlags.Logs);
    }

    private bool CanSeePii()
    {
        return _admins.HasAdminFlag(Player, AdminFlags.Pii);
    }

    private async Task Reload()
    {
        List<ConnectionLogRecord> records;

        try
        {
            records = await _db.GetConnectionLogsAsync(_filter);
        }
        catch (Exception e)
        {
            // A database hiccup must not take the whole window, or the server, down with it.
            _sawmill.Error($"Error while reading the connection log:\n{e}");

            if (IsShutDown)
                return;

            _isLoading = false;
            StateDirty();
            return;
        }

        // The window may have been closed while the query was running.
        if (IsShutDown)
            return;

        var includePii = CanSeePii();

        _logs = records
            .Select(record => ToShared(record, includePii))
            .ToList();

        _total = _logs.Count;
        _isLoading = false;

        StateDirty();
    }

    /// <summary>
    /// Converts a database row for the client, dropping the identifying fields when not allowed.
    /// </summary>
    /// <remarks>
    /// Public and static so the redaction can be tested without an admin session attached.
    /// </remarks>
    public static SharedConnectionLog ToShared(ConnectionLogRecord record, bool includePii)
    {
        return new SharedConnectionLog(
            record.Id,
            record.UserId,
            record.UserName,
            record.Time,
            includePii ? record.Address.ToString() : null,
            includePii ? record.HwId?.ToString() : null,
            record.Denied,
            record.ServerName,
            record.Trust);
    }

    private void OnPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Player != Player)
            return;

        if (!CanSeeLogs())
        {
            Close();
            return;
        }

        // Losing the PII flag has to strip the addresses already sent to the client, so reload.
        _ = Reload();
    }
}
