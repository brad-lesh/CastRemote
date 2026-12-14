namespace CastDeskRemote;

public static class ChromecastLinks
{
    public static IChromecastLink Create()
    {
#if WINDOWS
        return new ChromecastBleLink();
#else
        return new WindowsOnlyLink();
#endif
    }
}
