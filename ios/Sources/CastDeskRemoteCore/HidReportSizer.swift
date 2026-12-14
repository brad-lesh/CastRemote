/// Walks a HID report descriptor far enough to check input-report sizes.
enum HidReportSizer {
    static func inputBits(_ descriptor: [UInt8]) throws -> [UInt8: Int] {
        var bits: [UInt8: Int] = [:]
        var reportSize = 0
        var reportCount = 0
        var reportId: UInt8 = 0
        var index = 0

        while index < descriptor.count {
            let prefix = descriptor[index]
            index += 1
            if prefix == 0xFE {
                guard index + 2 <= descriptor.count else { throw RemoteInputError.truncatedDescriptor }
                let longSize = Int(descriptor[index])
                index += 2
                guard index + longSize <= descriptor.count else { throw RemoteInputError.truncatedDescriptor }
                index += longSize
                continue
            }

            let sizeCode = Int(prefix & 0x03)
            let dataSize = sizeCode == 3 ? 4 : sizeCode
            let type = (prefix >> 2) & 0x03
            let tag = (prefix >> 4) & 0x0F
            guard index + dataSize <= descriptor.count else { throw RemoteInputError.truncatedDescriptor }

            var data = 0
            for byteIndex in 0..<dataSize {
                data |= Int(descriptor[index]) << (8 * byteIndex)
                index += 1
            }

            if type == 1 {
                switch tag {
                case 7:
                    reportSize = data
                case 8:
                    reportId = UInt8(truncatingIfNeeded: data)
                case 9:
                    reportCount = data
                default:
                    break
                }
            } else if type == 0 && tag == 8 {
                bits[reportId, default: 0] += reportSize * reportCount
            }
        }

        return bits
    }
}
