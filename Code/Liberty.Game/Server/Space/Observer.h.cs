
namespace Liberty.Game.Server;

public partial class RemoteObject
{
    public RemoteObject()
    {
        @object = null;
        created = false;
    }

    public GameObject? @object;
    public CRemotePhysicsSimulation sim = new CRemotePhysicsSimulation_State();
    public bool created;

    protected virtual void Destruct()
    {
        sim.CRemotePhysicsSimulation_state.Delete();
    }

    public void Delete() => Destruct();
}

public partial class Observer
{

    public global::System.Collections.Generic.List<RemoteObject> remotes = new();
    public global::System.Collections.Generic.SortedSet<uint> damaged = new();
    public bool leaving;
    public double time;
    public uint client;
    public Vector position;
}
