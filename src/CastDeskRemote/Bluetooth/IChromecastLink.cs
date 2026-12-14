namespace CastDeskRemote;

public enum RemoteLinkState
{
    Off,
    Starting,
    Advertising,
    Connected,
    Failed,
}

public interface IChromecastLink : IDisposable
{
    RemoteLinkState State { get; }
    string Detail { get; }
    string PcName { get; }
    string DiscoveryName { get; }
    IReadOnlyList<string> Hosts { get; }

    event EventHandler? Changed;
    event EventHandler<string>? Logged;

    Task ProbeAsync();
    Task StartAsync(bool requireEncryption);
    Task StopAsync();
    void Shutdown();

    Task KeyboardDownAsync(byte modifiers, byte usage);
    Task KeyboardUpAsync();
    Task ConsumerDownAsync(string button);
    Task ConsumerUpAsync();
}
