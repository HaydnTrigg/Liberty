namespace Liberty.Client.RemoteServer;

public sealed partial class RemoteServerModule
{
    public static RemoteServerModule Current { get; private set; } = null!;

    private RemoteServerModule(IClient? exeClient, global::System.Action<int> handleConnectError)
    {
        Current = this;
        this.handleConnectError = handleConnectError;

        Server.gameClient = exeClient;
        Server.gameChatClient = exeClient as IChatClient;
    }

    internal readonly global::System.Action<int> handleConnectError;

    public static void Load(IClient? exeClient, global::System.Action<int> handleConnectError) =>
        _ = new RemoteServerModule(exeClient, handleConnectError);

    public static void Unload() => Current = null!;
}
