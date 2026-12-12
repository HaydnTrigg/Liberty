namespace Liberty.Client;

public static class WaitResult
{
    public const int None = 0;
    public const int Received = 1;
    public const int Cancelled = 2;
    public const int SessionFull = 4;
    public const int ConnectFailed = 5;
    public const int InvalidPassword = 6;
}
