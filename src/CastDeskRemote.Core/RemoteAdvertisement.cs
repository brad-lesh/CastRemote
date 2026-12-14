using System.Text;

namespace CastDeskRemote.Core;

/// <summary>
/// One legacy advertising packet for the G454V "Searching for accessories" screen.
/// That scan keeps a report only when it contains both the HID service and a remote appearance.
/// A second packet that carries only one of those is ignored.
/// </summary>
public static class RemoteAdvertisement
{
    public const string LocalName = "Cast Remote";
    public const ushort Appearance = 0x0180;

    public readonly record struct Field(byte Type, byte[] Value);

    public static IReadOnlyList<Field> Fields { get; } =
    [
        new(0x01, [0x06]),
        new(0x03, [0x12, 0x18]),
        new(0x19, [0x80, 0x01]),
        new(0x09, Encoding.UTF8.GetBytes(LocalName)),
    ];

    public static byte[] LegacyPayload()
    {
        var bytes = new List<byte>();
        foreach (var field in Fields)
        {
            bytes.Add((byte)(field.Value.Length + 1));
            bytes.Add(field.Type);
            bytes.AddRange(field.Value);
        }

        return bytes.ToArray();
    }
}
