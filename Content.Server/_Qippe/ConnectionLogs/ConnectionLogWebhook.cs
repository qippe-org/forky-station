using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using Content.Server.Discord;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Server;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Server._Qippe.ConnectionLogs;

/// <summary>
/// Relays connection attempts to a Discord webhook as a batched embed.
/// </summary>
/// <remarks>
/// <para>
/// Rejected attempts never produce a session, so this cannot listen to the player manager the way
/// <see cref="Content.Server.Administration.Managers.WatchlistWebhookManager"/> does. Instead
/// <see cref="Content.Server.Connection.ConnectionManager"/> reports every attempt here after it
/// has been written to the database.
/// </para>
/// <para>
/// Attempts arrive on the connection thread. They are queued and flushed from <see cref="Update"/>
/// on the main thread, so nothing here blocks or awaits on the connection path.
/// </para>
/// <para>
/// Addresses and hardware ids are deliberately left out of the embed. A Discord channel is a much
/// wider audience than the in game admin window, and player addresses do not belong in one.
/// </para>
/// </remarks>
public sealed partial class ConnectionLogWebhook : IPostInjectInit
{
    // Same palette the other admin webhooks use, so a channel showing several reads consistently.
    private const int ColorAllowed = 2353993;  // #23EB49
    private const int ColorFull = 15844367;    // #F1C40F
    private const int ColorDenied = 13438992;  // #CD1010

    /// <summary>
    /// How many attempts to send in a single message before starting a new one.
    /// </summary>
    /// <remarks>
    /// Discord caps message content at 2000 characters, so a long batch has to be split.
    /// </remarks>
    private const int MaxEntriesPerMessage = 20;

    [Dependency] private DiscordWebhook _discord = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IBaseServer _baseServer = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private ILogManager _log = default!;

    private ISawmill _sawmill = default!;

    private string _webhookUrl = string.Empty;
    private bool _denialsOnly = true;
    private TimeSpan _bufferTime;
    private TimeSpan? _bufferStartTime;

    // Filled from the connection thread, drained from the main thread.
    private readonly ConcurrentQueue<ConnectionAttempt> _pending = new();

    /// <summary>
    /// True when a webhook url is configured, so callers can skip the work of reporting an attempt.
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_webhookUrl);

    void IPostInjectInit.PostInject()
    {
        _sawmill = _log.GetSawmill("connections");
    }

    /// <summary>
    /// Subscribes to the webhook cvars.
    /// </summary>
    /// <remarks>
    /// This cannot happen in <see cref="IPostInjectInit.PostInject"/>: dependencies are injected
    /// while the IoC graph is being built, which is before the configuration manager has loaded any
    /// cvar definitions. Subscribing there throws for the not-yet-registered cvar.
    /// </remarks>
    public void Initialize()
    {
        _cfg.OnValueChanged(CCVars.DiscordConnectionLogWebhook, SetWebhookUrl, true);
        _cfg.OnValueChanged(CCVars.DiscordConnectionLogDenialsOnly, SetDenialsOnly, true);
        _cfg.OnValueChanged(CCVars.DiscordConnectionLogBufferTime, SetBufferTime, true);
    }

    private void SetWebhookUrl(string url)
    {
        _webhookUrl = url;
    }

    private void SetDenialsOnly(bool denialsOnly)
    {
        _denialsOnly = denialsOnly;
    }

    private void SetBufferTime(float seconds)
    {
        _bufferTime = TimeSpan.FromSeconds(seconds);
    }

    /// <summary>
    /// Queues a connection attempt for the next flush.
    /// </summary>
    /// <remarks>
    /// Safe to call from the connection thread. Never throws and never blocks, and never sends
    /// anything itself: the actual webhook call only ever happens from <see cref="Update"/> on the
    /// main thread. A buffer time of zero just means the queue is drained on the next tick.
    /// </remarks>
    public void ReportConnectionAttempt(string userName, ConnectionDenyReason? denied)
    {
        if (!IsConfigured)
            return;

        // A successful connection is the common case and the least interesting one.
        if (_denialsOnly && denied is null)
            return;

        _pending.Enqueue(new ConnectionAttempt(userName, denied, DateTime.UtcNow));

        _bufferStartTime ??= _gameTiming.RealTime;
    }

    /// <summary>
    /// Sends the buffered attempts once the buffer window has elapsed.
    /// </summary>
    public void Update()
    {
        if (_bufferStartTime == null || _gameTiming.RealTime <= _bufferStartTime + _bufferTime)
            return;

        _bufferStartTime = null;
        Flush();
    }

    /// <summary>
    /// Drains the queue and sends whatever is waiting.
    /// </summary>
    private void Flush()
    {
        var batch = new List<ConnectionAttempt>();
        while (_pending.TryDequeue(out var attempt))
        {
            batch.Add(attempt);
        }

        if (batch.Count == 0)
            return;

        foreach (var chunk in batch.Chunk(MaxEntriesPerMessage))
        {
            Send(chunk);
        }
    }

    /// <summary>
    /// Builds the embed for a batch of attempts.
    /// </summary>
    /// <remarks>
    /// Kept separate from sending so the contents can be checked without touching the network.
    /// </remarks>
    public WebhookPayload BuildPayload(IReadOnlyList<ConnectionAttempt> batch)
    {
        var denials = batch.Count(attempt => attempt.Denied != null);

        var description = new StringBuilder();
        foreach (var attempt in batch)
        {
            if (description.Length > 0)
                description.Append('\n');

            description.Append(Loc.GetString("connection-log-webhook-entry",
                ("player", attempt.UserName),
                ("result", DescribeResult(attempt.Denied)),
                ("time", attempt.Time.ToString("HH:mm:ss"))));
        }

        return new WebhookPayload
        {
            Username = Loc.GetString("connection-log-webhook-username"),
            Embeds =
            [
                new()
                {
                    Title = Loc.GetString("connection-log-webhook-title",
                        ("count", batch.Count),
                        ("denials", denials)),
                    Description = description.ToString(),
                    Color = GetColor(batch),
                    Footer = new WebhookEmbedFooter
                    {
                        Text = Loc.GetString("connection-log-webhook-footer",
                            ("serverName", _baseServer.ServerName)),
                    },
                },
            ],
        };
    }

    /// <summary>
    /// Describes why an attempt was rejected, or that it was allowed.
    /// </summary>
    public static string DescribeResult(ConnectionDenyReason? denied)
    {
        return denied is { } reason
            ? Loc.GetString($"connection-log-webhook-denied-{reason.ToString().ToLowerInvariant()}")
            : Loc.GetString("connection-log-webhook-allowed");
    }

    /// <summary>
    /// Colours the embed by the worst thing in the batch, so a ban is never hidden by an allow.
    /// </summary>
    public static int GetColor(IReadOnlyList<ConnectionAttempt> batch)
    {
        if (batch.Any(attempt => attempt.Denied is ConnectionDenyReason.Ban or ConnectionDenyReason.Whitelist))
            return ColorDenied;

        return batch.Any(attempt => attempt.Denied != null) ? ColorFull : ColorAllowed;
    }

    private async void Send(IReadOnlyList<ConnectionAttempt> batch)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_webhookUrl))
                return;

            if (await _discord.GetWebhook(_webhookUrl) is not { } data)
                return;

            await _discord.CreateMessage(data.ToIdentifier(), BuildPayload(batch));
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error while sending connection log webhook to Discord:\n{e}");
        }
    }

    /// <summary>
    /// A single connection attempt waiting to be relayed.
    /// </summary>
    public readonly record struct ConnectionAttempt(string UserName, ConnectionDenyReason? Denied, DateTime Time);
}
