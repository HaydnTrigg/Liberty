namespace Liberty.Game.Server.Space;

public class RemoteObject
{
    public RemoteObject()
    {
        Object = null;
        Created = false;
    }

    public ServerObject? Object;

    public IRemotePhysicsSimulation Simulation = new RemotePhysicsSimulationState();

    public bool Created;

    protected virtual void Destruct()
    {
        Simulation.SimulationState.Delete();
    }

    public void Delete() => Destruct();
}
