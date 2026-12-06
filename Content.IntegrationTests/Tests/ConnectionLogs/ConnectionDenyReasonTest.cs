using System.Linq;
using Content.Shared.Database;

namespace Content.IntegrationTests.Tests.ConnectionLogs;

/// <summary>
/// Guards the connection denial reason enum.
/// </summary>
/// <remarks>
/// The numeric values are written to the database and read back by external tools such as
/// SS14.Admin. Changing one silently reinterprets every stored row, so pin them here.
/// </remarks>
[TestFixture]
[TestOf(typeof(ConnectionDenyReason))]
public sealed class ConnectionDenyReasonTest
{
    [Test]
    public void NumericValuesAreStable()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That((byte) ConnectionDenyReason.Ban, Is.EqualTo(0));
            Assert.That((byte) ConnectionDenyReason.Whitelist, Is.EqualTo(1));
            Assert.That((byte) ConnectionDenyReason.Full, Is.EqualTo(2));
            Assert.That((byte) ConnectionDenyReason.Panic, Is.EqualTo(3));
            Assert.That((byte) ConnectionDenyReason.BabyJail, Is.EqualTo(4));
            Assert.That((byte) ConnectionDenyReason.IPChecks, Is.EqualTo(5));
            Assert.That((byte) ConnectionDenyReason.NoHwid, Is.EqualTo(6));
        }
    }

    [Test]
    public void ValuesAreUnique()
    {
        var values = Enum.GetValues<ConnectionDenyReason>().Select(reason => (byte) reason).ToArray();

        Assert.That(values, Is.Unique);
    }
}
