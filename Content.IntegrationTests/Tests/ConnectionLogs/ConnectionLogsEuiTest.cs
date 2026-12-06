using System.Collections.Immutable;
using System.Net;
using Content.IntegrationTests.Fixtures;
using Content.Server._Qippe.ConnectionLogs;
using Content.Server.Database;
using Content.Shared.Database;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests.ConnectionLogs;

/// <summary>
/// Covers the mapping from database rows to what the admin window is allowed to show.
/// </summary>
[TestFixture]
[TestOf(typeof(ConnectionLogsEui))]
public sealed class ConnectionLogsEuiTest : GameTest
{
    private static ConnectionLogRecord MakeRecord()
    {
        return new ConnectionLogRecord(
            7,
            new NetUserId(Guid.NewGuid()),
            "Urist",
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            IPAddress.Parse("203.0.113.9"),
            new TypedHwid { Hwid = [1, 2, 3], Type = HwidType.Modern },
            ConnectionDenyReason.Ban,
            1,
            "Test Server",
            0.5f,
            []);
    }

    /// <summary>
    /// Without the PII flag the identifying fields must be gone before the state is ever sent.
    /// </summary>
    [Test]
    public void AddressAndHwidAreStrippedWithoutPii()
    {
        var shared = ConnectionLogsEui.ToShared(MakeRecord(), includePii: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shared.Address, Is.Null);
            Assert.That(shared.Hwid, Is.Null);

            // Everything that is not identifying still has to survive, or the window is useless.
            Assert.That(shared.UserName, Is.EqualTo("Urist"));
            Assert.That(shared.Denied, Is.EqualTo(ConnectionDenyReason.Ban));
            Assert.That(shared.ServerName, Is.EqualTo("Test Server"));
        }
    }

    [Test]
    public void AddressAndHwidAreIncludedWithPii()
    {
        var shared = ConnectionLogsEui.ToShared(MakeRecord(), includePii: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shared.Address, Is.EqualTo("203.0.113.9"));
            Assert.That(shared.Hwid, Is.Not.Null.And.Not.Empty);
        }
    }

    /// <summary>
    /// A null hardware id is normal for connections that never supplied one, and must not throw.
    /// </summary>
    [Test]
    public void MissingHwidDoesNotThrow()
    {
        var record = MakeRecord() with { HwId = null };

        var shared = ConnectionLogsEui.ToShared(record, includePii: true);

        Assert.That(shared.Hwid, Is.Null);
    }

    /// <summary>
    /// An allowed connection has no denial reason, which the window renders as "allowed".
    /// </summary>
    [Test]
    public void AllowedConnectionHasNoDenialReason()
    {
        var record = MakeRecord() with { Denied = null };

        var shared = ConnectionLogsEui.ToShared(record, includePii: false);

        Assert.That(shared.Denied, Is.Null);
    }
}
