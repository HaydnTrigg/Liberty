namespace Liberty.Client.RemoteServer;

public class RemoteConnection : global::Liberty.Client.Network.SessionClient
{
    public override void OnReceive(byte[]? data, uint size)
    {
        if (data != null)
        {
            RemoteServerModule.Current._server.Receive(data, size);
        }
    }

    public override void OnConnect(global::Liberty.Network.ConnectResult result)
    {
        if (result != global::Liberty.Network.ConnectResult.Ok)
        {
            RemoteServerModule.Current._handleConnectError(result);
        }
    }

    public override void OnDisconnect()
    {
        RemoteServerModule.Current._server.Disconnected();
    }
}
