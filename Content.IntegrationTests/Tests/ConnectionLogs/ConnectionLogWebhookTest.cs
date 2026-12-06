using Content.IntegrationTests.Fixtures;
using Content.Server._Qippe.ConnectionLogs;
using Content.Shared.Database;
using Robust.Shared.Localization;

namespace Content.IntegrationTests.Tests.ConnectionLogs;

/// <summary>
/// Covers the Discord embeds sent for connection attempts.
/// </summary>
/// <remarks>
/// Only the payload is checked, not delivery, so these run without a webhook or any network access.
/// </remarks>
[TestFixture]
[TestOf(typeof(ConnectionLogWebhook))]
public sealed class ConnectionLogWebhookTest : GameTest
{
    private static ConnectionLogWebhook.ConnectionAttempt MakeAttempt(
        ConnectionDenyReason? denied,
        string name = "Urist")
    {
        return new ConnectionLogWebhook.ConnectionAttempt(name, denied, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
    }

    [Test]
    public async Task AllowedAttemptIsDescribed()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            var payload = webhook.BuildPayload([MakeAttempt(null)]);
            var embed = payload.Embeds![0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(embed.Description, Does.Contain("Urist"));
                Assert.That(embed.Description, Does.Contain(Loc.GetString("connection-log-webhook-allowed")));
                Assert.That(embed.Fields, Is.Null);
            }
        });
    }

    [Test]
    public async Task DeniedAttemptIsDescribedWithItsReason()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            var embed = webhook.BuildPayload([MakeAttempt(ConnectionDenyReason.Ban)]).Embeds![0];

            Assert.That(embed.Description,
                Does.Contain(Loc.GetString("connection-log-webhook-denied-ban")));
        });
    }

    /// <summary>
    /// A ban in the batch must never be hidden behind a colour that reads as harmless.
    /// </summary>
    [Test]
    public async Task BatchColourReflectsTheWorstOutcome()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            var allowedOnly = ConnectionLogWebhook.GetColor([MakeAttempt(null)]);
            var withBan = ConnectionLogWebhook.GetColor([MakeAttempt(null), MakeAttempt(ConnectionDenyReason.Ban)]);
            var withFull = ConnectionLogWebhook.GetColor([MakeAttempt(null), MakeAttempt(ConnectionDenyReason.Full)]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(withBan, Is.Not.EqualTo(allowedOnly));
                Assert.That(withFull, Is.Not.EqualTo(allowedOnly));
                Assert.That(withBan, Is.Not.EqualTo(withFull));
            }
        });
    }

    [Test]
    public async Task TitleCountsTheBatchAndTheDenials()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            var embed = webhook.BuildPayload(
            [
                MakeAttempt(null),
                MakeAttempt(ConnectionDenyReason.Ban),
                MakeAttempt(ConnectionDenyReason.Full),
            ]).Embeds![0];

            // The two counts have to be the batch size and the denied subset, not both the same.
            Assert.That(embed.Title, Does.Contain("3"));
            Assert.That(embed.Title, Does.Contain("2"));
        });
    }

    /// <summary>
    /// Addresses must never reach a Discord channel, which is a far wider audience than in game.
    /// </summary>
    [Test]
    public async Task EmbedNeverContainsPlayerAddresses()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            var embed = webhook.BuildPayload([MakeAttempt(ConnectionDenyReason.Ban)]).Embeds![0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(embed.Description, Does.Not.Contain("127.0.0.1"));
                Assert.That(embed.Description, Does.Not.Contain("hwid"));
                Assert.That(embed.Footer!.Value.Text, Does.Not.Contain("127.0.0.1"));
            }
        });
    }

    /// <summary>
    /// A missing locale string comes back as the raw message id, so check the embeds are really localized.
    /// </summary>
    [Test]
    public async Task EveryReasonIsLocalized()
    {
        var server = Pair.Server;
        var webhook = server.ResolveDependency<ConnectionLogWebhook>();

        await server.WaitAssertion(() =>
        {
            foreach (var reason in Enum.GetValues<ConnectionDenyReason>())
            {
                var embed = webhook.BuildPayload([MakeAttempt(reason)]).Embeds![0];

                using (Assert.EnterMultipleScope())
                {
                    // Fallbacks return the message id itself, which always looks like this.
                    // The description starts with the entry time, so only search inside it.
                    Assert.That(embed.Title, Does.Not.StartWith("connection-log-webhook"),
                        $"Title for {reason} is not localized.");
                    Assert.That(embed.Description, Does.Not.Contain("connection-log-webhook"),
                        $"Description for {reason} is not localized.");
                    Assert.That(embed.Footer!.Value.Text, Does.Not.StartWith("connection-log-webhook"),
                        "Footer is not localized.");
                }
            }
        });
    }
}
