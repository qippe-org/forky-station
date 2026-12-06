using System.Linq;
using System.Net;
using Content.IntegrationTests.Fixtures;
using Content.Server.Database;
using Content.Shared.Database;
using Robust.Shared.Network;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.ConnectionLogs;

/// <summary>
/// Covers the read query behind the admin window, the HTTP endpoint and the command.
/// </summary>
[TestFixture]
[TestOf(typeof(IServerDbManager))]
public sealed class ConnectionLogQueryTest : GameTest
{
    /// <summary>
    /// Writes one connection log row and returns the id of the server it belongs to.
    /// </summary>
    private async Task<int> AddLogAsync(
        RobustIntegrationTest.ServerIntegrationInstance server,
        IServerDbManager db,
        NetUserId userId,
        string name,
        ConnectionDenyReason? denied)
    {
        // Resolved the same way ConnectionManager does it, so the foreign key is always valid.
        var serverId = (await server.ResolveDependency<ServerDbEntryManager>().ServerEntity).Id;

        await db.AddConnectionLogAsync(userId, name, IPAddress.Loopback, null, 0f, denied, serverId);

        return serverId;
    }

    /// <summary>
    /// The denial filter has to actually narrow the result.
    /// </summary>
    /// <remarks>
    /// This is the server half of the reason filter. The client half is
    /// <c>ConnectionLogsWindow</c> remembering the dropdown selection; if either end drops the
    /// value, the window shows every attempt no matter what the admin picked.
    /// </remarks>
    [Test]
    public async Task DenialFilterNarrowsTheResult()
    {
        var server = Pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var userId = new NetUserId(Guid.NewGuid());

        // One attempt per reason plus one allowed, so every reason can be filtered on independently.
        foreach (var reason in Enum.GetValues<ConnectionDenyReason>())
        {
            await AddLogAsync(server, db, userId, "FilterTest", reason);
        }

        await AddLogAsync(server, db, userId, "FilterTest", null);

        var all = await db.GetConnectionLogsAsync(new ConnectionLogQuery { UserNameContains = "FilterTest" });
        Assert.That(all, Has.Count.EqualTo(Enum.GetValues<ConnectionDenyReason>().Length + 1),
            "Setup did not write the expected rows.");

        foreach (var reason in Enum.GetValues<ConnectionDenyReason>())
        {
            var filtered = await db.GetConnectionLogsAsync(new ConnectionLogQuery
            {
                UserNameContains = "FilterTest",
                Denied = reason,
            });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(filtered, Is.Not.Empty, $"Filtering on {reason} returned nothing.");
                Assert.That(filtered.All(log => log.Denied == reason), Is.True,
                    $"Filtering on {reason} returned a different reason.");
            }
        }
    }

    /// <summary>
    /// A filter for one reason must not match a different one.
    /// </summary>
    [Test]
    public async Task FilterDoesNotLeakOtherReasons()
    {
        var server = Pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var userId = new NetUserId(Guid.NewGuid());

        await AddLogAsync(server, db, userId, "AllowedOnlyTest", ConnectionDenyReason.Ban);

        var banned = await db.GetConnectionLogsAsync(new ConnectionLogQuery
        {
            UserNameContains = "AllowedOnlyTest",
            Denied = ConnectionDenyReason.Ban,
        });

        var full = await db.GetConnectionLogsAsync(new ConnectionLogQuery
        {
            UserNameContains = "AllowedOnlyTest",
            Denied = ConnectionDenyReason.Full,
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(banned, Has.Count.EqualTo(1));
            Assert.That(full, Is.Empty);
        }
    }

    /// <summary>
    /// The limit has to be honoured, and a silly limit must not throw.
    /// </summary>
    [Test]
    public async Task LimitIsApplied()
    {
        var server = Pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var userId = new NetUserId(Guid.NewGuid());

        for (var i = 0; i < 5; i++)
        {
            await AddLogAsync(server, db, userId, "LimitTest", null);
        }

        var two = await db.GetConnectionLogsAsync(new ConnectionLogQuery
        {
            UserNameContains = "LimitTest",
            Limit = 2,
        });

        var zero = await db.GetConnectionLogsAsync(new ConnectionLogQuery
        {
            UserNameContains = "LimitTest",
            Limit = 0,
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(two, Has.Count.EqualTo(2));
            // A limit below one is clamped, not turned into an unbounded read.
            Assert.That(zero, Has.Count.EqualTo(1));
        }
    }

    /// <summary>
    /// Times come back as UTC even though sqlite stores them without a kind.
    /// </summary>
    [Test]
    public async Task TimesComeBackAsUtc()
    {
        var server = Pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var userId = new NetUserId(Guid.NewGuid());

        await AddLogAsync(server, db, userId, "KindTest", null);

        var logs = await db.GetConnectionLogsAsync(new ConnectionLogQuery { UserNameContains = "KindTest" });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(logs, Is.Not.Empty);
            Assert.That(logs.All(log => log.Time.Kind == DateTimeKind.Utc), Is.True,
                "Times must be tagged UTC or the window shows them in the wrong timezone.");
        }
    }
}
