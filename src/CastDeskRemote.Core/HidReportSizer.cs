namespace CastDeskRemote.Core;

/// <summary>Walks a HID report descriptor far enough to check input-report sizes.</summary>
public static class HidReportSizer
{
    public static IReadOnlyDictionary<byte, int> InputBits(ReadOnlySpan<byte> descriptor)
    {
        var bits = new Dictionary<byte, int>();
        var reportSize = 0;
        var reportCount = 0;
        byte reportId = 0;
        var index = 0;

        while (index < descriptor.Length)
        {
            var prefix = descriptor[index++];
            if (prefix == 0xFE)
            {
                if (index + 2 > descriptor.Length)
                    throw new ArgumentException("HID descriptor ended inside a long item.");

                var longSize = descriptor[index++];
                index++;
                if (index + longSize > descriptor.Length)
                    throw new ArgumentException("HID descriptor ended inside a long item.");

                index += longSize;
                continue;
            }

            var sizeCode = prefix & 0x03;
            var dataSize = sizeCode == 3 ? 4 : sizeCode;
            var type = (prefix >> 2) & 0x03;
            var tag = (prefix >> 4) & 0x0F;
            if (index + dataSize > descriptor.Length)
                throw new ArgumentException("HID descriptor ended inside an item.");

            var data = 0;
            for (var byteIndex = 0; byteIndex < dataSize; byteIndex++)
                data |= descriptor[index++] << (8 * byteIndex);

            if (type == 1)
            {
                switch (tag)
                {
                    case 7:
                        reportSize = data;
                        break;
                    case 8:
                        reportId = (byte)data;
                        break;
                    case 9:
                        reportCount = data;
                        break;
                }
            }
            else if (type == 0 && tag == 8)
            {
                bits.TryGetValue(reportId, out var existing);
                bits[reportId] = existing + (reportSize * reportCount);
            }
        }

        return bits;
    }
}
