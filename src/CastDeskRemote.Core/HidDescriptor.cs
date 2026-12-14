namespace CastDeskRemote.Core;

public static class HidDescriptor
{
    public const byte KeyboardReportId = 1;
    public const byte ConsumerReportId = 2;
    public const int KeyboardReportLength = 8;
    public const byte ReportProtocol = 0x01;
    public const byte ReportTypeInput = 0x01;

    /// <summary>bcdHID 1.11, no country code, remote-wake and normally-connectable.</summary>
    public static byte[] HidInformation { get; } = [0x11, 0x01, 0x00, 0x03];

    public static byte[] ReportMap { get; } = Build();

    static HidDescriptor()
    {
        var bits = HidReportSizer.InputBits(ReportMap);
        if (!bits.TryGetValue(KeyboardReportId, out var keyboard) || keyboard != KeyboardReportLength * 8)
        {
            throw new InvalidOperationException(
                $"Keyboard report is {keyboard} bits; the payload is {KeyboardReportLength} bytes.");
        }

        if (!bits.TryGetValue(ConsumerReportId, out var consumer) || consumer != ConsumerButtons.BitCount)
        {
            throw new InvalidOperationException(
                $"Consumer report is {consumer} bits; the button list is {ConsumerButtons.BitCount} bits.");
        }
    }

    private static byte[] Build()
    {
        var bytes = new List<byte>();
        AddKeyboard(bytes);
        AddConsumer(bytes);
        return bytes.ToArray();
    }

    private static void AddKeyboard(List<byte> bytes)
    {
        bytes.AddRange(
        [
            0x05, 0x01,
            0x09, 0x06,
            0xA1, 0x01,
            0x85, KeyboardReportId,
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
        ]);
    }

    private static void AddConsumer(List<byte> bytes)
    {
        bytes.AddRange(
        [
            0x05, 0x0C,
            0x09, 0x01,
            0xA1, 0x01,
            0x85, ConsumerReportId,
            0x15, 0x00,
            0x25, 0x01,
            0x75, 0x01,
            0x95, (byte)ConsumerButtons.All.Count,
        ]);

        foreach (var button in ConsumerButtons.All)
            AddUsage(bytes, button.Usage);

        bytes.Add(0x81);
        bytes.Add(0x02);

        if (ConsumerButtons.PaddingBits > 0)
        {
            bytes.Add(0x95);
            bytes.Add((byte)ConsumerButtons.PaddingBits);
            bytes.Add(0x81);
            bytes.Add(0x03);
        }

        bytes.Add(0xC0);
    }

    private static void AddUsage(List<byte> bytes, ushort usage)
    {
        if (usage <= 0xFF)
        {
            bytes.Add(0x09);
            bytes.Add((byte)usage);
            return;
        }

        bytes.Add(0x0A);
        bytes.Add((byte)(usage & 0xFF));
        bytes.Add((byte)(usage >> 8));
    }
}
