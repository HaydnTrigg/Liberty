namespace Liberty.Game.Server.Bases;

public class BroadcastRecord
{
    public bool IsFor(ClientId recipient)
    {
        return recipient == ClientId.None || Client == ClientId.All || Client == recipient;
    }

    public ClientId Client;

    public bool Changed = false;
}
