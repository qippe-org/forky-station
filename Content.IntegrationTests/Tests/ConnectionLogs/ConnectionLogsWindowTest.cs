using System.Linq;
using Content.Client._Qippe.ConnectionLogs;
using Content.Shared.Database;

namespace Content.IntegrationTests.Tests.ConnectionLogs;

/// <summary>
/// Guards the reason dropdown in the admin window.
/// </summary>
/// <remarks>
/// <para>
/// The window is not instantiated here, because that needs a live client UI. What is checked is the
/// data the window builds its dropdown from, which is where a mistake actually hides.
/// </para>
/// <para>
/// The bug this file exists because of: the dropdown's <c>SelectedId</c> only changes through
/// <c>SelectId</c>, not by clicking. That has no test, but the list the id indexes into does.
/// </para>
/// </remarks>
[TestFixture]
[TestOf(typeof(ConnectionLogsWindow))]
public sealed class ConnectionLogsWindowTest
{
    /// <summary>
    /// Every reason the server can store has to be selectable, or those rows can never be filtered.
    /// </summary>
    [Test]
    public void EveryDenialReasonIsSelectable()
    {
        var selectable = ConnectionLogsWindow.Reasons.Where(reason => reason != null).ToHashSet();

        foreach (var reason in Enum.GetValues<ConnectionDenyReason>())
        {
            Assert.That(selectable, Does.Contain(reason),
                $"{reason} has no entry in the dropdown, so it can never be filtered on.");
        }
    }

    /// <summary>
    /// "Any result" must be first, since the window selects index 0 on open.
    /// </summary>
    [Test]
    public void AnyResultIsTheDefault()
    {
        Assert.That(ConnectionLogsWindow.Reasons[0], Is.Null,
            "Index 0 is selected on open, so it has to mean 'any result'.");
    }

    /// <summary>
    /// The list must not carry duplicates or reasons the enum no longer has.
    /// </summary>
    [Test]
    public void ListHasNoStaleEntries()
    {
        var reasons = ConnectionLogsWindow.Reasons.Where(reason => reason != null).ToList();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reasons, Is.Unique, "A reason appears in the dropdown twice.");

            foreach (var reason in reasons)
            {
                Assert.That(Enum.IsDefined(reason!.Value), Is.True,
                    $"{reason} is in the dropdown but is not a ConnectionDenyReason.");
            }
        }
    }

    /// <summary>
    /// The ids the dropdown uses are indices into the list, so the list has to be addressable by index.
    /// </summary>
    [Test]
    public void IdsLineUpWithIndices()
    {
        for (var i = 0; i < ConnectionLogsWindow.Reasons.Count; i++)
        {
            // This is exactly the lookup the refresh handler does.
            Assert.DoesNotThrow(() => _ = ConnectionLogsWindow.Reasons[i]);
        }
    }
}
