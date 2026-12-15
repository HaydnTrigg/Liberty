namespace Liberty.Game.Server.Bases;

public interface IBroadcastRecord
{
    uint GetId();

    void Send(ClientId recipient);

    void Unsend(ClientId recipient);

    void Delete()
    {
    }
}
