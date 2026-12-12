namespace Liberty.Game.Content;

public class LockedGate
{
    public LockedGate(uint gate, VectorSet<uint> clients)
    {
        this.Gate = gate;
        this.Clients.Clear();
        this.Clients.AddRange(clients);
    }

    public bool IsLocked(uint client)
    {
        return Clients.Contains(ObjectIds.All) || Clients.Contains(client);
    }

    public uint Gate;

    public VectorSet<uint> Clients = new();
}
