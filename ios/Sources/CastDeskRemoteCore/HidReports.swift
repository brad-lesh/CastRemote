enum HidReports {
    static func keyboard(modifiers: UInt8, usage: UInt8) -> [UInt8] {
        var report = [UInt8](repeating: 0, count: HidDescriptor.keyboardReportLength)
        report[0] = modifiers
        if usage != 0 {
            report[2] = usage
        }
        return report
    }

    static func keyboardRelease() -> [UInt8] {
        [UInt8](repeating: 0, count: HidDescriptor.keyboardReportLength)
    }

    static func consumer(_ name: String) throws -> [UInt8] {
        let index = try ConsumerButtons.index(of: name)
        var report = [UInt8](repeating: 0, count: ConsumerButtons.reportLength)
        let bit = 1 << index
        for byteIndex in 0..<report.count {
            report[byteIndex] = UInt8((bit >> (8 * byteIndex)) & 0xFF)
        }
        return report
    }

    static func consumerRelease() -> [UInt8] {
        [UInt8](repeating: 0, count: ConsumerButtons.reportLength)
    }
}
