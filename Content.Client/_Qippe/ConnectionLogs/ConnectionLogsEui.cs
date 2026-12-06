using Content.Client.Eui;
using Content.Shared._Qippe.ConnectionLogs;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._Qippe.ConnectionLogs;

/// <summary>
/// Client half of the admin connection log window.
/// </summary>
/// <remarks>
/// Resolved by name through the reflection manager, so the class name has to match
/// <see cref="Content.Server._Qippe.ConnectionLogs.ConnectionLogsEui"/>.
/// </remarks>
[UsedImplicitly]
public sealed class ConnectionLogsEui : BaseEui
{
    private readonly ConnectionLogsWindow _window;

    public ConnectionLogsEui()
    {
        _window = new ConnectionLogsWindow();

        _window.RefreshPressed += request => SendMessage(request);
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
    }

    public override void Opened()
    {
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not ConnectionLogsEuiState s)
            return;

        _window.SetLogs(s);
    }
}
