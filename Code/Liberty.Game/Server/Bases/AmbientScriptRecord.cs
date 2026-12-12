namespace Liberty.Game.Server.Bases;

public class AmbientScriptRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public AmbientScriptProperties Properties = new();

    public void Send(uint recipient)
    {
        ServerModule.Current._client.SendUpdateAmbientScript(recipient, Properties);
    }

    public void Unsend(uint recipient)
    {
        ServerModule.Current._client.SendDestroyAmbientScript(recipient, Properties.Room, Properties.Id);
    }

    public static void SendComplete(uint recipient, uint room)
    {
        ServerModule.Current._client.SendCompleteAmbientScriptList(recipient, room);
    }
}
