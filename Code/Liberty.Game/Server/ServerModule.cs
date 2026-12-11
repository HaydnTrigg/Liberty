namespace Liberty.Game.Server;

public sealed partial class ServerModule
{
    public static ServerModule Current { get; private set; } = null!;

    private ServerModule()
    {
        Current = this;
    }

    private int loads;

    public static ServerModule Load()
    {
        if (Current == null)
        {
            _ = new ServerModule();
        }
        Current.loads++;
        return Current;
    }

    public void Free()
    {
        if (--loads == 0)
        {
            Current = null!;
        }
    }
}
