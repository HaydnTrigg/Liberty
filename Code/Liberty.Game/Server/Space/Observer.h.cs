
namespace Liberty.Game.Server;

public partial class RemoteObject : IClone<RemoteObject>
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

    public RemoteObject Clone()
    {
        RemoteObject copy = new RemoteObject();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RemoteObject other)
    {
        @object = other.@object;
        CopySimulation(sim.CRemotePhysicsSimulation_state, other.sim.CRemotePhysicsSimulation_state);
        created = other.created;
    }

    private static void CopySimulation(CRemotePhysicsSimulation_State to, CRemotePhysicsSimulation_State from)
    {
        CopyDeadReckonedVector(to.position, from.position);
        CopyDeadReckonedVector(to.orientationX, from.orientationX);
        CopyDeadReckonedVector(to.orientationY, from.orientationY);
        to.predictedVelocity = from.predictedVelocity;
        to.blendStartVelocity = from.blendStartVelocity;
        to.blendEndVelocity = from.blendEndVelocity;
        to.predictedOrientation = from.predictedOrientation;
        to.predictedPosition = from.predictedPosition;
        to.sampleCount = from.sampleCount;
        to.simulationTime = from.simulationTime;
        to.convergeTime = from.convergeTime;
        to.unknown2D0 = from.unknown2D0;
        to.syncInterval = from.syncInterval;
        to.logging = from.logging;
    }

    private static void CopyDeadReckonedVector(CDeadReckonedVector to, CDeadReckonedVector from)
    {
        global::System.Array.Copy(from.samples, to.samples, 3);
        global::System.Array.Copy(from.sampleTimes, to.sampleTimes, 3);
        to.basePosition = from.basePosition;
        to.blendBase = from.blendBase;
        to.projectedPosition = from.projectedPosition;
        to.trackedPosition = from.trackedPosition;
        to.velocity = from.velocity;
        to.blendVelocity = from.blendVelocity;
        to.projectedVelocity = from.projectedVelocity;
        to.acceleration = from.acceleration;
        to.blendAcceleration = from.blendAcceleration;
        to.sampleCount = from.sampleCount;
        to.convergeTime = from.convergeTime;
        to.elapsedTime = from.elapsedTime;
        to.maxCorrectiveConvergeTime = from.maxCorrectiveConvergeTime;
    }
}

public partial class Observer
{

    public StdList<RemoteObject> remotes = new();
    public StdSet<uint> damaged = new();
    public bool leaving;
    public double time;
    public uint client;
    public Vector position;
}
