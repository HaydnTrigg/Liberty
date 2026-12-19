using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Network;

namespace Liberty.Client.RemoteServer;

public sealed class RemoteServerModule
{
    [AllowNull]
    public static RemoteServerModule Current { get => field ?? throw new InvalidOperationException("The remote transport is not loaded."); private set; }

    private RemoteServerModule(IClient? exeClient, Action<ConnectResult> handleConnectError)
    {
        Current = this;
        _handleConnectError = handleConnectError;
        _server.GameClient = exeClient;
        _server.GameChatClient = exeClient as IChatClient;
    }

    internal readonly Action<ConnectResult> _handleConnectError;

    public static void Load(IClient? exeClient, Action<ConnectResult> handleConnectError) =>
        _ = new RemoteServerModule(exeClient, handleConnectError);

    public static void Unload() => Current = null;

    internal PacketFactory? _packetFactory;

    internal readonly RemoteGameServer _server = new();
}
