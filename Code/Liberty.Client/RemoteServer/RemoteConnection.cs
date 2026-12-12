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

    public override void OnConnect(int result)
    {
        if (result != 0)
        {
            RemoteServerModule.Current._handleConnectError(result);
        }
    }

    public override void OnDisconnect()
    {
        RemoteServerModule.Current._server.Disconnected();
    }
}
