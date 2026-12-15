import Foundation
import Observation
import UIKit

@MainActor
@Observable
final class RemoteSession {
    private let peripheral = HidPeripheral()

    var state: LinkState = .off
    var status = "Cast Desk Remote is open. Reading Bluetooth."
    var logLines: [String] = []
    var requireEncryption = true
    var sending = false
    var sendStatus = ""
    var wantsRunning = false

    var controlsEnabled: Bool { state == .advertising || state == .connected }
    var sendEnabled: Bool { state == .connected && !sending }

    var powerTitle: String {
        switch state {
        case .starting:
            return "Starting…"
        case .advertising, .connected:
            return "Stop remote"
        case .off, .failed:
            return wantsRunning ? "Stop remote" : "Start remote"
        }
    }

    init() {
        peripheral.onState = { [weak self] state, detail in
            DispatchQueue.main.async {
                self?.apply(state, detail)
            }
        }
        peripheral.onLog = { [weak self] line in
            DispatchQueue.main.async {
                self?.append(line)
            }
        }
    }

    func watchRadio() {
        peripheral.watchRadio()
    }

    func togglePower() {
        if wantsRunning {
            stop()
        } else {
            start()
        }
    }

    func start() {
        wantsRunning = true
        peripheral.start(requireEncryption: requireEncryption)
    }

    func stop() {
        wantsRunning = false
        UIApplication.shared.isIdleTimerDisabled = false
        peripheral.stop()
    }

    func resumeIfNeeded() {
        guard wantsRunning else { return }
        peripheral.resumeAdvertising()
    }

    func noteBackground() {
        guard wantsRunning else { return }
        append("iOS 27 stops Bluetooth advertising while Cast Desk Remote is off screen. Come back to this app to continue.")
    }

    func keyboardDown(_ usage: UInt8) {
        Task { await peripheral.pressKeyboard(modifiers: 0, usage: usage) }
    }

    func keyboardUp() {
        Task { await peripheral.releaseKeyboard() }
    }

    func consumerDown(_ name: String) {
        Task { await peripheral.pressConsumer(name) }
    }

    func consumerUp() {
        Task { await peripheral.releaseConsumer() }
    }

    func pulseKeyboard(_ usage: UInt8) {
        Task {
            await peripheral.pressKeyboard(modifiers: 0, usage: usage)
            try? await Task.sleep(nanoseconds: 40_000_000)
            await peripheral.releaseKeyboard()
        }
    }

    func sendText(_ text: String) async {
        guard !sending else { return }
        guard state == .connected else {
            sendStatus = "Connect the Chromecast before sending text."
            return
        }
        if text.isEmpty {
            sendStatus = "Type the password or search text first."
            return
        }
        sending = true
        defer { sending = false }
        let characters = Array(text)
        for (index, character) in characters.enumerated() {
            guard let mapped = UsKeyboardLayout.map(character) else {
                await peripheral.releaseKeyboard()
                sendStatus = "Stopped at \"\(character)\". This remote types a US keyboard, and that character is not on it."
                return
            }
            await peripheral.pressKeyboard(modifiers: mapped.modifiers, usage: mapped.usage)
            try? await Task.sleep(nanoseconds: 45_000_000)
            await peripheral.releaseKeyboard()
            try? await Task.sleep(nanoseconds: 30_000_000)
            sendStatus = "Sent \(index + 1) of \(characters.count)"
        }
        sendStatus = "Sent \(characters.count) characters. Press OK on TV when the field is filled in."
    }

    private func apply(_ state: LinkState, _ detail: String) {
        self.state = state
        status = detail
        UIApplication.shared.isIdleTimerDisabled = state == .advertising || state == .connected
    }

    private func append(_ line: String) {
        let stamp = Date.now.formatted(date: .omitted, time: .standard)
        logLines.append("\(stamp)  \(line)")
        if logLines.count > 40 {
            logLines.removeFirst(logLines.count - 40)
        }
    }
}
