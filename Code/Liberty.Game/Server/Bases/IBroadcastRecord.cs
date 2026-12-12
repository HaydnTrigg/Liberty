namespace Liberty.Game.Server.Bases;

public interface IBroadcastRecord
{
    uint GetId();

    void Send(uint recipient);

    void Unsend(uint recipient);

    static abstract void SendComplete(uint recipient, uint place);

    void Delete()
    {
    }
}
