using System;
using System.Diagnostics.CodeAnalysis;
namespace Liberty.Client.RpcLocal;

public sealed class RpcLocalModule
{
    [AllowNull]
    public static RpcLocalModule Current { get => field ?? throw new InvalidOperationException("The local transport is not loaded."); private set; }

    private RpcLocalModule()
    {
        Current = this;
    }

    public static void Load() => _ = new RpcLocalModule();

    public static void Unload() => Current = null;

    internal readonly LocalClient _client = new();
    internal readonly LocalServerStub _serverStub = new();

    internal PacketFactory? _packetFactory;

    public static PacketQueue? GetConnection()
    {
        return RpcLocalModule.Current._queue;
    }

    internal ServerModule? _serverModule;
    internal IServer? _server;
    internal PacketQueue? _queue;
}
