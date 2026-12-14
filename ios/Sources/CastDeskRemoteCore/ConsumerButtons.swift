struct ConsumerButton: Equatable {
    var usage: UInt16
    var name: String
}

/// Consumer-control usages Android TV maps to remote keys.
/// Bit order in the HID report follows this list: index 0 is the least significant bit.
enum ConsumerButtons {
    static let volumeUp = "VolumeUp"
    static let volumeDown = "VolumeDown"
    static let mute = "Mute"
    static let power = "Power"
    static let menu = "Menu"
    static let home = "Home"
    static let search = "Search"
    static let playPause = "PlayPause"
    static let fastForward = "FastForward"
    static let rewind = "Rewind"

    static let all: [ConsumerButton] = [
        ConsumerButton(usage: 0x00E9, name: volumeUp),
        ConsumerButton(usage: 0x00EA, name: volumeDown),
        ConsumerButton(usage: 0x00E2, name: mute),
        ConsumerButton(usage: 0x0030, name: power),
        ConsumerButton(usage: 0x0040, name: menu),
        ConsumerButton(usage: 0x0223, name: home),
        ConsumerButton(usage: 0x0221, name: search),
        ConsumerButton(usage: 0x00CD, name: playPause),
        ConsumerButton(usage: 0x00B3, name: fastForward),
        ConsumerButton(usage: 0x00B4, name: rewind),
    ]

    static var paddingBits: Int { (8 - (all.count % 8)) % 8 }
    static var bitCount: Int { all.count + paddingBits }
    static var reportLength: Int { bitCount / 8 }

    static func index(of name: String) throws -> Int {
        guard let index = all.firstIndex(where: { $0.name == name }) else {
            throw RemoteInputError.unknownButton(name)
        }
        return index
    }
}
