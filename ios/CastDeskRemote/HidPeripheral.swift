import CoreBluetooth
import Foundation

enum LinkState: Equatable {
    case off
    case starting
    case advertising
    case connected
    case failed
}

/// Publishes a HID-over-GATT remote.
///
/// iOS rejects the 16-bit HID UUID on `add`, so the GATT database uses the 128-bit
/// form. The advertisement uses the 16-bit form, which is what a HID host classifies.
/// iOS still cannot put appearance 0x0180 in that advertisement.
final class HidPeripheral: NSObject, CBPeripheralManagerDelegate {
    var onState: ((LinkState, String) -> Void)?
    var onLog: ((String) -> Void)?

    private let queue = DispatchQueue(label: "com.castdesk.remote.ble")
    private var manager: CBPeripheralManager?
    private var createdWithEncryption = true
    private var wantsAdvertising = false
    private var servicesAdded = false
    private var keyboardOnly = false
    private var shortAdvertisement = true
    private var loggedConsumerGap = false
    private var subscribers = 0

    private var keyboardChar: CBMutableCharacteristic?
    private var consumerChar: CBMutableCharacteristic?
    private var protocolChar: CBMutableCharacteristic?
    private var keyboardReport = HidReports.keyboardRelease()
    private var consumerReport = HidReports.consumerRelease()
    private var pendingKeyboard: [UInt8]?
    private var pendingConsumer: [UInt8]?
    private var protocolMode: UInt8 = HidDescriptor.reportProtocol

    /// Reads the radio without advertising. Safe to call once the window is on screen.
    func watchRadio() {
        queue.async {
            if let manager = self.manager {
                self.reportIdleRadio(manager)
                return
            }
            let manager = CBPeripheralManager(
                delegate: self,
                queue: self.queue,
                options: [CBPeripheralManagerOptionShowPowerAlertKey: false]
            )
            self.manager = manager
        }
    }

    func start(requireEncryption: Bool) {
        queue.async {
            if let manager = self.manager, self.createdWithEncryption == requireEncryption {
                self.wantsAdvertising = true
                self.log(requireEncryption
                    ? "Encrypted pairing is on. If the iPhone asks to pair, tap Pair."
                    : "Encrypted pairing is off.")
                if manager.state == .poweredOn {
                    if self.servicesAdded {
                        self.beginAdvertising(manager)
                    } else {
                        self.servicesAdded = true
                        self.emit(.starting, "Starting Bluetooth…")
                        manager.add(self.makeHidService(includeConsumer: true))
                    }
                } else {
                    self.reportIdleRadio(manager)
                    self.emit(.starting, "Starting Bluetooth…")
                }
                return
            }

            self.manager?.stopAdvertising()
            self.manager = nil
            self.createdWithEncryption = requireEncryption
            self.wantsAdvertising = true
            self.servicesAdded = false
            self.keyboardOnly = false
            self.shortAdvertisement = true
            self.loggedConsumerGap = false
            self.subscribers = 0
            self.keyboardReport = HidReports.keyboardRelease()
            self.consumerReport = HidReports.consumerRelease()
            self.pendingKeyboard = nil
            self.pendingConsumer = nil
            self.log(requireEncryption
                ? "Encrypted pairing is on. If the iPhone asks to pair, tap Pair."
                : "Encrypted pairing is off.")
            self.emit(.starting, "Starting Bluetooth…")
            let manager = CBPeripheralManager(
                delegate: self,
                queue: self.queue,
                options: [CBPeripheralManagerOptionShowPowerAlertKey: true]
            )
            self.manager = manager
        }
    }

    func stop() {
        queue.async {
            self.keyboardReport = HidReports.keyboardRelease()
            self.consumerReport = HidReports.consumerRelease()
            if let manager = self.manager {
                self.pushKeyboard(on: manager)
                self.pushConsumer(on: manager)
                manager.stopAdvertising()
            }
            self.wantsAdvertising = false
            self.subscribers = 0
            self.servicesAdded = false
            self.manager = nil
            self.emit(.off, "Remote is off.")
        }
    }

    func resumeAdvertising() {
        queue.async {
            guard self.wantsAdvertising, let manager = self.manager, manager.state == .poweredOn else { return }
            guard self.servicesAdded else { return }
            if !manager.isAdvertising {
                self.beginAdvertising(manager)
            }
        }
    }

    func pressKeyboard(modifiers: UInt8, usage: UInt8) async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            queue.async {
                self.keyboardReport = HidReports.keyboard(modifiers: modifiers, usage: usage)
                if let manager = self.manager {
                    self.pushKeyboard(on: manager)
                }
                continuation.resume()
            }
        }
    }

    func releaseKeyboard() async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            queue.async {
                self.keyboardReport = HidReports.keyboardRelease()
                if let manager = self.manager {
                    self.pushKeyboard(on: manager)
                }
                continuation.resume()
            }
        }
    }

    func pressConsumer(_ name: String) async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            queue.async {
                do {
                    self.consumerReport = try HidReports.consumer(name)
                    if let manager = self.manager {
                        self.pushConsumer(on: manager)
                    }
                } catch {
                    self.log("That key is not in the consumer report.")
                }
                continuation.resume()
            }
        }
    }

    func releaseConsumer() async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            queue.async {
                self.consumerReport = HidReports.consumerRelease()
                if let manager = self.manager {
                    self.pushConsumer(on: manager)
                }
                continuation.resume()
            }
        }
    }

    func peripheralManagerDidUpdateState(_ peripheral: CBPeripheralManager) {
        switch peripheral.state {
        case .poweredOn:
            guard wantsAdvertising else {
                reportIdleRadio(peripheral)
                return
            }
            if servicesAdded {
                beginAdvertising(peripheral)
                return
            }
            servicesAdded = true
            peripheral.add(makeHidService(includeConsumer: true))
        case .poweredOff:
            emit(wantsAdvertising ? .failed : .off, "Bluetooth is off. Turn it on in Settings.")
        case .unauthorized:
            emit(.failed, "Bluetooth permission is off for Cast Desk Remote. Allow it in Settings, Privacy & Security, Bluetooth.")
        case .unsupported:
            emit(.failed, "This iPhone cannot advertise as a Bluetooth peripheral.")
        case .resetting:
            servicesAdded = false
            subscribers = 0
            emit(.off, "Bluetooth is resetting.")
        case .unknown:
            emit(.off, "Bluetooth is starting.")
        @unknown default:
            emit(.off, "Bluetooth reported a state this app does not handle yet.")
        }
    }

    private func reportIdleRadio(_ peripheral: CBPeripheralManager) {
        switch peripheral.state {
        case .poweredOn:
            emit(.off, "Bluetooth is on.")
        case .poweredOff:
            emit(.off, "Bluetooth is off. Turn it on in Settings.")
        case .unauthorized:
            emit(.failed, "Bluetooth permission is off for Cast Desk Remote. Allow it in Settings, Privacy & Security, Bluetooth.")
        case .unsupported:
            emit(.failed, "This iPhone cannot advertise as a Bluetooth peripheral.")
        case .resetting:
            emit(.off, "Bluetooth is resetting.")
        case .unknown:
            emit(.off, "Bluetooth is starting.")
        @unknown default:
            emit(.off, "Bluetooth reported a state this app does not handle yet.")
        }
    }

    func peripheralManager(_ peripheral: CBPeripheralManager, didAdd service: CBService, error: Error?) {
        guard wantsAdvertising else { return }
        let hid = BluetoothUUID.assigned(0x1812)
        let battery = BluetoothUUID.assigned(0x180F)
        if let error {
            let ns = error as NSError
            log("Could not publish \(service.uuid.uuidString): \(error.localizedDescription) (code \(ns.code)).")
            if service.uuid == hid && !keyboardOnly {
                keyboardOnly = true
                log("Publishing the keyboard only. D-pad, OK, Back, and typing still work. Volume, Home, Power, and media need the second report.")
                peripheral.add(makeHidService(includeConsumer: false))
                return
            }
            if service.uuid == battery {
                log("Battery level was not published. Advertising anyway.")
                beginAdvertising(peripheral)
                return
            }
            emit(.failed, "iOS refused the HID service. \(error.localizedDescription)")
            return
        }
        if service.uuid == hid {
            peripheral.add(makeBattery())
            return
        }
        beginAdvertising(peripheral)
    }

    func peripheralManagerDidStartAdvertising(_ peripheral: CBPeripheralManager, error: Error?) {
        guard wantsAdvertising else { return }
        if let error, shortAdvertisement {
            shortAdvertisement = false
            log("iOS rejected the 16-bit HID advertisement (\(error.localizedDescription)). Retrying with the long UUID. The Chromecast usually ignores that form.")
            peripheral.stopAdvertising()
            beginAdvertising(peripheral)
            return
        }
        if let error {
            emit(.failed, "Advertising failed. \(error.localizedDescription)")
            return
        }
        if subscribers > 0 {
            emit(.connected, "Chromecast is connected.")
            return
        }
        if shortAdvertisement {
            log("Advertising Cast Remote with HID service 1812. The G454V Searching for accessories screen requires appearance 0x0180 in that same packet. iOS 27 cannot send it, so the TV will usually leave this iPhone off the list. The Windows app sends both values together.")
            emit(.advertising, "Advertising. The G454V accessory screen usually hides this iPhone because iOS cannot send appearance 0x0180.")
        } else {
            emit(.advertising, "Advertising, with the HID service in the long form Google TV usually ignores.")
        }
    }

    func peripheralManager(_ peripheral: CBPeripheralManager, central: CBCentral, didSubscribeTo characteristic: CBCharacteristic) {
        _ = central
        subscribers += 1
        if characteristic === keyboardChar {
            pushKeyboard(on: peripheral)
        } else if characteristic === consumerChar {
            pushConsumer(on: peripheral)
        }
        emit(.connected, "Chromecast is connected.")
    }

    func peripheralManager(_ peripheral: CBPeripheralManager, central: CBCentral, didUnsubscribeFrom characteristic: CBCharacteristic) {
        _ = central
        _ = characteristic
        subscribers = max(0, subscribers - 1)
        guard wantsAdvertising, subscribers == 0 else { return }
        emit(.advertising, "Advertising. Look for Cast Remote on the Chromecast.")
    }

    func peripheralManager(_ peripheral: CBPeripheralManager, didReceiveRead request: CBATTRequest) {
        let data: Data
        if request.characteristic === keyboardChar {
            data = Data(keyboardReport)
        } else if request.characteristic === consumerChar {
            data = Data(consumerReport)
        } else if request.characteristic === protocolChar {
            data = Data([protocolMode])
        } else {
            peripheral.respond(to: request, withResult: .attributeNotFound)
            return
        }
        guard request.offset <= data.count else {
            peripheral.respond(to: request, withResult: .invalidOffset)
            return
        }
        request.value = data.subdata(in: request.offset..<data.count)
        peripheral.respond(to: request, withResult: .success)
    }

    func peripheralManager(_ peripheral: CBPeripheralManager, didReceiveWrite requests: [CBATTRequest]) {
        for request in requests {
            if request.characteristic === protocolChar, let byte = request.value?.first {
                protocolMode = byte
                if byte != HidDescriptor.reportProtocol {
                    log("The Chromecast selected boot protocol. Keys still go out as report-mode HID reports.")
                }
            }
            if request.characteristic.properties.contains(.write) {
                peripheral.respond(to: request, withResult: .success)
            }
        }
    }

    func peripheralManagerIsReady(toUpdateSubscribers peripheral: CBPeripheralManager) {
        if pendingKeyboard != nil {
            pushKeyboard(on: peripheral)
        }
        if pendingConsumer != nil {
            pushConsumer(on: peripheral)
        }
    }

    private func beginAdvertising(_ peripheral: CBPeripheralManager) {
        let uuid = shortAdvertisement ? CBUUID(string: "1812") : BluetoothUUID.assigned(0x1812)
        peripheral.startAdvertising([
            CBAdvertisementDataLocalNameKey: "Cast Remote",
            CBAdvertisementDataServiceUUIDsKey: [uuid],
        ])
    }

    private func makeHidService(includeConsumer: Bool) -> CBMutableService {
        let read: CBAttributePermissions = createdWithEncryption ? .readEncryptionRequired : .readable
        let write: CBAttributePermissions = createdWithEncryption ? .writeEncryptionRequired : .writeable
        let modePermissions: CBAttributePermissions = createdWithEncryption
            ? [.readEncryptionRequired, .writeEncryptionRequired]
            : [.readable, .writeable]
        let map = includeConsumer ? HidDescriptor.reportMap : HidDescriptor.keyboardReportMap

        let information = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A4A),
            properties: .read,
            value: Data(HidDescriptor.hidInformation),
            permissions: read
        )
        let reportMap = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A4B),
            properties: .read,
            value: Data(map),
            permissions: read
        )
        let control = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A4C),
            properties: .writeWithoutResponse,
            value: nil,
            permissions: write
        )
        let keyboard = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A4D),
            properties: [.read, .notify],
            value: nil,
            permissions: read
        )
        keyboard.descriptors = [reportReference(HidDescriptor.keyboardReportId)]
        let mode = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A4E),
            properties: [.read, .writeWithoutResponse],
            value: nil,
            permissions: modePermissions
        )

        var characteristics = [information, reportMap, control, keyboard, mode]
        keyboardChar = keyboard
        protocolChar = mode
        protocolMode = HidDescriptor.reportProtocol
        if includeConsumer {
            let consumer = CBMutableCharacteristic(
                type: BluetoothUUID.assigned(0x2A4D),
                properties: [.read, .notify],
                value: nil,
                permissions: read
            )
            consumer.descriptors = [reportReference(HidDescriptor.consumerReportId)]
            characteristics.append(consumer)
            consumerChar = consumer
        } else {
            consumerChar = nil
        }

        let service = CBMutableService(type: BluetoothUUID.assigned(0x1812), primary: true)
        service.characteristics = characteristics
        return service
    }

    private func makeBattery() -> CBMutableService {
        let read: CBAttributePermissions = createdWithEncryption ? .readEncryptionRequired : .readable
        let level = CBMutableCharacteristic(
            type: BluetoothUUID.assigned(0x2A19),
            properties: .read,
            value: Data([100]),
            permissions: read
        )
        let service = CBMutableService(type: BluetoothUUID.assigned(0x180F), primary: true)
        service.characteristics = [level]
        return service
    }

    private func reportReference(_ reportId: UInt8) -> CBMutableDescriptor {
        CBMutableDescriptor(
            type: BluetoothUUID.assigned(0x2908),
            value: Data([reportId, HidDescriptor.reportTypeInput])
        )
    }

    private func pushKeyboard(on peripheral: CBPeripheralManager) {
        guard let characteristic = keyboardChar else { return }
        if peripheral.updateValue(Data(keyboardReport), for: characteristic, onSubscribedCentrals: nil) {
            pendingKeyboard = nil
        } else {
            pendingKeyboard = keyboardReport
        }
    }

    private func pushConsumer(on peripheral: CBPeripheralManager) {
        guard let characteristic = consumerChar else {
            if !loggedConsumerGap {
                loggedConsumerGap = true
                log("Volume, Home, Power, and media keys are unavailable. The keyboard report is the one iOS published.")
            }
            return
        }
        if peripheral.updateValue(Data(consumerReport), for: characteristic, onSubscribedCentrals: nil) {
            pendingConsumer = nil
        } else {
            pendingConsumer = consumerReport
        }
    }

    private func emit(_ state: LinkState, _ message: String) {
        if !wantsAdvertising && state != .off { return }
        onState?(state, message)
    }

    private func log(_ line: String) {
        onLog?(line)
    }
}

enum BluetoothUUID {
    static func assigned(_ short: UInt16) -> CBUUID {
        CBUUID(string: String(format: "0000%04X-0000-1000-8000-00805F9B34FB", short))
    }
}
