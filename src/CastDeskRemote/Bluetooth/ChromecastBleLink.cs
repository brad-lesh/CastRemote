using System.Runtime.Versioning;
using CastDeskRemote.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;
using Windows.Security.Cryptography;
using Windows.Storage.Streams;

namespace CastDeskRemote;

/// <summary>
/// Advertises this PC as a BLE HID peripheral. The Chromecast is the central and
/// connects the way it connects the white remote. Windows reserves the Device
/// Information service, so the Google vendor id cannot be published; Google TV
/// classifies the PC from the Appearance value 0x0180 (generic remote control).
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public sealed class ChromecastBleLink : IChromecastLink
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _send = new(1, 1);
    private string[] _hosts = [];
    private string _advertisingDetail = "Waiting for the Chromecast.";
    private volatile byte[] _keyboardReport = HidReports.KeyboardRelease();
    private volatile byte[] _consumerReport = HidReports.ConsumerRelease();
    private GattProtectionLevel _protection = GattProtectionLevel.EncryptionRequired;
    private bool _serviceCreated;
    private bool? _createdWithEncryption;
    private bool _advertising;
    private bool _advHooked;
    private bool _warnedNoSubscriber;
    private int _busy;
    private int _resolveGeneration;
    private int _startGeneration;
    private BluetoothError _advError = BluetoothError.Success;
    private TaskCompletionSource<bool>? _advertisingStarted;
    private GattServiceProvider? _provider;
    private GattLocalCharacteristic? _keyboard;
    private GattLocalCharacteristic? _consumer;
    private BluetoothLEAdvertisementPublisher? _appearance;
    private byte _protocolMode = HidDescriptor.ReportProtocol;

    public RemoteLinkState State { get; private set; } = RemoteLinkState.Off;
    public string Detail { get; private set; } = "Remote is off.";
    public string PcName { get; } = Environment.MachineName;
    public string DiscoveryName { get; } = RemoteAdvertisement.LocalName;

    public IReadOnlyList<string> Hosts
    {
        get
        {
            lock (_gate)
                return _hosts.ToArray();
        }
    }

    public event EventHandler? Changed;
    public event EventHandler<string>? Logged;

    public async Task ProbeAsync()
    {
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            if (adapter is null)
            {
                Fail("No Bluetooth adapter is available. Turn Bluetooth on and open the app again.");
                return;
            }

            Log($"Adapter: low energy {OnOff(adapter.IsLowEnergySupported)}, peripheral role {OnOff(adapter.IsPeripheralRoleSupported)}.");
            if (!adapter.IsLowEnergySupported || !adapter.IsPeripheralRoleSupported)
            {
                Fail("This Bluetooth adapter cannot act as a Low Energy peripheral, so the Chromecast cannot see it as a remote. A different adapter that supports the peripheral role is required.");
                return;
            }

            var off = await BluetoothRadioIsOffAsync();
            if (off)
            {
                Fail("Bluetooth is turned off. Turn it on in Windows Settings and try again.");
                return;
            }

            var ready = $"Bluetooth is ready. On Searching for accessories, look for {DiscoveryName}.";
            Log(ready);
            if (State is RemoteLinkState.Off or RemoteLinkState.Failed)
                SetState(RemoteLinkState.Off, ready);
        }
        catch (Exception ex)
        {
            Fail("Could not read the Bluetooth adapter. " + ex.Message);
        }
    }

    public async Task StartAsync(bool requireEncryption)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
            return;

        var generation = Interlocked.Increment(ref _startGeneration);
        try
        {
            SetState(RemoteLinkState.Starting, "Checking the Bluetooth adapter.");
            await EnsureRadioAsync();
            await EnsureServiceAsync(requireEncryption);
            HookAdvertising();
            _advertising = true;
            _advertisingStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            _provider!.StartAdvertising(new GattServiceProviderAdvertisingParameters
            {
                IsConnectable = true,
                IsDiscoverable = true,
            });

            if (_provider.AdvertisementStatus is GattServiceProviderAdvertisementStatus.Started
                or GattServiceProviderAdvertisementStatus.StartedWithoutAllAdvertisementData)
            {
                _advertisingStarted.TrySetResult(true);
            }

            var finished = await Task.WhenAny(_advertisingStarted.Task, Task.Delay(TimeSpan.FromSeconds(8)));
            if (finished != _advertisingStarted.Task)
            {
                throw new TimeoutException(
                    $"Bluetooth advertising did not start (status {_provider.AdvertisementStatus}, error {_advError}).");
            }

            if (generation != _startGeneration)
                return;

            StartAppearanceBroadcast();
            _advertisingDetail =
                $"Advertising as {DiscoveryName}. Leave the Chromecast on Searching for accessories.";
            Log(_advertisingDetail);
            if (requireEncryption)
            {
                Log("Encrypted pairing is on. Accept the Windows Bluetooth prompt if it appears. If the Chromecast never subscribes, close this app, turn encrypted pairing off, and start again.");
            }

            if (generation != _startGeneration)
            {
                try
                {
                    _appearance?.Stop();
                }
                catch (Exception stop)
                {
                    Log(stop.Message);
                }

                return;
            }

            PublishLinkState();
        }
        catch (Exception ex)
        {
            _advertising = false;
            try
            {
                _provider?.StopAdvertising();
            }
            catch (Exception stop)
            {
                Log(stop.Message);
            }

            Fail(ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public async Task StopAsync()
    {
        Interlocked.Increment(ref _startGeneration);
        _keyboardReport = HidReports.KeyboardRelease();
        _consumerReport = HidReports.ConsumerRelease();
        try
        {
            await NotifyAsync(_keyboard, _keyboardReport, quiet: true);
            await NotifyAsync(_consumer, _consumerReport, quiet: true);
        }
        catch (Exception ex)
        {
            Log(ex.Message);
        }

        _advertising = false;
        _warnedNoSubscriber = false;
        StopRadio();
        SetState(RemoteLinkState.Off, "Remote is off.");
        Log("Stopped advertising. The Chromecast can no longer see this PC as a remote.");
    }

    public void Shutdown() => StopRadio();

    public Task KeyboardDownAsync(byte modifiers, byte usage)
    {
        _keyboardReport = HidReports.Keyboard(modifiers, usage);
        return NotifyAsync(_keyboard, _keyboardReport, quiet: false);
    }

    public Task KeyboardUpAsync()
    {
        _keyboardReport = HidReports.KeyboardRelease();
        return NotifyAsync(_keyboard, _keyboardReport, quiet: true);
    }

    public Task ConsumerDownAsync(string button)
    {
        _consumerReport = HidReports.Consumer(button);
        return NotifyAsync(_consumer, _consumerReport, quiet: false);
    }

    public Task ConsumerUpAsync()
    {
        _consumerReport = HidReports.ConsumerRelease();
        return NotifyAsync(_consumer, _consumerReport, quiet: true);
    }

    public void Dispose() => Shutdown();

    private async Task EnsureRadioAsync()
    {
        var adapter = await BluetoothAdapter.GetDefaultAsync()
            ?? throw new InvalidOperationException("No Bluetooth adapter is available. Turn Bluetooth on and try again.");

        if (!adapter.IsLowEnergySupported || !adapter.IsPeripheralRoleSupported)
        {
            throw new InvalidOperationException(
                "This Bluetooth adapter cannot act as a Low Energy peripheral, so the Chromecast cannot see it as a remote.");
        }

        if (await BluetoothRadioIsOffAsync())
            throw new InvalidOperationException("Bluetooth is turned off. Turn it on in Windows Settings and try again.");
    }

    private async Task EnsureServiceAsync(bool requireEncryption)
    {
        if (_provider is not null && !_serviceCreated)
        {
            throw new InvalidOperationException(
                "The HID service was only partly created. Close Cast Desk Remote and open it again.");
        }

        if (_serviceCreated)
        {
            if (_createdWithEncryption != requireEncryption)
            {
                throw new InvalidOperationException(
                    "Pairing encryption was already chosen. Close Cast Desk Remote and open it again to change it.");
            }

            return;
        }

        _protection = requireEncryption
            ? GattProtectionLevel.EncryptionRequired
            : GattProtectionLevel.Plain;
        _createdWithEncryption = requireEncryption;

        var created = await GattServiceProvider.CreateAsync(GattServiceUuids.HumanInterfaceDevice);
        if (created.Error != BluetoothError.Success || created.ServiceProvider is null)
        {
            var hint = created.Error == BluetoothError.DisabledByPolicy
                ? " Windows blocked the HID service. Use Windows 10 version 21H2 or Windows 11."
                : "";
            throw new InvalidOperationException($"Could not create the HID service: {created.Error}.{hint}");
        }

        _provider = created.ServiceProvider;
        var service = _provider.Service;
        await CreateStaticAsync(service, "HID information", GattCharacteristicUuids.HidInformation, HidDescriptor.HidInformation);
        await CreateStaticAsync(service, "Report map", GattCharacteristicUuids.ReportMap, HidDescriptor.ReportMap);
        await CreateControlPointAsync(service);
        await CreateProtocolModeAsync(service);
        _keyboard = await CreateInputReportAsync(service, "Keyboard", HidDescriptor.KeyboardReportId, () => _keyboardReport);
        _consumer = await CreateInputReportAsync(service, "Consumer", HidDescriptor.ConsumerReportId, () => _consumerReport);
        _serviceCreated = true;
        Log(_protection == GattProtectionLevel.EncryptionRequired
            ? "HID service is ready and will ask the Chromecast to pair."
            : "HID service is ready without encrypted pairing.");
    }

    private async Task CreateStaticAsync(GattLocalService service, string name, Guid uuid, byte[] value)
    {
        var created = await service.CreateCharacteristicAsync(uuid, new GattLocalCharacteristicParameters
        {
            CharacteristicProperties = GattCharacteristicProperties.Read,
            ReadProtectionLevel = _protection,
            StaticValue = CryptographicBuffer.CreateFromByteArray(value),
        });
        if (created.Error != BluetoothError.Success)
            throw new InvalidOperationException($"Could not create {name}: {created.Error}.");
    }

    private async Task CreateControlPointAsync(GattLocalService service)
    {
        var created = await service.CreateCharacteristicAsync(
            GattCharacteristicUuids.HidControlPoint,
            new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.WriteWithoutResponse,
                WriteProtectionLevel = _protection,
            });
        if (created.Error != BluetoothError.Success || created.Characteristic is null)
            throw new InvalidOperationException($"Could not create the HID control point: {created.Error}.");

        created.Characteristic.WriteRequested += async (_, args) =>
        {
            using var deferral = args.GetDeferral();
            try
            {
                var request = await args.GetRequestAsync();
                if (request is null)
                    return;
                Log("Chromecast wrote the HID control point.");
                if (request.Option == GattWriteOption.WriteWithResponse)
                    request.Respond();
            }
            catch (Exception ex)
            {
                Log("HID control point write failed. " + ex.Message);
            }
        };
    }

    private async Task CreateProtocolModeAsync(GattLocalService service)
    {
        var created = await service.CreateCharacteristicAsync(
            GattCharacteristicUuids.ProtocolMode,
            new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.Read | GattCharacteristicProperties.WriteWithoutResponse,
                ReadProtectionLevel = _protection,
                WriteProtectionLevel = _protection,
            });
        if (created.Error != BluetoothError.Success || created.Characteristic is null)
            throw new InvalidOperationException($"Could not create protocol mode: {created.Error}.");

        var characteristic = created.Characteristic;
        characteristic.ReadRequested += async (_, args) =>
        {
            using var deferral = args.GetDeferral();
            try
            {
                var request = await args.GetRequestAsync();
                request?.RespondWithValue(CryptographicBuffer.CreateFromByteArray([_protocolMode]));
            }
            catch (Exception ex)
            {
                Log("Protocol mode read failed. " + ex.Message);
            }
        };
        characteristic.WriteRequested += async (_, args) =>
        {
            using var deferral = args.GetDeferral();
            try
            {
                var request = await args.GetRequestAsync();
                if (request is null)
                    return;
                var bytes = new byte[request.Value.Length];
                using var reader = DataReader.FromBuffer(request.Value);
                reader.ReadBytes(bytes);
                if (bytes.Length > 0)
                    _protocolMode = bytes[0];
                Log(_protocolMode == 0 ? "Chromecast selected boot protocol." : "Chromecast selected report protocol.");
                if (request.Option == GattWriteOption.WriteWithResponse)
                    request.Respond();
            }
            catch (Exception ex)
            {
                Log("Protocol mode write failed. " + ex.Message);
            }
        };
    }

    private async Task<GattLocalCharacteristic> CreateInputReportAsync(
        GattLocalService service,
        string name,
        byte reportId,
        Func<byte[]> current)
    {
        var created = await service.CreateCharacteristicAsync(
            GattCharacteristicUuids.Report,
            new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.Read | GattCharacteristicProperties.Notify,
                ReadProtectionLevel = _protection,
            });
        if (created.Error != BluetoothError.Success || created.Characteristic is null)
            throw new InvalidOperationException($"Could not create the {name} report: {created.Error}.");

        var characteristic = created.Characteristic;
        characteristic.ReadRequested += async (_, args) =>
        {
            using var deferral = args.GetDeferral();
            try
            {
                var request = await args.GetRequestAsync();
                request?.RespondWithValue(CryptographicBuffer.CreateFromByteArray(current()));
            }
            catch (Exception ex)
            {
                Log($"{name} read failed. " + ex.Message);
            }
        };
        characteristic.SubscribedClientsChanged += OnSubscribed;

        var described = await characteristic.CreateDescriptorAsync(
            BluetoothUuidHelper.FromShortId(0x2908),
            new GattLocalDescriptorParameters
            {
                ReadProtectionLevel = _protection,
                StaticValue = CryptographicBuffer.CreateFromByteArray([reportId, HidDescriptor.ReportTypeInput]),
            });
        if (described.Error != BluetoothError.Success)
            throw new InvalidOperationException($"Could not mark the {name} report id: {described.Error}.");

        return characteristic;
    }

    private void HookAdvertising()
    {
        if (_advHooked || _provider is null)
            return;

        _provider.AdvertisementStatusChanged += (_, args) =>
        {
            _advError = args.Error;
            Log($"Advertising status: {args.Status} ({args.Error}).");
            if (args.Status == GattServiceProviderAdvertisementStatus.StartedWithoutAllAdvertisementData)
            {
                Log("Windows left some HID advertisement data out. Pairing can still work if the Chromecast sees the HID service.");
            }

            if (args.Status is GattServiceProviderAdvertisementStatus.Started
                or GattServiceProviderAdvertisementStatus.StartedWithoutAllAdvertisementData)
            {
                _advertisingStarted?.TrySetResult(true);
            }
        };
        _advHooked = true;
    }

    private void StartAppearanceBroadcast()
    {
        StopAppearancePublisher();
        try
        {
            _appearance = CreateAppearancePublisher();
            _appearance.StatusChanged += (_, args) =>
            {
                Log($"Remote packet: {args.Status} ({args.Error}).");
                if (args.Status == BluetoothLEAdvertisementPublisherStatus.Started)
                {
                    Log("Advertising Cast Remote with HID 1812 and appearance 0x0180 in one packet. The Windows API used here cannot mark that packet connectable. The G454V screen reads appearance from the advertisement it can connect to, and that advertisement still has no appearance field.");
                    _advertisingDetail = $"Advertising as {DiscoveryName}. Stay on Searching for accessories. If it is missing, Windows left appearance off the connectable packet.";
                    PublishLinkState();
                }
                else if (args.Status == BluetoothLEAdvertisementPublisherStatus.Aborted)
                {
                    Log("The HID and appearance packet did not start. The connectable advertisement has no appearance, so the G454V screen hides this PC.");
                }
            };
            _appearance.Start();
        }
        catch (Exception ex)
        {
            Log("Could not broadcast HID and appearance together. " + ex.Message);
        }
    }

    private static BluetoothLEAdvertisementPublisher CreateAppearancePublisher()
    {
        var advertisement = new BluetoothLEAdvertisement();
        foreach (var field in RemoteAdvertisement.Fields)
        {
            var writer = new DataWriter();
            writer.WriteBytes(field.Value);
            advertisement.DataSections.Add(new BluetoothLEAdvertisementDataSection(field.Type, writer.DetachBuffer()));
            writer.Dispose();
        }

        return new BluetoothLEAdvertisementPublisher(advertisement);
    }

    private void OnSubscribed(GattLocalCharacteristic sender, object args)
    {
        var keyboard = _keyboard?.SubscribedClients.Count ?? 0;
        var consumer = _consumer?.SubscribedClients.Count ?? 0;
        Log($"Subscribers: keyboard {keyboard}, buttons {consumer}.");
        if (keyboard + consumer > 0)
            _warnedNoSubscriber = false;
        PublishLinkState();
        var generation = Interlocked.Increment(ref _resolveGeneration);
        _ = ResolveHostsAsync(generation);
    }

    private async Task ResolveHostsAsync(int generation)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Collect(_keyboard, ids);
        Collect(_consumer, ids);
        var names = new List<string>();
        foreach (var id in ids)
        {
            try
            {
                var device = await BluetoothLEDevice.FromIdAsync(id);
                names.Add(string.IsNullOrWhiteSpace(device?.Name) ? "Chromecast" : device.Name);
                device?.Dispose();
            }
            catch (Exception ex)
            {
                names.Add("Chromecast");
                Log("Could not read the connected device name. " + ex.Message);
            }
        }

        if (generation != _resolveGeneration)
            return;

        lock (_gate)
            _hosts = names.ToArray();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void Collect(GattLocalCharacteristic? characteristic, HashSet<string> ids)
    {
        if (characteristic is null)
            return;
        foreach (var client in characteristic.SubscribedClients)
            ids.Add(client.Session.DeviceId.Id);
    }

    private int SubscriberCount() =>
        (_keyboard?.SubscribedClients.Count ?? 0) + (_consumer?.SubscribedClients.Count ?? 0);

    private void PublishLinkState()
    {
        if (!_advertising)
            return;

        if (SubscriberCount() > 0)
            SetState(RemoteLinkState.Connected, "Button reports are going to the Chromecast.");
        else
            SetState(RemoteLinkState.Advertising, _advertisingDetail);
    }

    private async Task NotifyAsync(GattLocalCharacteristic? characteristic, byte[] payload, bool quiet)
    {
        if (characteristic is null || !_advertising)
        {
            if (!quiet)
                Log("Start the remote before sending keys.");
            return;
        }

        await _send.WaitAsync();
        try
        {
            if (characteristic.SubscribedClients.Count == 0)
            {
                if (!quiet && !_warnedNoSubscriber)
                {
                    _warnedNoSubscriber = true;
                    Log("The Chromecast has not subscribed yet, so that key was not sent.");
                }

                return;
            }

            var results = await characteristic.NotifyValueAsync(CryptographicBuffer.CreateFromByteArray(payload));
            if (!quiet)
            {
                foreach (var result in results)
                {
                    if (result.Status != GattCommunicationStatus.Success)
                        Log($"The Chromecast did not accept the key ({result.Status}).");
                }
            }
        }
        finally
        {
            _send.Release();
        }
    }

    private async Task<bool> BluetoothRadioIsOffAsync()
    {
        try
        {
            var radios = await Radio.GetRadiosAsync();
            var bluetooth = radios.FirstOrDefault(radio => radio.Kind == RadioKind.Bluetooth);
            return bluetooth is { State: RadioState.Off };
        }
        catch (Exception ex)
        {
            Log("Bluetooth radio state was not available. " + ex.Message);
            return false;
        }
    }

    private void StopRadio()
    {
        try
        {
            if (_provider?.AdvertisementStatus == GattServiceProviderAdvertisementStatus.Started
                || _provider?.AdvertisementStatus == GattServiceProviderAdvertisementStatus.StartedWithoutAllAdvertisementData)
            {
                _provider.StopAdvertising();
            }
        }
        catch (Exception ex)
        {
            Log(ex.Message);
        }

        StopAppearancePublisher();
    }

    private void StopAppearancePublisher()
    {
        var publisher = _appearance;
        _appearance = null;
        if (publisher is null)
            return;

        try
        {
            if (publisher.Status == BluetoothLEAdvertisementPublisherStatus.Started)
                publisher.Stop();
        }
        catch (Exception ex)
        {
            Log(ex.Message);
        }
    }

    private void Fail(string message)
    {
        Log(message);
        SetState(RemoteLinkState.Failed, message);
    }

    private void SetState(RemoteLinkState state, string detail)
    {
        lock (_gate)
        {
            State = state;
            Detail = detail;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Log(string message) => Logged?.Invoke(this, message);

    private static string OnOff(bool value) => value ? "yes" : "no";
}
