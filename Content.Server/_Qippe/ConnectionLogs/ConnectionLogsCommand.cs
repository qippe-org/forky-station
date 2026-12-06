using System.Linq;
using Content.Server.Administration;
using Content.Server.Database;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared._Qippe.QVars;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace Content.Server._Qippe.ConnectionLogs;

/// <summary>
/// Opens the connection log window for admins, and prints a text listing for the server console.
/// </summary>
[AdminCommand(AdminFlags.Logs)]
public sealed partial class ConnectionLogsCommand : LocalizedCommands
{
    [Dependency] private EuiManager _euis = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _players = default!;

    public override string Command => "connectionlogs";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        // A player gets the window, the server console and RCON keep the text listing.
        if (shell.Player is { } admin)
        {
            _euis.OpenEui(new ConnectionLogsEui(), admin);
            return;
        }

        var query = new ConnectionLogQuery
        {
            UserNameContains = args.Length > 0 ? string.Join(" ", args) : null,
            Limit = _cfg.GetCVar(QVars.ConnectionLogsMaxEntries),
        };

        List<ConnectionLogRecord> logs;

        try
        {
            logs = await _db.GetConnectionLogsAsync(query);
        }
        catch (Exception e)
        {
            // async void, so an escaping exception would be unhandled.
            shell.WriteError($"Error while reading the connection log:\n{e}");
            return;
        }

        if (logs.Count == 0)
        {
            shell.WriteLine(Loc.GetString("cmd-connectionlogs-empty"));
            return;
        }

        foreach (var log in logs)
        {
            shell.WriteLine(Loc.GetString("cmd-connectionlogs-entry",
                ("time", $"{log.Time:yyyy-MM-dd HH:mm:ss} UTC"),
                ("player", log.UserName),
                ("result", ConnectionLogWebhook.DescribeResult(log.Denied)),
                ("server", log.ServerName)));
        }

        shell.WriteLine(Loc.GetString("cmd-connectionlogs-total", ("count", logs.Count)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        var options = _players.Sessions.Select(c => c.Name).OrderBy(c => c).ToArray();
        return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-connectionlogs-hint"));
    }
}
