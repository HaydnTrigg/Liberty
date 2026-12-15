namespace Liberty.Game.Server.Bases;

public class AmbientScriptRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public AmbientScriptProperties Properties = new();

    public void Send(ClientId recipient)
    {
        ServerModule.Current.Client.SendUpdateAmbientScript(recipient, Properties);
    }

    public void Unsend(ClientId recipient)
    {
        ServerModule.Current.Client.SendDestroyAmbientScript(recipient, Properties.Room, Properties.Id);
    }
}
