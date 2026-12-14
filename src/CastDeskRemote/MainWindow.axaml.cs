using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CastDeskRemote.Core;

namespace CastDeskRemote;

public partial class MainWindow : Window
{
    private readonly IChromecastLink _link;
    private readonly List<Button> _padButtons = [];
    private readonly Queue<string> _lines = new();
    private readonly HashSet<Key> _keysDown = [];
    private HoldSource _hold;
    private Button? _heldButton;
    private Key _heldKey = Key.None;
    private Func<Task>? _release;
    private bool _sendingText;

    public MainWindow()
    {
        InitializeComponent();
        _link = ChromecastLinks.Create();
        _link.Changed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(ApplyState);
        _link.Logged += (_, message) => AppendLog(message);
        WirePads();
        StartButton.Click += OnStartClick;
        SendButton.Click += async (_, _) => await SendTextAsync();
        BackspaceButton.Click += async (_, _) => await PulseKeyboardAsync("Backspace", RemoteKeyboard.Backspace);
        OkTvButton.Click += async (_, _) => await PulseKeyboardAsync("OK", RemoteKeyboard.Enter);
        HideBox.IsCheckedChanged += (_, _) =>
            PasswordBox.PasswordChar = HideBox.IsChecked == true ? '•' : '\0';
        PasswordBox.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            await SendTextAsync();
        };
        Deactivated += OnDeactivated;
        PcLine.Text = "On Searching for accessories, look for " + _link.DiscoveryName + ". Windows also broadcasts this PC as " + _link.PcName + ", and that entry has no remote appearance.";
        ApplyState();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        AppendLog("Cast Desk Remote " + (typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"));
        try
        {
            await _link.ProbeAsync();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }

        ApplyState();
    }

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            Task.Run(() => _link.StopAsync()).Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }

        _link.Shutdown();
        _link.Dispose();
        base.OnClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (TryRemoteKeyDown(e))
        {
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (TryRemoteKeyUp(e))
        {
            e.Handled = true;
            return;
        }

        base.OnKeyUp(e);
    }

    private void WirePads()
    {
        BindKey(UpButton, "Up", RemoteKeyboard.Up);
        BindKey(DownButton, "Down", RemoteKeyboard.Down);
        BindKey(LeftButton, "Left", RemoteKeyboard.Left);
        BindKey(RightButton, "Right", RemoteKeyboard.Right);
        BindKey(OkButton, "OK", RemoteKeyboard.Enter);
        BindKey(BackButton, "Back", RemoteKeyboard.Escape);
        BindConsumer(PowerButton, "Power", ConsumerButtons.Power);
        BindConsumer(HomeButton, "Home", ConsumerButtons.Home);
        BindConsumer(VolumeDownButton, "Volume down", ConsumerButtons.VolumeDown);
        BindConsumer(VolumeUpButton, "Volume up", ConsumerButtons.VolumeUp);
        BindConsumer(MuteButton, "Mute", ConsumerButtons.Mute);
        BindConsumer(RewindButton, "Rewind", ConsumerButtons.Rewind);
        BindConsumer(PlayButton, "Play", ConsumerButtons.PlayPause);
        BindConsumer(ForwardButton, "Forward", ConsumerButtons.FastForward);
        BindConsumer(MenuButton, "Menu", ConsumerButtons.Menu);
        BindConsumer(SearchButton, "Search", ConsumerButtons.Search);
    }

    private void BindKey(Button button, string label, byte usage)
    {
        _padButtons.Add(button);
        button.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
                return;
            e.Pointer.Capture(button);
            Hold(HoldSource.Pointer, button, Key.None, label,
                () => _link.KeyboardDownAsync(0, usage),
                () => _link.KeyboardUpAsync());
        }, RoutingStrategies.Bubble, true);
        button.AddHandler(PointerReleasedEvent, (_, e) => ReleasePointer(button, e.Pointer), RoutingStrategies.Bubble, true);
        button.AddHandler(PointerCaptureLostEvent, (_, _) => ReleasePointer(button, null), RoutingStrategies.Bubble, true);
    }

    private void BindConsumer(Button button, string label, string name)
    {
        _padButtons.Add(button);
        button.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
                return;
            e.Pointer.Capture(button);
            Hold(HoldSource.Pointer, button, Key.None, label,
                () => _link.ConsumerDownAsync(name),
                () => _link.ConsumerUpAsync());
        }, RoutingStrategies.Bubble, true);
        button.AddHandler(PointerReleasedEvent, (_, e) => ReleasePointer(button, e.Pointer), RoutingStrategies.Bubble, true);
        button.AddHandler(PointerCaptureLostEvent, (_, _) => ReleasePointer(button, null), RoutingStrategies.Bubble, true);
    }

    private async void OnStartClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (_link.State is RemoteLinkState.Advertising or RemoteLinkState.Connected or RemoteLinkState.Starting)
                await _link.StopAsync();
            else
                await _link.StartAsync(EncryptBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }

        ApplyState();
    }

    private async Task SendTextAsync()
    {
        if (_sendingText || _link.State != RemoteLinkState.Connected)
            return;

        var text = PasswordBox.Text ?? "";
        if (text.Length == 0)
        {
            SetSendStatus("Type the password or search text first.");
            return;
        }

        _sendingText = true;
        ApplyState();
        try
        {
            for (var index = 0; index < text.Length; index++)
            {
                var character = text[index];
                if (!UsKeyboardLayout.TryMap(character, out var modifiers, out var usage))
                {
                    await _link.KeyboardUpAsync();
                    SetSendStatus($"Stopped at \"{character}\". This remote types a US keyboard, and that character is not on it.");
                    return;
                }

                await _link.KeyboardDownAsync(modifiers, usage);
                await Task.Delay(45);
                await _link.KeyboardUpAsync();
                await Task.Delay(30);
                SetSendStatus($"Sent {index + 1} of {text.Length}");
            }

            SetSendStatus($"Sent {text.Length} characters. Press OK on TV when the field is filled in.");
        }
        catch (Exception ex)
        {
            SetSendStatus(ex.Message);
            AppendLog(ex.Message);
        }
        finally
        {
            _sendingText = false;
            ApplyState();
        }
    }

    private async Task PulseKeyboardAsync(string label, byte usage)
    {
        if (_sendingText || _link.State != RemoteLinkState.Connected)
            return;

        LastKey.Text = label;
        try
        {
            await _link.KeyboardDownAsync(0, usage);
            await Task.Delay(45);
            await _link.KeyboardUpAsync();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }
    }

    private void ApplyState()
    {
        var state = _link.State;
        var live = state is RemoteLinkState.Advertising or RemoteLinkState.Connected;
        var padOn = live && !_sendingText;
        var typingOn = state == RemoteLinkState.Connected && !_sendingText;

        StatusTitle.Text = state switch
        {
            RemoteLinkState.Starting => "Starting Bluetooth",
            RemoteLinkState.Advertising => "Visible over Bluetooth",
            RemoteLinkState.Connected => "Chromecast connected",
            RemoteLinkState.Failed => "Bluetooth did not start",
            _ => "Remote is off",
        };
        StatusDetail.Text = _link.Detail;
        StatusDot.Fill = new SolidColorBrush(Color.Parse(state switch
        {
            RemoteLinkState.Advertising or RemoteLinkState.Starting => "#E6B15C",
            RemoteLinkState.Connected => "#7DCEA0",
            RemoteLinkState.Failed => "#E07A70",
            _ => "#8E9992",
        }));
        HostLine.Text = _link.Hosts.Count == 0
            ? "No device has subscribed yet."
            : "Subscribed: " + string.Join(", ", _link.Hosts);

        var running = state is RemoteLinkState.Advertising or RemoteLinkState.Connected or RemoteLinkState.Starting;
        StartButton.Content = state == RemoteLinkState.Starting ? "Starting…" : running ? "Stop remote" : "Start remote";
        StartButton.IsEnabled = state != RemoteLinkState.Starting && !_sendingText;
        EncryptBox.IsEnabled = state is RemoteLinkState.Off or RemoteLinkState.Failed;
        foreach (var button in _padButtons)
            button.IsEnabled = padOn;
        SendButton.IsEnabled = typingOn;
        BackspaceButton.IsEnabled = typingOn;
        OkTvButton.IsEnabled = typingOn;
        PasswordBox.IsEnabled = !_sendingText;
    }

    private bool TryRemoteKeyDown(KeyEventArgs e)
    {
        if (!CanSendKeys(e.Key))
            return false;
        if (_hold == HoldSource.Pointer)
            return true;
        if (!_keysDown.Add(e.Key))
            return _hold == HoldSource.Keyboard;
        if (!TryMapKey(e.Key, out var action))
        {
            _keysDown.Remove(e.Key);
            return false;
        }

        Hold(HoldSource.Keyboard, null, e.Key, action.Label, action.Down, action.Up);
        return true;
    }

    private bool TryRemoteKeyUp(KeyEventArgs e)
    {
        _keysDown.Remove(e.Key);
        if (_hold != HoldSource.Keyboard || e.Key != _heldKey)
            return false;

        ReleaseHold();
        return true;
    }

    private bool CanSendKeys(Key key)
    {
        if (_link.State is not (RemoteLinkState.Advertising or RemoteLinkState.Connected))
            return false;
        if (_sendingText)
            return false;

        var focused = FocusManager?.GetFocusedElement();
        if (focused is TextBox)
            return false;
        if (focused is Button && key is Key.Enter or Key.Return or Key.Space)
            return false;
        if (focused is CheckBox && key == Key.Space)
            return false;
        return true;
    }

    private bool TryMapKey(Key key, out RemoteAction action)
    {
        switch (key)
        {
            case Key.Up:
                action = KeyAction("Up", RemoteKeyboard.Up);
                return true;
            case Key.Down:
                action = KeyAction("Down", RemoteKeyboard.Down);
                return true;
            case Key.Left:
                action = KeyAction("Left", RemoteKeyboard.Left);
                return true;
            case Key.Right:
                action = KeyAction("Right", RemoteKeyboard.Right);
                return true;
            case Key.Enter:
                action = KeyAction("OK", RemoteKeyboard.Enter);
                return true;
            case Key.Escape:
                action = KeyAction("Back", RemoteKeyboard.Escape);
                return true;
            case Key.Back:
                action = KeyAction("Backspace", RemoteKeyboard.Backspace);
                return true;
            case Key.Home:
                action = ConsumerAction("Home", ConsumerButtons.Home);
                return true;
            case Key.VolumeUp:
                action = ConsumerAction("Volume up", ConsumerButtons.VolumeUp);
                return true;
            case Key.VolumeDown:
                action = ConsumerAction("Volume down", ConsumerButtons.VolumeDown);
                return true;
            case Key.VolumeMute:
                action = ConsumerAction("Mute", ConsumerButtons.Mute);
                return true;
            case Key.MediaPlayPause:
                action = ConsumerAction("Play", ConsumerButtons.PlayPause);
                return true;
            case Key.MediaNextTrack:
                action = ConsumerAction("Forward", ConsumerButtons.FastForward);
                return true;
            case Key.MediaPreviousTrack:
                action = ConsumerAction("Rewind", ConsumerButtons.Rewind);
                return true;
            default:
                action = default;
                return false;
        }
    }

    private void Hold(HoldSource source, Button? button, Key key, string label, Func<Task> down, Func<Task> up)
    {
        if (_hold != HoldSource.None)
            return;

        _hold = source;
        _heldButton = button;
        _heldKey = key;
        _release = up;
        LastKey.Text = label;
        _ = Safe(down);
    }

    private void ReleasePointer(Button button, IPointer? pointer)
    {
        if (_hold != HoldSource.Pointer || _heldButton != button)
            return;

        var release = _release;
        _hold = HoldSource.None;
        _heldButton = null;
        _heldKey = Key.None;
        _release = null;
        if (pointer?.Captured == button)
            pointer.Capture(null);
        if (release is not null)
            _ = Safe(release);
    }

    private void ReleaseHold()
    {
        var release = _release;
        _hold = HoldSource.None;
        _heldButton = null;
        _heldKey = Key.None;
        _release = null;
        _keysDown.Clear();
        if (release is not null)
            _ = Safe(release);
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_hold == HoldSource.None)
            return;
        ReleaseHold();
    }

    private async Task Safe(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }
    }

    private void SetSendStatus(string text)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => SendStatus.Text = text);
            return;
        }

        SendStatus.Text = text;
    }

    private void AppendLog(string message)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => AppendLog(message));
            return;
        }

        _lines.Enqueue(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
        while (_lines.Count > 80)
            _lines.Dequeue();
        LogBox.Text = string.Join(Environment.NewLine, _lines);
        LogBox.CaretIndex = LogBox.Text?.Length ?? 0;
    }

    private readonly record struct RemoteAction(string Label, Func<Task> Down, Func<Task> Up);

    private RemoteAction KeyAction(string label, byte usage) =>
        new(label, () => _link.KeyboardDownAsync(0, usage), () => _link.KeyboardUpAsync());

    private RemoteAction ConsumerAction(string label, string name) =>
        new(label, () => _link.ConsumerDownAsync(name), () => _link.ConsumerUpAsync());

    private enum HoldSource
    {
        None,
        Pointer,
        Keyboard,
    }
}
