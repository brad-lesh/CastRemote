namespace CastDeskRemote.Core;

public static class HidReports
{
    public static byte[] Keyboard(byte modifiers, byte usage)
    {
        var report = new byte[HidDescriptor.KeyboardReportLength];
        report[0] = modifiers;
        if (usage != 0)
            report[2] = usage;
        return report;
    }

    public static byte[] KeyboardRelease() => new byte[HidDescriptor.KeyboardReportLength];

    public static byte[] Consumer(string name)
    {
        var index = ConsumerButtons.IndexOf(name);
        var report = new byte[ConsumerButtons.ReportLength];
        var bit = 1 << index;
        for (var byteIndex = 0; byteIndex < report.Length; byteIndex++)
            report[byteIndex] = (byte)((bit >> (8 * byteIndex)) & 0xFF);
        return report;
    }

    public static byte[] ConsumerRelease() => new byte[ConsumerButtons.ReportLength];
}
