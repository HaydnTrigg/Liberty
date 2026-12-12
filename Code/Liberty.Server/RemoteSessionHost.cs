namespace Liberty.Server;

public class RemoteSessionHost : SessionHost
{
    public override ClientConnection CreateClientConnection()
    {
        return new RemoteClientConnection();
    }
}
