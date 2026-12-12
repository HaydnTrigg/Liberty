namespace Liberty.Game.Common;

public class RemotePhysicsSimulationState : IRemotePhysicsSimulation
{
    RemotePhysicsSimulationState IRemotePhysicsSimulation.SimulationState => this;

    public DeadReckonedVector Position = new();

    public DeadReckonedVector OrientationX = new();

    public DeadReckonedVector OrientationY = new();

    public Vector PredictedVelocity;

    public Vector BlendStartVelocity;

    public Vector BlendEndVelocity;

    public Quaternion PredictedOrientation;
    public Vector PredictedPosition;

    public uint SampleCount;

    public double SimulationTime;
    public double ConvergeTime;
    public double SyncInterval;

    public RemotePhysicsSimulationState()
    {
        ((IRemotePhysicsSimulation)this).Reset();
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    internal const double SyncPositionTolerance = 2.0;

    internal const double SyncOrientationTolerance = 0.5;

    internal const double SyncPeriod = 5.0;
}
