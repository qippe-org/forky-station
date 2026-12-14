using Robust.Shared.Configuration;

namespace Content.Shared._Qippe.QVars;

public sealed partial class QVars
{
    /// <summary>
    /// Master switch for admin log pruning.
    /// </summary>
    /// <remarks>
    /// Off by default. Pruning destroys moderation audit data irreversibly, so a server has to
    /// deliberately opt in rather than inherit the behaviour from a merge.
    /// </remarks>
    public static readonly CVarDef<bool> LogPruningEnabled =
        CVarDef.Create("logs.prune_enabled", false, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>
    /// Admin logs belonging to rounds older than this many days are deleted. Zero disables pruning.
    /// </summary>
    /// <remarks>
    /// A second, independent switch on purpose: turning pruning on without also choosing a
    /// retention window must delete nothing rather than everything.
    /// </remarks>
    public static readonly CVarDef<int> LogPruningAdminLogDays =
        CVarDef.Create("logs.prune_admin_log_days", 0, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>
    /// Hours between sweeps, once the initial sweep at boot has run.
    /// </summary>
    /// <remarks>
    /// Sub-hour values are accepted but pointless, since the sweep only ever removes whole rounds.
    /// </remarks>
    public static readonly CVarDef<float> LogPruningIntervalHours =
        CVarDef.Create("logs.prune_interval_hours", 24f, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>
    /// How many rounds to process per statement.
    /// </summary>
    /// <remarks>
    /// The sweep is a loop, so this does not cap the total amount deleted. It only bounds how long
    /// any single statement holds locks, which matters when a server turns pruning on for the first
    /// time with years of backlog waiting.
    /// </remarks>
    public static readonly CVarDef<int> LogPruningBatchSize =
        CVarDef.Create("logs.prune_batch_size", 25, CVar.SERVERONLY | CVar.ARCHIVE);
}
