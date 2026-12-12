namespace Liberty.Game.Server.Bases;

public class BehaviorRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Behavior.Id;
    }

    public ScriptBehavior Behavior = new();

    protected virtual void Destruct()
    {
        Behavior.Delete();
    }

    public void Delete() => Destruct();

    public void Send(uint recipient)
    {
        ServerModule.Current._client.SendScriptBehavior(recipient, Behavior);
    }

    public void Unsend(uint recipient)
    {
        ServerModule.Current._client.SendDestroyScriptBehavior(recipient, Behavior.Room, Behavior.Id);
    }

    public static void SendComplete(uint recipient, uint room)
    {
        ServerModule.Current._client.SendCompleteScriptBehaviorList(recipient, room);
    }
}
