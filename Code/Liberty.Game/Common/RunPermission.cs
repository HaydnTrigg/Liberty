namespace Liberty.Game.Common;

public static class RunPermission
{
    public static void WaitForClient()
    {
        s_serverCanRun.Reset();
        if (!s_clientCanRun.Wait(5000))
        {
            s_clientCanRun.Set();
        }
    }

    public static void WaitForServer()
    {
        s_clientCanRun.Reset();
        if (!s_serverCanRun.Wait(500))
        {
            s_serverCanRun.Set();
        }
    }

    public static void GiveClient()
    {
        s_clientCanRun.Set();
    }

    public static void GiveServer()
    {
        s_serverCanRun.Set();
    }

    internal static readonly global::System.Threading.ManualResetEventSlim s_clientCanRun = new(true);

    internal static readonly global::System.Threading.ManualResetEventSlim s_serverCanRun = new(true);
}
