namespace Liberty.Client.RPCLocal;

public sealed partial class RpcLocalModule
{
    public static RpcLocalModule Current { get; private set; } = null!;

    private RpcLocalModule()
    {
        Current = this;
    }

    public static void Load() => _ = new RpcLocalModule();

    public static void Unload() => Current = null!;
}
