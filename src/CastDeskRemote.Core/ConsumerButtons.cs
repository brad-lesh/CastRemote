namespace CastDeskRemote.Core;

public readonly record struct ConsumerButton(ushort Usage, string Name);

/// <summary>
/// Consumer-control usages Android TV maps to remote keys.
/// Bit order in the HID report follows this list: index 0 is the least significant bit.
/// </summary>
public static class ConsumerButtons
{
    public const string VolumeUp = "VolumeUp";
    public const string VolumeDown = "VolumeDown";
    public const string Mute = "Mute";
    public const string Power = "Power";
    public const string Menu = "Menu";
    public const string Home = "Home";
    public const string Search = "Search";
    public const string PlayPause = "PlayPause";
    public const string FastForward = "FastForward";
    public const string Rewind = "Rewind";

    public static readonly IReadOnlyList<ConsumerButton> All =
    [
        new(0x00E9, VolumeUp),
        new(0x00EA, VolumeDown),
        new(0x00E2, Mute),
        new(0x0030, Power),
        new(0x0040, Menu),
        new(0x0223, Home),
        new(0x0221, Search),
        new(0x00CD, PlayPause),
        new(0x00B3, FastForward),
        new(0x00B4, Rewind),
    ];

    public static int PaddingBits => (8 - (All.Count % 8)) % 8;

    public static int BitCount => All.Count + PaddingBits;

    public static int ReportLength => BitCount / 8;

    public static int IndexOf(string name)
    {
        for (var index = 0; index < All.Count; index++)
        {
            if (All[index].Name == name)
                return index;
        }

        throw new ArgumentException($"Unknown consumer button '{name}'.", nameof(name));
    }
}
