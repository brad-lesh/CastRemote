/// Maps characters to a US HID keyboard. Android TV turns those usages into letters
/// with the keyboard layout selected on the Chromecast, which is US English during a fresh setup.
enum UsKeyboardLayout {
    struct Keystroke: Equatable {
        var modifiers: UInt8
        var usage: UInt8
    }

    private static let unshifted: [Character: UInt8] = [
        " ": 0x2C,
        "-": 0x2D,
        "=": 0x2E,
        "[": 0x2F,
        "]": 0x30,
        "\\": 0x31,
        ";": 0x33,
        "'": 0x34,
        "`": 0x35,
        ",": 0x36,
        ".": 0x37,
        "/": 0x38,
        "0": 0x27,
    ]

    private static let shifted: [Character: UInt8] = [
        "!": 0x1E,
        "@": 0x1F,
        "#": 0x20,
        "$": 0x21,
        "%": 0x22,
        "^": 0x23,
        "&": 0x24,
        "*": 0x25,
        "(": 0x26,
        ")": 0x27,
        "_": 0x2D,
        "+": 0x2E,
        "{": 0x2F,
        "}": 0x30,
        "|": 0x31,
        ":": 0x33,
        "\"": 0x34,
        "~": 0x35,
        "<": 0x36,
        ">": 0x37,
        "?": 0x38,
    ]

    static func map(_ value: Character) -> Keystroke? {
        if value == "\n" || value == "\r" {
            return Keystroke(modifiers: 0, usage: RemoteKeyboard.enter)
        }
        if value == "\t" {
            return Keystroke(modifiers: 0, usage: RemoteKeyboard.tab)
        }
        if let scalar = value.unicodeScalars.first, value.unicodeScalars.count == 1 {
            let code = scalar.value
            if (97...122).contains(code) {
                return Keystroke(modifiers: 0, usage: UInt8(0x04 + code - 97))
            }
            if (65...90).contains(code) {
                return Keystroke(modifiers: RemoteKeyboard.leftShift, usage: UInt8(0x04 + code - 65))
            }
            if (49...57).contains(code) {
                return Keystroke(modifiers: 0, usage: UInt8(0x1E + code - 49))
            }
        }
        if let usage = unshifted[value] {
            return Keystroke(modifiers: 0, usage: usage)
        }
        if let usage = shifted[value] {
            return Keystroke(modifiers: RemoteKeyboard.leftShift, usage: usage)
        }
        return nil
    }
}
