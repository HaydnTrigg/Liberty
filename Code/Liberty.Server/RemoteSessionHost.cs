namespace Liberty.Server;

public class RemoteSessionHost : SessionHost
{
    public override ClientConnection CreateClientConnection(uint connection)
    {
        return new RemoteClientConnection(this, connection);
    }
}
