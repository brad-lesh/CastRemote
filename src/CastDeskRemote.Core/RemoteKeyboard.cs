namespace CastDeskRemote.Core;

/// <summary>HID keyboard usages Android TV treats as D-pad, OK, and Back.</summary>
public static class RemoteKeyboard
{
    public const byte LeftShift = 0x02;
    public const byte Enter = 0x28;
    public const byte Escape = 0x29;
    public const byte Backspace = 0x2A;
    public const byte Tab = 0x2B;
    public const byte Right = 0x4F;
    public const byte Left = 0x50;
    public const byte Down = 0x51;
    public const byte Up = 0x52;
}
