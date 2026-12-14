using Content.Server.Administration;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared.Administration;
using Content.Shared._Qippe.QVars;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using System.Threading.Tasks;

namespace Content.Server._Qippe.LogPruning;

/// <summary>
/// Deletes admin logs belonging to old rounds, on demand.
/// </summary>
/// <remarks>
/// <para>
/// Uses the server flag rather than the logs flag: viewing logs is a read permission, while
/// destroying moderation history is a server-control action.
/// </para>
/// <para>
/// A bare invocation never deletes. It prints what would be removed and the exact command needed to
/// go through with it, because there is no way to undo this.
/// </para>
/// </remarks>
[AdminCommand(AdminFlags.Server)]
public sealed partial class PruneLogsCommand : LocalizedCommands
{
    [Dependency] private LogPruningManager _pruning = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IEntitySystemManager _entSys = default!;

    public override string Command => "prunelogs";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        // async void, so an escaping exception would be unhandled.
        try
        {
            if (args.Length >= 1 && args[0] != "confirm")
            {
                shell.WriteError(Loc.GetString("cmd-prunelogs-usage"));
                return;
            }

            var confirm = args.Length >= 1 && args[0] == "confirm";

            if (!TryParseDays(shell, args, out var days))
                return;

            if (!confirm)
            {
                await DryRun(shell, days);
                return;
            }

            var result = await _pruning.PruneNowAsync(days);

            if (result is not { } done)
            {
                shell.WriteError(Loc.GetString("cmd-prunelogs-busy"));
                return;
            }

            shell.WriteLine(Loc.GetString("cmd-prunelogs-done",
                ("logs", done.Logs),
                ("rounds", done.Rounds),
                ("days", days)));
        }
        catch (Exception e)
        {
            shell.WriteError($"Error while pruning admin logs:\n{e}");
        }
    }

    /// <summary>
    /// Reports what a sweep would delete without deleting anything.
    /// </summary>
    private async Task DryRun(IConsoleShell shell, int days)
    {
        var cutoff = DateTime.UtcNow.Subtract(TimeSpan.FromDays(days));
        var exclude = GameTicker.GetRoundId(_entSys);

        var result = await _db.CountPrunableAdminLogsAsync(cutoff, exclude);

        shell.WriteLine(Loc.GetString("cmd-prunelogs-dry-run",
            ("logs", result.Logs),
            ("rounds", result.Rounds),
            ("days", days)));

        if (result.Logs > 0)
        {
            shell.WriteLine(Loc.GetString("cmd-prunelogs-confirm-hint", ("days", days)));
        }
    }

    /// <summary>
    /// Reads the day count from the arguments, falling back to the configured retention window.
    /// </summary>
    private bool TryParseDays(IConsoleShell shell, string[] args, out int days)
    {
        var offset = args.Length >= 1 && args[0] == "confirm" ? 1 : 0;

        if (args.Length <= offset)
        {
            days = _cfg.GetCVar(QVars.LogPruningAdminLogDays);

            if (days <= 0)
            {
                shell.WriteError(Loc.GetString("cmd-prunelogs-no-days"));
                return false;
            }

            return true;
        }

        if (!int.TryParse(args[offset], out days) || days <= 0)
        {
            shell.WriteError(Loc.GetString("cmd-prunelogs-bad-days"));
            return false;
        }

        return true;
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(
                ["confirm"],
                Loc.GetString("cmd-prunelogs-hint")),
            2 => CompletionResult.FromHintOptions(
                ["7", "30", "90", "365"],
                Loc.GetString("cmd-prunelogs-hint-days")),
            _ => CompletionResult.Empty,
        };
    }
}
