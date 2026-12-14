using CastDeskRemote.Core;

namespace CastDeskRemote.Tests;

public class HidAndKeyboardTests
{
    [Fact]
    public void Report_map_matches_the_payload_sizes()
    {
        var bits = HidReportSizer.InputBits(HidDescriptor.ReportMap);
        Assert.Equal(HidDescriptor.KeyboardReportLength * 8, bits[HidDescriptor.KeyboardReportId]);
        Assert.Equal(ConsumerButtons.BitCount, bits[HidDescriptor.ConsumerReportId]);
        Assert.Equal(16, ConsumerButtons.BitCount);
        Assert.Equal(2, ConsumerButtons.ReportLength);
    }

    [Fact]
    public void Home_usage_is_a_16_bit_hid_item()
    {
        var map = HidDescriptor.ReportMap;
        var found = false;
        for (var index = 0; index < map.Length - 2; index++)
        {
            if (map[index] == 0x0A && map[index + 1] == 0x23 && map[index + 2] == 0x02)
                found = true;
        }

        Assert.True(found);
    }

    [Fact]
    public void Truncated_descriptor_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => HidReportSizer.InputBits([0x05]));
    }

    [Fact]
    public void Shifted_letter_uses_the_second_key_slot()
    {
        var report = HidReports.Keyboard(RemoteKeyboard.LeftShift, 0x04);
        Assert.Equal(new byte[] { RemoteKeyboard.LeftShift, 0x00, 0x04, 0, 0, 0, 0, 0 }, report);
        Assert.Equal(new byte[8], HidReports.KeyboardRelease());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(9)]
    public void Each_consumer_button_sets_only_its_own_bit(int index)
    {
        var report = HidReports.Consumer(ConsumerButtons.All[index].Name);
        var value = report[0] | (report[1] << 8);
        Assert.Equal(1 << index, value);
        Assert.Equal(new byte[2], HidReports.ConsumerRelease());
    }

    [Theory]
    [InlineData('a', 0, 0x04)]
    [InlineData('m', 0, 0x10)]
    [InlineData('A', RemoteKeyboard.LeftShift, 0x04)]
    [InlineData('1', 0, 0x1E)]
    [InlineData('!', RemoteKeyboard.LeftShift, 0x1E)]
    [InlineData('0', 0, 0x27)]
    [InlineData('?', RemoteKeyboard.LeftShift, 0x38)]
    [InlineData(' ', 0, 0x2C)]
    [InlineData('_', RemoteKeyboard.LeftShift, 0x2D)]
    public void Known_characters_map_to_us_usages(char character, byte modifiers, byte usage)
    {
        Assert.True(UsKeyboardLayout.TryMap(character, out var actualModifiers, out var actualUsage));
        Assert.Equal(modifiers, actualModifiers);
        Assert.Equal(usage, actualUsage);
    }

    [Fact]
    public void Every_printable_ascii_character_maps()
    {
        for (var character = ' '; character <= '~'; character++)
        {
            Assert.True(UsKeyboardLayout.TryMap(character, out _, out var usage), $"'{character}'");
            Assert.NotEqual(0, usage);
        }
    }

    [Fact]
    public void Characters_outside_the_us_keyboard_do_not_map()
    {
        Assert.False(UsKeyboardLayout.TryMap('é', out _, out _));
        Assert.False(UsKeyboardLayout.TryMap('€', out _, out _));
    }

    [Fact]
    public void Unknown_consumer_button_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => HidReports.Consumer("YouTube"));
    }

    [Fact]
    public void Discovery_packet_carries_hid_and_remote_appearance_together()
    {
        var payload = RemoteAdvertisement.LegacyPayload();
        Assert.True(payload.Length <= 31, $"payload is {payload.Length} bytes");
        Assert.True(Contains(payload, [0x03, 0x12, 0x18]));
        Assert.True(Contains(payload, [0x03, 0x19, 0x80, 0x01]));
        Assert.True(Contains(payload, System.Text.Encoding.UTF8.GetBytes(RemoteAdvertisement.LocalName)));
        Assert.Equal("Cast Remote", RemoteAdvertisement.LocalName);
    }

    private static bool Contains(byte[] haystack, byte[] needle)
    {
        for (var index = 0; index <= haystack.Length - needle.Length; index++)
        {
            if (haystack.AsSpan(index, needle.Length).SequenceEqual(needle))
                return true;
        }

        return false;
    }
}
