
namespace Liberty.Game.Common;

public partial interface CRemotePhysicsSimulation
{
    CRemotePhysicsSimulation_State CRemotePhysicsSimulation_state { get; }

    ref CDeadReckonedVector position => ref CRemotePhysicsSimulation_state.position;

    ref CDeadReckonedVector orientationX => ref CRemotePhysicsSimulation_state.orientationX;

    ref CDeadReckonedVector orientationY => ref CRemotePhysicsSimulation_state.orientationY;

    ref Vector predictedVelocity => ref CRemotePhysicsSimulation_state.predictedVelocity;

    ref Vector blendStartVelocity => ref CRemotePhysicsSimulation_state.blendStartVelocity;

    ref Vector blendEndVelocity => ref CRemotePhysicsSimulation_state.blendEndVelocity;

    ref Quaternion predictedOrientation => ref CRemotePhysicsSimulation_state.predictedOrientation;

    ref Vector predictedPosition => ref CRemotePhysicsSimulation_state.predictedPosition;

    ref uint sampleCount => ref CRemotePhysicsSimulation_state.sampleCount;

    ref double simulationTime => ref CRemotePhysicsSimulation_state.simulationTime;

    ref double convergeTime => ref CRemotePhysicsSimulation_state.convergeTime;

    ref double unknown2D0 => ref CRemotePhysicsSimulation_state.unknown2D0;

    ref double syncInterval => ref CRemotePhysicsSimulation_state.syncInterval;

    ref bool logging => ref CRemotePhysicsSimulation_state.logging;

    double GetSimulationTime()
    {
        return simulationTime;
    }

    double CalcPositionError(in Vector position)
    {
        return this.position.CalcPosError(position);
    }

    uint GetSampleCount()
    {
        return sampleCount;
    }

    Vector GetLatestUpdate()
    {
        return position.GetSample(0);
    }

    Vector GetSample(int index)
    {
        return position.GetSample(index);
    }

    void SetLogging(bool on)
    {
        logging = on;
    }
}

public partial class CRemotePhysicsSimulation_State : CRemotePhysicsSimulation
{
    CRemotePhysicsSimulation_State CRemotePhysicsSimulation.CRemotePhysicsSimulation_state => this;

    public CDeadReckonedVector position = new();
    public CDeadReckonedVector orientationX = new();
    public CDeadReckonedVector orientationY = new();
    public Vector predictedVelocity;
    public Vector blendStartVelocity;
    public Vector blendEndVelocity;
    public Quaternion predictedOrientation;
    public Vector predictedPosition;
    public uint sampleCount;
    public double simulationTime;
    public double convergeTime;
    public double unknown2D0;
    public double syncInterval;
    public bool logging;
}
