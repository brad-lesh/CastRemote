enum HidDescriptor {
    static let keyboardReportId: UInt8 = 1
    static let consumerReportId: UInt8 = 2
    static let keyboardReportLength = 8
    static let reportProtocol: UInt8 = 0x01
    static let reportTypeInput: UInt8 = 0x01

    /// bcdHID 1.11, no country code, remote-wake and normally-connectable.
    static let hidInformation: [UInt8] = [0x11, 0x01, 0x00, 0x03]

    /// Keyboard collection only. Used when iOS rejects a second Report characteristic.
    static let keyboardReportMap: [UInt8] = {
        let bytes = keyboardCollection()
        let bits = try! HidReportSizer.inputBits(bytes)
        precondition(bits[keyboardReportId] == keyboardReportLength * 8)
        return bytes
    }()

    static let reportMap: [UInt8] = {
        let bytes = keyboardCollection() + consumerCollection()
        let bits = try! HidReportSizer.inputBits(bytes)
        precondition(bits[keyboardReportId] == keyboardReportLength * 8)
        precondition(bits[consumerReportId] == ConsumerButtons.bitCount)
        return bytes
    }()

    private static func keyboardCollection() -> [UInt8] {
        [
            0x05, 0x01,
            0x09, 0x06,
            0xA1, 0x01,
            0x85, keyboardReportId,
            0x05, 0x07,
            0x19, 0xE0,
            0x29, 0xE7,
            0x15, 0x00,
            0x25, 0x01,
            0x75, 0x01,
            0x95, 0x08,
            0x81, 0x02,
            0x95, 0x01,
            0x75, 0x08,
            0x81, 0x01,
            0x95, 0x06,
            0x75, 0x08,
            0x15, 0x00,
            0x25, 0x65,
            0x05, 0x07,
            0x19, 0x00,
            0x29, 0x65,
            0x81, 0x00,
            0xC0,
        ]
    }

    private static func consumerCollection() -> [UInt8] {
        var bytes: [UInt8] = [
            0x05, 0x0C,
            0x09, 0x01,
            0xA1, 0x01,
            0x85, consumerReportId,
            0x15, 0x00,
            0x25, 0x01,
            0x75, 0x01,
            0x95, UInt8(ConsumerButtons.all.count),
        ]
        for button in ConsumerButtons.all {
            bytes.append(contentsOf: usageItem(button.usage))
        }
        bytes.append(contentsOf: [0x81, 0x02])
        if ConsumerButtons.paddingBits > 0 {
            bytes.append(contentsOf: [0x95, UInt8(ConsumerButtons.paddingBits), 0x81, 0x03])
        }
        bytes.append(0xC0)
        return bytes
    }

    private static func usageItem(_ usage: UInt16) -> [UInt8] {
        if usage <= 0xFF {
            return [0x09, UInt8(usage)]
        }
        return [0x0A, UInt8(usage & 0xFF), UInt8(usage >> 8)]
    }
}
