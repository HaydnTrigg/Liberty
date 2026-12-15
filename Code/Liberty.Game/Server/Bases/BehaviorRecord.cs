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

    public void Send(ClientId recipient)
    {
        ServerModule.Current.Client.SendScriptBehavior(recipient, Behavior);
    }

    public void Unsend(ClientId recipient)
    {
        ServerModule.Current.Client.SendDestroyScriptBehavior(recipient, Behavior.Room, Behavior.Id);
    }
}
