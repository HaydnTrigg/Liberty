namespace Liberty.Game.Common;

public class RemotePhysicsController : PhysicsSystem.ObjectController, IRemotePhysicsSimulation
{
    protected override void Destruct()
    {
        SimulationState.Delete();
        base.Destruct();
    }

    public RemotePhysicsSimulationState SimulationState { get; } = new();

    public RemotePhysicsController(global::Liberty.Physics.World.PhysicsBody? body, in global::Liberty.Physics.World.PhysicsGolemParameters parameters, in Vector position, in Vector velocity, in Quaternion orientation)
    {
        Golem = global::Liberty.Physics.World.PhysicsGolem.Create(body, parameters, this);
        ApplyRemoteUpdate(position, orientation, 0.0);
        SimulationState.PredictedVelocity = velocity;
        SimulationState.SampleCount = 0;
    }

    public virtual void RemoteUpdate(in Vector position, in Quaternion orientation, double time)
    {
        ApplyRemoteUpdate(position, orientation, time);
    }

    private void ApplyRemoteUpdate(in Vector position, in Quaternion orientation, double time)
    {
        IRemotePhysicsSimulation.RemoteUpdateOwn(this, position, orientation, time);
        Golem.Wake();
    }

    public void Predict(float delta, out Vector position, out Vector velocity, out Quaternion orientation)
    {
        ((IRemotePhysicsSimulation)this).Advance(delta);
        position = SimulationState.PredictedPosition;
        velocity = SimulationState.PredictedVelocity;
        orientation = SimulationState.PredictedOrientation;
    }
}
