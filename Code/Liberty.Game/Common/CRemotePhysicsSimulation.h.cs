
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

    ref uint sampleCount => ref CRemotePhysicsSimulation_state.sampleCount;

    ref double simulationTime => ref CRemotePhysicsSimulation_state.simulationTime;

    ref double convergeTime => ref CRemotePhysicsSimulation_state.convergeTime;

    ref double syncInterval => ref CRemotePhysicsSimulation_state.syncInterval;

    double GetSimulationTime()
    {
        return simulationTime;
    }

    uint GetSampleCount()
    {
        return sampleCount;
    }

    Vector GetLatestUpdate()
    {
        return position.GetSample(0);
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
    public double syncInterval;
}
