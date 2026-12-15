import SwiftUI

private enum DeskColor {
    static let page = Color(red: 0.08, green: 0.09, blue: 0.08)
    static let card = Color(red: 0.14, green: 0.15, blue: 0.13)
    static let cream = Color(red: 0.91, green: 0.89, blue: 0.84)
    static let ink = Color(red: 0.11, green: 0.12, blue: 0.10)
    static let okFill = Color(red: 0.18, green: 0.24, blue: 0.18)
    static let okText = Color(red: 0.93, green: 0.94, blue: 0.90)
    static let held = Color(red: 0.73, green: 0.80, blue: 0.72)
}

struct RemoteView: View {
    @Bindable var session: RemoteSession
    @Environment(\.scenePhase) private var scenePhase
    @State private var password = ""
    @State private var hidePassword = true

    var body: some View {
        VStack(spacing: 0) {
            header
            ScrollView {
                VStack(spacing: 18) {
                    remote
                    howToPair
                    activityLog
                }
                .padding(.horizontal, 20)
                .padding(.vertical, 16)
            }
        }
        .background(DeskColor.page)
        .onAppear {
            session.watchRadio()
        }
        .onChange(of: scenePhase) { _, phase in
            if phase == .active {
                session.resumeIfNeeded()
            } else if phase == .background {
                session.noteBackground()
            }
        }
        .safeAreaInset(edge: .bottom, spacing: 0) {
            passwordBar
        }
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Text("Cast Desk Remote")
                    .font(.title2.weight(.semibold))
                Spacer()
                statusDot
            }
            Text(session.status)
                .font(.subheadline)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            Button(session.powerTitle) {
                session.togglePower()
            }
            .buttonStyle(.borderedProminent)
            .tint(DeskColor.okFill)
            .frame(maxWidth: .infinity)
            .disabled(session.state == .starting)
            Toggle("Require encrypted pairing", isOn: $session.requireEncryption)
                .font(.subheadline)
                .disabled(session.wantsRunning)
        }
        .padding(.horizontal, 20)
        .padding(.top, 8)
        .padding(.bottom, 12)
    }

    private var statusDot: some View {
        Circle()
            .fill(statusColor)
            .frame(width: 10, height: 10)
            .accessibilityLabel(statusName)
    }

    private var statusColor: Color {
        switch session.state {
        case .off: return Color.white.opacity(0.35)
        case .starting: return Color(red: 0.86, green: 0.62, blue: 0.28)
        case .advertising: return Color(red: 0.55, green: 0.72, blue: 0.85)
        case .connected: return Color(red: 0.55, green: 0.72, blue: 0.48)
        case .failed: return Color(red: 0.78, green: 0.38, blue: 0.32)
        }
    }

    private var statusName: String {
        switch session.state {
        case .off: return "Off"
        case .starting: return "Starting"
        case .advertising: return "Advertising"
        case .connected: return "Connected"
        case .failed: return "Failed"
        }
    }

    private var remote: some View {
        VStack(spacing: 8) {
            HoldButton(title: "Power", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.power) }, onUp: { session.consumerUp() })
                .frame(width: 120, height: 44)
            HStack(spacing: 8) {
                HoldButton(title: "Back", enabled: session.controlsEnabled, onDown: { session.keyboardDown(RemoteKeyboard.escape) }, onUp: { session.keyboardUp() })
                HoldButton(title: "Home", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.home) }, onUp: { session.consumerUp() })
            }
            .frame(height: 44)
            VStack(spacing: 8) {
                HoldButton(title: "▲", accessibility: "Up", enabled: session.controlsEnabled, onDown: { session.keyboardDown(RemoteKeyboard.up) }, onUp: { session.keyboardUp() })
                    .frame(width: 92, height: 52)
                HStack(spacing: 8) {
                    HoldButton(title: "◀", accessibility: "Left", enabled: session.controlsEnabled, onDown: { session.keyboardDown(RemoteKeyboard.left) }, onUp: { session.keyboardUp() })
                        .frame(width: 92, height: 64)
                    HoldButton(title: "OK", enabled: session.controlsEnabled, fill: DeskColor.okFill, foreground: DeskColor.okText, onDown: { session.keyboardDown(RemoteKeyboard.enter) }, onUp: { session.keyboardUp() })
                        .frame(width: 92, height: 64)
                    HoldButton(title: "▶", accessibility: "Right", enabled: session.controlsEnabled, onDown: { session.keyboardDown(RemoteKeyboard.right) }, onUp: { session.keyboardUp() })
                        .frame(width: 92, height: 64)
                }
                HoldButton(title: "▼", accessibility: "Down", enabled: session.controlsEnabled, onDown: { session.keyboardDown(RemoteKeyboard.down) }, onUp: { session.keyboardUp() })
                    .frame(width: 92, height: 52)
            }
            .frame(maxWidth: .infinity)
            HStack(spacing: 8) {
                HoldButton(title: "Vol −", accessibility: "Volume down", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.volumeDown) }, onUp: { session.consumerUp() })
                HoldButton(title: "Mute", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.mute) }, onUp: { session.consumerUp() })
                HoldButton(title: "Vol +", accessibility: "Volume up", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.volumeUp) }, onUp: { session.consumerUp() })
            }
            .frame(height: 44)
            HStack(spacing: 8) {
                HoldButton(title: "Rewind", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.rewind) }, onUp: { session.consumerUp() })
                HoldButton(title: "Play", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.playPause) }, onUp: { session.consumerUp() })
                HoldButton(title: "Forward", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.fastForward) }, onUp: { session.consumerUp() })
            }
            .frame(height: 44)
            HStack(spacing: 8) {
                HoldButton(title: "Menu", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.menu) }, onUp: { session.consumerUp() })
                HoldButton(title: "Search", enabled: session.controlsEnabled, onDown: { session.consumerDown(ConsumerButtons.search) }, onUp: { session.consumerUp() })
            }
            .frame(height: 44)
        }
        .padding(16)
        .frame(maxWidth: 360)
        .background(DeskColor.cream, in: RoundedRectangle(cornerRadius: 28, style: .continuous))
        .frame(maxWidth: .infinity)
    }

    private var howToPair: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("HOW TO PAIR")
                .font(.caption.weight(.semibold))
                .tracking(1.1)
                .foregroundStyle(.secondary)
            Text(pairingSteps)
                .font(.subheadline)
                .foregroundStyle(.primary.opacity(0.9))
                .fixedSize(horizontal: false, vertical: true)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(16)
        .background(DeskColor.card, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
    }

    private var pairingSteps: String {
        """
        1. Plug in the Chromecast and select its HDMI input. Wait until the TV is looking for a remote.
        2. Tap Start remote. Allow Bluetooth if iOS asks. If the iPhone asks to pair, tap Pair.
        3. When the status says the Chromecast is connected, use the pad. Volume here is the Chromecast's own volume. Many TVs follow it over HDMI-CEC.
        4. For Wi-Fi, highlight the password field on the TV and press OK. Type the password below, then Send to Chromecast. Characters are a US keyboard.
        5. Leave this app open and the screen on. iOS 27 stops the remote when you leave it.
        6. Stay on the TV screen that says Searching for accessories. That screen lists a device only when one Bluetooth packet contains both the HID service and appearance 0x0180. iOS 27 can advertise the name Cast Remote and the HID service. It cannot put appearance 0x0180 in that packet, so a G454V will usually leave this iPhone off the list. The Windows app sends both values in one packet.
        """
    }

    private var activityLog: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("ACTIVITY")
                .font(.caption.weight(.semibold))
                .tracking(1.1)
                .foregroundStyle(.secondary)
            ScrollView {
                Text(session.logLines.isEmpty ? "The log fills in after you start the remote." : session.logLines.joined(separator: "\n"))
                    .font(.system(size: 12, design: .monospaced))
                    .foregroundStyle(.secondary)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            .frame(height: 112)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(16)
        .background(DeskColor.card, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
    }

    private var passwordBar: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                Group {
                    if hidePassword {
                        SecureField("Wi-Fi password", text: $password)
                    } else {
                        TextField("Wi-Fi password", text: $password)
                    }
                }
                .textInputAutocapitalization(.never)
                .autocorrectionDisabled()
                .textContentType(.password)
                .keyboardType(.asciiCapable)
                .submitLabel(.send)
                .onSubmit { Task { await session.sendText(password) } }
                Button(hidePassword ? "Show" : "Hide") {
                    hidePassword.toggle()
                }
                .font(.subheadline.weight(.semibold))
            }
            ViewThatFits(in: .horizontal) {
                HStack(spacing: 8) {
                    sendButton
                    backspaceButton
                    okButton
                }
                VStack(alignment: .leading, spacing: 8) {
                    sendButton
                    HStack(spacing: 8) {
                        backspaceButton
                        okButton
                    }
                }
            }
            if !session.sendStatus.isEmpty {
                Text(session.sendStatus)
                    .font(.footnote)
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(16)
        .background(DeskColor.card)
    }

    private var sendButton: some View {
        Button("Send to Chromecast") {
            Task { await session.sendText(password) }
        }
        .disabled(!session.sendEnabled)
        .buttonStyle(.bordered)
        .font(.footnote.weight(.semibold))
    }

    private var backspaceButton: some View {
        Button("Backspace on TV") {
            session.pulseKeyboard(RemoteKeyboard.backspace)
        }
        .disabled(!session.controlsEnabled)
        .buttonStyle(.bordered)
        .font(.footnote.weight(.semibold))
    }

    private var okButton: some View {
        Button("OK on TV") {
            session.pulseKeyboard(RemoteKeyboard.enter)
        }
        .disabled(!session.controlsEnabled)
        .buttonStyle(.bordered)
        .font(.footnote.weight(.semibold))
    }
}

private struct HoldButton: View {
    let title: String
    var accessibility: String?
    var enabled: Bool
    var fill: Color = Color(red: 0.82, green: 0.79, blue: 0.72)
    var foreground: Color = DeskColor.ink
    let onDown: () -> Void
    let onUp: () -> Void
    @State private var held = false

    var body: some View {
        Text(title)
            .font(.system(size: 15, weight: .semibold))
            .foregroundStyle(foreground)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(held ? DeskColor.held : fill, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(
                RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .stroke(DeskColor.ink.opacity(0.18), lineWidth: 1)
            )
            .opacity(enabled ? 1 : 0.38)
            .contentShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
            .accessibilityLabel(accessibility ?? title)
            .gesture(
                DragGesture(minimumDistance: 0)
                    .onChanged { _ in
                        guard enabled, !held else { return }
                        held = true
                        onDown()
                    }
                    .onEnded { _ in
                        let wasHeld = held
                        held = false
                        if wasHeld { onUp() }
                    }
            )
            .allowsHitTesting(enabled)
    }
}

#Preview {
    RemoteView(session: RemoteSession())
        .preferredColorScheme(.dark)
}
