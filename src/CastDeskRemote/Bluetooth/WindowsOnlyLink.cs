using CastDeskRemote.Core;

namespace CastDeskRemote;

/// <summary>
/// Used when the project is built for a machine that cannot host the Windows Bluetooth stack.
/// The published CastDeskRemote.exe is the Windows build and does not include this type.
/// </summary>
public sealed class WindowsOnlyLink : IChromecastLink
{
    private const string Message =
        "This copy has no Windows Bluetooth stack. Run CastDeskRemote.exe on Windows 10 version 21H2 or Windows 11.";

    public RemoteLinkState State { get; private set; } = RemoteLinkState.Off;
    public string Detail { get; private set; } = Message;
    public string PcName { get; } = Environment.MachineName;
    public string DiscoveryName { get; } = RemoteAdvertisement.LocalName;
    public IReadOnlyList<string> Hosts { get; private set; } = [];

    public event EventHandler? Changed;
    public event EventHandler<string>? Logged;

    public Task ProbeAsync()
    {
        Detail = Message;
        Logged?.Invoke(this, Message);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task StartAsync(bool requireEncryption)
    {
        State = RemoteLinkState.Failed;
        Detail = Message;
        Logged?.Invoke(this, Message);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        State = RemoteLinkState.Off;
        Detail = "Remote is off.";
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public void Shutdown()
    {
    }

    public Task KeyboardDownAsync(byte modifiers, byte usage) => Task.CompletedTask;
    public Task KeyboardUpAsync() => Task.CompletedTask;
    public Task ConsumerDownAsync(string button) => Task.CompletedTask;
    public Task ConsumerUpAsync() => Task.CompletedTask;

    public void Dispose() => Shutdown();
}
