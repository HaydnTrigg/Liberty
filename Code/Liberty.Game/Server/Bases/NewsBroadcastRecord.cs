namespace Liberty.Game.Server.Bases;

public class NewsBroadcastRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public NewsBroadcastProperties Properties = new();

    protected virtual void Destruct()
    {
        Properties.Delete();
    }

    public void Delete() => Destruct();

    public void Send(ClientId recipient)
    {
        ServerModule.Current.Client.SendUpdateNewsBroadcast(recipient, Properties);
    }

    public void Unsend(ClientId recipient)
    {
        ServerModule.Current.Client.SendDestroyNewsBroadcast(recipient, Properties.Base, Properties.Id);
    }
}
