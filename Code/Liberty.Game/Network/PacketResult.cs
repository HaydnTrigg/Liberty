namespace Liberty.Game.Network;

public static class PacketResult
{
    public const int Ok = 0;
    public const int InvalidArgument = 4;
    public const int WriteFailed = 22;
    public const int ReadFailed = 23;
    public const int TooLong = 74;
}
