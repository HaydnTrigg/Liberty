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

    public void Send(uint recipient)
    {
        ServerModule.Current._client.SendUpdateNewsBroadcast(recipient, Properties);
    }

    public void Unsend(uint recipient)
    {
        ServerModule.Current._client.SendDestroyNewsBroadcast(recipient, Properties.Base, Properties.Id);
    }

    public static void SendComplete(uint recipient, uint @base)
    {
        ServerModule.Current._client.SendCompleteNewsBroadcastList(recipient, @base);
    }
}
