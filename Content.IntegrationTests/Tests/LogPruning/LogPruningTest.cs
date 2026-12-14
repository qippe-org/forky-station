using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.Json;
using Content.IntegrationTests.Fixtures;
using Content.Server.Administration;
using Content.Server.Database;
using Content.Shared._Qippe.QVars;
using Content.Shared.Administration;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Localization;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests.LogPruning;

/// <summary>
/// Covers the database sweep behind admin log pruning.
/// </summary>
/// <remarks>
/// <para>
/// Rows cannot be back-dated: <c>ServerDbBase.AddNewRound</c> stamps every round with the current
/// time. So instead of aging the data, these tests move the cutoff around it, which exercises the
/// same comparison the sweep performs in production.
/// </para>
/// <para>
/// The sweep deletes logs but never rounds, which is why the batching test matters most: without the
/// cursor in <c>PruneAdminLogsAsync</c> the same batches would be selected forever and nothing would
/// ever be deleted.
/// </para>
/// </remarks>
[TestFixture]
[TestOf(typeof(IServerDbManager))]
public sealed class LogPruningTest : GameTest
{
    /// <summary>
    /// Creates a round with <paramref name="logCount"/> admin logs attached and returns its id.
    /// </summary>
    /// <remarks>
    /// Log ids are allocated per round starting at one, so each round can safely reuse them.
    /// </remarks>
    private async Task<int> SeedRoundAsync(int logCount, string namePrefix)
    {
        var server = Pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();

        var serverEntity = await server.ResolveDependency<ServerDbEntryManager>().ServerEntity;
        var roundId = await db.AddNewRound(serverEntity);

        if (logCount == 0)
            return roundId;

        var logs = new List<AdminLog>();
        for (var i = 1; i <= logCount; i++)
        {
            logs.Add(new AdminLog
            {
                Id = i,
                RoundId = roundId,
                Type = LogType.Unknown,
                Impact = LogImpact.Low,
                Date = DateTime.UtcNow,
                Message = $"{namePrefix} log {i}",
                Json = JsonDocument.Parse("{}"),
                Players = new List<AdminLogPlayer>(),
            });
        }

        await db.AddAdminLogs(logs);
        return roundId;
    }

    /// <summary>
    /// A cutoff in the future must remove every round's logs, proving the comparison is not inverted.
    /// </summary>
    [Test]
    public async Task FutureCutoffPrunesEverything()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        var roundId = await SeedRoundAsync(3, "FutureCutoff");

        var (rounds, logs) = await db.PruneAdminLogsAsync(
            DateTime.UtcNow.AddDays(1), excludeRoundId: 0, batchSize: 25);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rounds, Is.GreaterThanOrEqualTo(1), "The seeded round was not pruned.");
            Assert.That(logs, Is.GreaterThanOrEqualTo(3), "The seeded logs were not pruned.");
            Assert.That(await db.CountAdminLogs(roundId), Is.Zero, "Logs survived a future cutoff.");
        }
    }

    /// <summary>
    /// A cutoff in the past must remove nothing, proving the delete is not unconditional.
    /// </summary>
    [Test]
    public async Task PastCutoffPrunesNothing()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        var roundId = await SeedRoundAsync(3, "PastCutoff");

        var (rounds, logs) = await db.PruneAdminLogsAsync(
            DateTime.UtcNow.AddDays(-1), excludeRoundId: 0, batchSize: 25);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rounds, Is.Zero, "A past cutoff pruned rounds.");
            Assert.That(logs, Is.Zero, "A past cutoff pruned logs.");
            Assert.That(await db.CountAdminLogs(roundId), Is.EqualTo(3), "Logs were lost to a past cutoff.");
        }
    }

    /// <summary>
    /// The batch size must not cap the total, or a backlog larger than one batch never drains.
    /// </summary>
    /// <remarks>
    /// This is the regression test for the cursor in <c>PruneAdminLogsAsync</c>. Because round rows
    /// are never deleted, a loop without a cursor re-selects the same rounds on every pass, deletes
    /// nothing, and hangs.
    /// </remarks>
    [Test]
    public async Task BatchSizeDoesNotCapTheTotal()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        // Three rounds, each with one log, drained one round per statement.
        var roundIds = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            roundIds.Add(await SeedRoundAsync(1, $"Batch{i}"));
        }

        var (_, logs) = await db.PruneAdminLogsAsync(
            DateTime.UtcNow.AddDays(1), excludeRoundId: 0, batchSize: 1);

        Assert.That(logs, Is.GreaterThanOrEqualTo(3),
            "The sweep stopped after one batch instead of draining the backlog.");

        foreach (var id in roundIds)
        {
            Assert.That(await db.CountAdminLogs(id), Is.Zero, $"Round {id} was left behind.");
        }
    }

    /// <summary>
    /// The excluded round must survive, even when it falls inside the retention window.
    /// </summary>
    [Test]
    public async Task ExcludedRoundIsNeverPruned()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        var keep = await SeedRoundAsync(2, "Keep");
        var drop = await SeedRoundAsync(2, "Drop");

        await db.PruneAdminLogsAsync(DateTime.UtcNow.AddDays(1), excludeRoundId: keep, batchSize: 25);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await db.CountAdminLogs(keep), Is.EqualTo(2), "The excluded round was pruned.");
            Assert.That(await db.CountAdminLogs(drop), Is.Zero, "The included round survived.");
        }
    }

    /// <summary>
    /// A sweep must succeed when the logs being removed have player rows attached.
    /// </summary>
    /// <remarks>
    /// <c>admin_log_player</c> has a composite foreign key onto <c>admin_log</c>, so deleting the
    /// parent rows without clearing the children first would fail on a database that enforces
    /// foreign keys. The implementation deletes the player rows explicitly, and this test proves
    /// the ordering is right by seeding exactly that shape.
    /// </remarks>
    [Test]
    public async Task PruneSucceedsWhenLogsReferencePlayers()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        var roundId = await SeedRoundAsync(1, "PlayerRows");

        // A log referencing a player, which produces an admin_log_player row.
        var userId = new NetUserId(Guid.NewGuid());
        await db.UpdatePlayerRecordAsync(userId, "PrunePlayer", IPAddress.Loopback, null);

        await db.AddAdminLogs(
        [
            new AdminLog
            {
                Id = 99,
                RoundId = roundId,
                Type = LogType.Unknown,
                Impact = LogImpact.Low,
                Date = DateTime.UtcNow,
                Message = "player log",
                Json = JsonDocument.Parse("{}"),
                Players = new List<AdminLogPlayer>
                {
                    new() { RoundId = roundId, LogId = 99, PlayerUserId = userId.UserId },
                },
            },
        ]);

        Assert.DoesNotThrowAsync(async () =>
            await db.PruneAdminLogsAsync(DateTime.UtcNow.AddDays(1), excludeRoundId: 0, batchSize: 25));

        Assert.That(await db.CountAdminLogs(roundId), Is.Zero, "The seeded logs were not pruned.");
    }

    /// <summary>
    /// The dry run has to agree with what the real sweep does.
    /// </summary>
    [Test]
    public async Task CountMatchesWhatPruneDeletes()
    {
        var db = Pair.Server.ResolveDependency<IServerDbManager>();

        await SeedRoundAsync(4, "Count");

        var cutoff = DateTime.UtcNow.AddDays(1);

        var counted = await db.CountPrunableAdminLogsAsync(cutoff, excludeRoundId: 0);
        var pruned = await db.PruneAdminLogsAsync(cutoff, excludeRoundId: 0, batchSize: 25);

        Assert.That(pruned.Logs, Is.EqualTo(counted.Logs),
            "The dry run and the sweep disagree about how many logs would be deleted.");

        Assert.That(pruned.Rounds, Is.EqualTo(counted.Rounds),
            "The dry run and the sweep disagree about how many rounds would be touched.");
    }

    /// <summary>
    /// Every pruning cvar must be server-only and archived, so it survives a restart and never leaks
    /// to clients.
    /// </summary>
    [Test]
    public void AllPruningCVarsAreServerOnlyAndArchived()
    {
        CVarDef[] cvars =
        [
            QVars.LogPruningEnabled,
            QVars.LogPruningAdminLogDays,
            QVars.LogPruningIntervalHours,
            QVars.LogPruningBatchSize,
        ];

        foreach (var cvar in cvars)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cvar.Flags & CVar.SERVERONLY, Is.Not.EqualTo(CVar.NONE),
                    $"{cvar.Name} must be SERVERONLY.");

                Assert.That(cvar.Flags & CVar.ARCHIVE, Is.Not.EqualTo(CVar.NONE),
                    $"{cvar.Name} must be ARCHIVE, or servers forget their retention settings on restart.");

                Assert.That(cvar.Name, Does.StartWith("logs.prune_"),
                    $"{cvar.Name} should live under the logs.prune_* namespace.");
            }
        }
    }

    /// <summary>
    /// The command must be registered and gated on the server flag, and every string it prints must
    /// exist in the locale files.
    /// </summary>
    /// <remarks>
    /// The command is reachable from any client with the server flag, so a typo in a Fluent key would
    /// surface as a raw key name in the middle of a destructive operation.
    /// </remarks>
    [Test]
    public async Task CommandIsRegisteredWithServerFlagAndLocalized()
    {
        var server = Pair.Server;
        var consoleHost = server.ResolveDependency<IConsoleHost>();

        await server.WaitAssertion(() =>
        {
            Assert.That(consoleHost.AvailableCommands.TryGetValue("prunelogs", out var command), Is.True,
                "prunelogs is not registered on the server.");

            var attr = command!.GetType().GetCustomAttribute<AdminCommandAttribute>();
            Assert.That(attr, Is.Not.Null, "prunelogs is not an admin command.");
            Assert.That(attr!.Flags, Is.EqualTo(AdminFlags.Server),
                "prunelogs must require the Server flag; it deletes moderation history.");

            // Every key the command can print must resolve, or the admin sees a raw key.
            // Loc is thread-local, so this has to happen on the server thread too.
            string[] keys =
            [
                "cmd-prunelogs-usage",
                "cmd-prunelogs-dry-run",
                "cmd-prunelogs-confirm-hint",
                "cmd-prunelogs-done",
                "cmd-prunelogs-busy",
                "cmd-prunelogs-no-days",
                "cmd-prunelogs-bad-days",
                "cmd-prunelogs-hint",
                "cmd-prunelogs-hint-days",
            ];

            foreach (var key in keys)
            {
                var value = Loc.GetString(key);
                Assert.That(value, Is.Not.EqualTo(key), $"Locale key {key} is missing.");
            }
        });
    }

    /// <summary>
    /// Shipping with pruning armed would delete player data on a server's first boot after a merge.
    /// </summary>
    [Test]
    public void DefaultsAreInert()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(QVars.LogPruningEnabled.DefaultValue, Is.False,
                "Pruning must ship disabled; it destroys moderation history irreversibly.");

            Assert.That(QVars.LogPruningAdminLogDays.DefaultValue, Is.Zero,
                "Zero retention days must mean 'keep everything', not 'delete everything'.");

            Assert.That(QVars.LogPruningBatchSize.DefaultValue, Is.GreaterThan(0),
                "A non-positive batch size would make the sweep loop forever.");

            Assert.That(QVars.LogPruningIntervalHours.DefaultValue, Is.GreaterThan(0f),
                "A non-positive interval would sweep on every tick.");
        }
    }
}
