namespace CastDeskRemote.Core;

/// <summary>
/// Maps characters to a US HID keyboard. Android TV turns those usages into letters
/// with the keyboard layout selected on the Chromecast, which is US English during a fresh setup.
/// </summary>
public static class UsKeyboardLayout
{
    private static readonly Dictionary<char, byte> Unshifted = new()
    {
        [' '] = 0x2C,
        ['-'] = 0x2D,
        ['='] = 0x2E,
        ['['] = 0x2F,
        [']'] = 0x30,
        ['\\'] = 0x31,
        [';'] = 0x33,
        ['\''] = 0x34,
        ['`'] = 0x35,
        [','] = 0x36,
        ['.'] = 0x37,
        ['/'] = 0x38,
        ['0'] = 0x27,
    };

    private static readonly Dictionary<char, byte> Shifted = new()
    {
        ['!'] = 0x1E,
        ['@'] = 0x1F,
        ['#'] = 0x20,
        ['$'] = 0x21,
        ['%'] = 0x22,
        ['^'] = 0x23,
        ['&'] = 0x24,
        ['*'] = 0x25,
        ['('] = 0x26,
        [')'] = 0x27,
        ['_'] = 0x2D,
        ['+'] = 0x2E,
        ['{'] = 0x2F,
        ['}'] = 0x30,
        ['|'] = 0x31,
        [':'] = 0x33,
        ['"'] = 0x34,
        ['~'] = 0x35,
        ['<'] = 0x36,
        ['>'] = 0x37,
        ['?'] = 0x38,
    };

    public static bool TryMap(char value, out byte modifiers, out byte usage)
    {
        modifiers = 0;
        usage = 0;

        if (value is '\r' or '\n')
        {
            usage = RemoteKeyboard.Enter;
            return true;
        }

        if (value == '\t')
        {
            usage = RemoteKeyboard.Tab;
            return true;
        }

        if (value is >= 'a' and <= 'z')
        {
            usage = (byte)(0x04 + (value - 'a'));
            return true;
        }

        if (value is >= 'A' and <= 'Z')
        {
            modifiers = RemoteKeyboard.LeftShift;
            usage = (byte)(0x04 + (value - 'A'));
            return true;
        }

        if (value is >= '1' and <= '9')
        {
            usage = (byte)(0x1E + (value - '1'));
            return true;
        }

        if (Unshifted.TryGetValue(value, out usage))
            return true;

        if (Shifted.TryGetValue(value, out usage))
        {
            modifiers = RemoteKeyboard.LeftShift;
            return true;
        }

        usage = 0;
        return false;
    }
}
