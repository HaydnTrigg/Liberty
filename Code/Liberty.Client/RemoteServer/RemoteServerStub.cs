namespace Liberty.Client.RemoteServer;

public class RemoteServerStub : global::Liberty.Game.Network.ServerStub
{
    public override bool Startup(ServerStartupInfo info)
    {
        return false;
    }

    public override void Shutdown()
    {
    }

    public override void Update()
    {
    }

    public override void ElapseTime(float seconds)
    {
    }

    public override void Connect(string address, string? password)
    {
    }

    public override void Disconnect(ClientId client)
    {
    }

    public override void OnConnect(ClientId client)
    {
    }

    public override void PushToServer(Packet packet)
    {
    }
}
