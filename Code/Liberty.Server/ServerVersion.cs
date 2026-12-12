namespace Liberty.Server;

public static class ServerVersion
{
    public static void Set(uint major, uint minor, uint build)
    {
        s_packedVersion = (int)((build & 0xFFFF) | ((((major & 0xFF) << 8) | (minor & 0xFF)) << 16));
    }

    public static int Packed()
    {
        return s_packedVersion;
    }

    public static int Major()
    {
        return (s_packedVersion >> 24) & 0xFF;
    }

    public static int Minor()
    {
        return (s_packedVersion >> 16) & 0xFF;
    }

    public static int Build()
    {
        return s_packedVersion & 0xFFFF;
    }

    internal static int s_packedVersion = 0;
}
