namespace Liberty.Client.RemoteServer;

public sealed class RemoteServerModule
{
    public static RemoteServerModule Current { get; private set; } = null!;

    private RemoteServerModule(IClient? exeClient, global::System.Action<int> handleConnectError)
    {
        Current = this;
        _handleConnectError = handleConnectError;
        _server.GameClient = exeClient;
        _server.GameChatClient = exeClient as IChatClient;
    }

    internal readonly global::System.Action<int> _handleConnectError;

    public static void Load(IClient? exeClient, global::System.Action<int> handleConnectError) =>
        _ = new RemoteServerModule(exeClient, handleConnectError);

    public static void Unload() => Current = null!;

    internal PacketFactory? _packetFactory;

    internal readonly RemoteGameServer _server = new();
}
