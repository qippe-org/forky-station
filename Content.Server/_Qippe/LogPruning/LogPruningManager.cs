using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared._Qippe.QVars;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Timing;
using System.Threading;
using System.Threading.Tasks;

namespace Content.Server._Qippe.LogPruning;

/// <summary>
/// Periodically deletes admin logs belonging to rounds that are older than a configured age.
/// </summary>
/// <remarks>
/// <para>
/// Admin logs are written every round and never removed by upstream, so the table grows without
/// bound. This manager is the only thing in the codebase that deletes them, and it is off by
/// default because doing so is irreversible.
/// </para>
/// <para>
/// Only <c>admin_log</c> rows are removed. The <c>round</c> rows they belong to are left alone: some
/// tables reference a round without a cascade, so deleting rounds would either fail or strip round
/// attribution from permanent moderation records. See <c>ServerDbBase.PruneAdminLogsAsync</c>.
/// </para>
/// </remarks>
public sealed partial class LogPruningManager
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IEntitySystemManager _entSys = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;

    private ISawmill _sawmill = default!;

    /// <summary>
    /// When the next interval sweep is due. Null until the boot sweep has run.
    /// </summary>
    private TimeSpan? _nextRun;

    /// <summary>
    /// Guards against starting a second sweep while one is still running. <see cref="Update"/>
    /// cannot await, so the flag is the only thing preventing overlapping sweeps.
    /// </summary>
    private bool _running;

    /// <summary>
    /// Summary of a finished sweep that still has to be written to the admin log.
    /// </summary>
    private PendingAudit? _pendingAudit;

    private sealed record PendingAudit(int Rounds, int Logs, int Days);

    public void Initialize()
    {
        _sawmill = _log.GetSawmill("db.prune");

        // Arm before the boot sweep so the first Update tick does not immediately start a second
        // one. Done on the main thread, like every other write to _nextRun.
        ArmInterval();

        // Sweep once at boot, before the interval has had a chance to elapse, so a backlog does not
        // sit around for a whole day after a restart. Fire and forget: startup must not block on a
        // potentially large delete.
        _ = RunAsync();
    }

    public void Update()
    {
        FlushAudit();

        if (_running)
            return;

        if (!_cfg.GetCVar(QVars.LogPruningEnabled))
            return;

        if (_nextRun is { } next && _timing.RealTime < next)
            return;

        // Armed here, on the main thread, before the sweep starts. Arming afterwards would mean
        // writing _nextRun from whatever thread the database continuation lands on, and a failed
        // sweep would leave the interval unarmed and re-run on every tick, hammering the database.
        ArmInterval();

        _ = RunAsync();
    }

    /// <summary>
    /// Runs one sweep immediately, ignoring both the interval and the enabled flag.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Backs the admin command. The enabled flag is deliberately not consulted here: an admin
    /// asking for a sweep has already made the decision the flag exists to gate.
    /// </para>
    /// <para>
    /// The audit line is not written here. This method resumes on whatever thread the database
    /// completed on, while <c>Update</c> is guaranteed to run on the main thread, so the summary is
    /// buffered and left for the next tick to emit.
    /// </para>
    /// </remarks>
    /// <returns>Rows deleted, or null if a sweep was already in progress.</returns>
    public async Task<(int Rounds, int Logs)?> PruneNowAsync(int days, CancellationToken cancel = default)
    {
        if (days <= 0 || _running)
            return null;

        _running = true;

        try
        {
            var result = await PruneAsync(days, cancel);

            if (result is { Logs: > 0 } done)
                _pendingAudit = new PendingAudit(done.Rounds, done.Logs, days);

            return result;
        }
        finally
        {
            _running = false;
        }
    }

    private async Task RunAsync()
    {
        if (_running)
            return;

        _running = true;

        try
        {
            if (!_cfg.GetCVar(QVars.LogPruningEnabled))
                return;

            var days = _cfg.GetCVar(QVars.LogPruningAdminLogDays);
            if (days <= 0)
            {
                _sawmill.Debug("Admin log pruning is enabled but no retention window is set; skipping.");
                return;
            }

            var result = await PruneAsync(days);

            if (result is { Logs: > 0 } done)
                _pendingAudit = new PendingAudit(done.Rounds, done.Logs, days);
        }
        catch (Exception e)
        {
            // This method is fire-and-forget, so an escaping exception would be an unobserved task
            // exception. Log it and move on; Update has already re-armed the interval.
            _sawmill.Error($"Admin log pruning failed: {e}");
        }
        finally
        {
            _running = false;
        }
    }

    private async Task<(int Rounds, int Logs)> PruneAsync(int days, CancellationToken cancel = default)
    {
        var cutoff = DateTime.UtcNow.Subtract(TimeSpan.FromDays(days));
        var exclude = GameTicker.GetRoundId(_entSys);
        var batch = _cfg.GetCVar(QVars.LogPruningBatchSize);

        var result = await _db.PruneAdminLogsAsync(cutoff, exclude, batch, cancel);

        _sawmill.Info($"Pruned {result.Logs} admin logs from {result.Rounds} rounds older than {days} days.");

        return result;
    }

    private void ArmInterval()
    {
        var interval = TimeSpan.FromHours(Math.Max(1f / 60f, _cfg.GetCVar(QVars.LogPruningIntervalHours)));
        _nextRun = _timing.RealTime + interval;
    }
    /// <summary>
    /// Writes a finished sweep to the admin log, once a round is actually running.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The audit line cannot be written at boot. <c>AdminLogManager.Add</c> stamps entries with the
    /// current round id, which is zero until a round starts, and the database layer asserts that
    /// every entry has a positive round id. Writing then would either fail on the foreign key or be
    /// dropped when the server shut down in the lobby.
    /// </para>
    /// <para>
    /// So the summary is buffered here and emitted on the first tick of the next real round, which is
    /// also the correct attribution: a prune is a server lifecycle event, not a round event.
    /// </para>
    /// </remarks>
    private void FlushAudit()
    {
        if (_pendingAudit is not { } pending)
            return;

        var ticker = _entSys.GetEntitySystemOrNull<GameTicker>();
        if (ticker == null || ticker.RunLevel == GameRunLevel.PreRoundLobby)
            return;

        _pendingAudit = null;

        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium,
            $"Pruned {pending.Logs} admin log entries from {pending.Rounds} rounds older than {pending.Days} days.");
    }
}
