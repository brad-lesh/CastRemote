import XCTest
@testable import CastDeskRemoteCore

final class HidAndKeyboardTests: XCTestCase {
    func testReportMapMatchesThePayloadSizes() throws {
        let bits = try HidReportSizer.inputBits(HidDescriptor.reportMap)
        XCTAssertEqual(HidDescriptor.keyboardReportLength * 8, bits[HidDescriptor.keyboardReportId])
        XCTAssertEqual(ConsumerButtons.bitCount, bits[HidDescriptor.consumerReportId])
        XCTAssertEqual(16, ConsumerButtons.bitCount)
        XCTAssertEqual(2, ConsumerButtons.reportLength)
    }

    func testKeyboardOnlyMapHasNoConsumerReport() throws {
        let bits = try HidReportSizer.inputBits(HidDescriptor.keyboardReportMap)
        XCTAssertEqual(64, bits[HidDescriptor.keyboardReportId])
        XCTAssertNil(bits[HidDescriptor.consumerReportId])
    }

    func testHomeUsageIsA16BitHidItem() {
        let map = HidDescriptor.reportMap
        var found = false
        if map.count >= 3 {
            for index in 0..<(map.count - 2) where map[index] == 0x0A && map[index + 1] == 0x23 && map[index + 2] == 0x02 {
                found = true
            }
        }
        XCTAssertTrue(found)
    }

    func testTruncatedDescriptorIsRejected() {
        XCTAssertThrowsError(try HidReportSizer.inputBits([0x05]))
    }

    func testShiftedLetterUsesTheSecondKeySlot() {
        let report = HidReports.keyboard(modifiers: RemoteKeyboard.leftShift, usage: 0x04)
        XCTAssertEqual([RemoteKeyboard.leftShift, 0x00, 0x04, 0, 0, 0, 0, 0], report)
        XCTAssertEqual([UInt8](repeating: 0, count: 8), HidReports.keyboardRelease())
    }

    func testEachConsumerButtonSetsOnlyItsOwnBit() throws {
        for index in [0, 1, 5, 9] {
            let report = try HidReports.consumer(ConsumerButtons.all[index].name)
            let value = Int(report[0]) | (Int(report[1]) << 8)
            XCTAssertEqual(1 << index, value)
            XCTAssertEqual([UInt8](repeating: 0, count: 2), HidReports.consumerRelease())
        }
    }

    func testKnownCharactersMapToUsUsages() {
        let cases: [(Character, UInt8, UInt8)] = [
            ("a", 0, 0x04),
            ("m", 0, 0x10),
            ("A", RemoteKeyboard.leftShift, 0x04),
            ("1", 0, 0x1E),
            ("!", RemoteKeyboard.leftShift, 0x1E),
            ("0", 0, 0x27),
            ("?", RemoteKeyboard.leftShift, 0x38),
            (" ", 0, 0x2C),
            ("_", RemoteKeyboard.leftShift, 0x2D),
            ("\n", 0, RemoteKeyboard.enter),
            ("\t", 0, RemoteKeyboard.tab),
        ]
        for (character, modifiers, usage) in cases {
            let mapped = UsKeyboardLayout.map(character)
            XCTAssertEqual(modifiers, mapped?.modifiers, "\(character)")
            XCTAssertEqual(usage, mapped?.usage, "\(character)")
        }
    }

    func testEveryPrintableAsciiCharacterMaps() {
        for scalar in UInt32(32)...UInt32(126) {
            let character = Character(UnicodeScalar(scalar)!)
            let mapped = UsKeyboardLayout.map(character)
            XCTAssertNotNil(mapped, "\(character)")
            XCTAssertNotEqual(0, mapped?.usage)
        }
    }

    func testCharactersOutsideTheUsKeyboardDoNotMap() {
        XCTAssertNil(UsKeyboardLayout.map("é"))
        XCTAssertNil(UsKeyboardLayout.map("€"))
    }

    func testUnknownConsumerButtonIsRejected() {
        XCTAssertThrowsError(try HidReports.consumer("YouTube"))
    }
}
