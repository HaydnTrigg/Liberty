namespace Liberty.Game.Content;

public class LockedGate
{
    public LockedGate(ObjectId gate, VectorSet<ClientId> clients)
    {
        this.Gate = gate;
        this.Clients.Clear();
        this.Clients.AddRange(clients);
    }

    public bool IsLocked(ClientId client)
    {
        return Clients.Contains(ClientId.All) || Clients.Contains(client);
    }

    public ObjectId Gate;

    public VectorSet<ClientId> Clients = new();
}
