namespace Liberty.Game.Common;

public interface IRemotePhysicsSimulation
{
    RemotePhysicsSimulationState SimulationState { get; }

    ref DeadReckonedVector Position => ref SimulationState.Position;

    ref DeadReckonedVector OrientationX => ref SimulationState.OrientationX;

    ref DeadReckonedVector OrientationY => ref SimulationState.OrientationY;

    ref Vector PredictedVelocity => ref SimulationState.PredictedVelocity;

    ref Vector BlendStartVelocity => ref SimulationState.BlendStartVelocity;

    ref Vector BlendEndVelocity => ref SimulationState.BlendEndVelocity;

    ref uint SampleCount => ref SimulationState.SampleCount;

    ref double SimulationTime => ref SimulationState.SimulationTime;

    ref double ConvergeTime => ref SimulationState.ConvergeTime;

    ref double SyncInterval => ref SimulationState.SyncInterval;

    double GetSimulationTime()
    {
        return SimulationTime;
    }

    uint GetSampleCount()
    {
        return SampleCount;
    }

    Vector GetLatestUpdate()
    {
        return Position.GetSample(0);
    }

    void Reset()
    {
        Vector zero = new(0.0f, 0.0f, 0.0f);

        PredictedVelocity = zero;
        BlendStartVelocity = zero;
        BlendEndVelocity = zero;
        SimulationState.PredictedPosition = zero;
        SampleCount = 0;
        ConvergeTime = 0.0;
        SimulationTime = 0.0;
        SyncInterval = 0.0;
    }

    void RemoteUpdate(in Vector position, in Quaternion orientation, double time)
    {
        RemoteUpdateOwn(this, position, orientation, time);
    }

    static void RemoteUpdateOwn(IRemotePhysicsSimulation self, in Vector position, in Quaternion orientation, double time)
    {
        Matrix3 matrix = new(orientation);

        self.Position.AddSample(position, time);
        self.OrientationX.AddSample(matrix.GetI(), time);
        self.OrientationY.AddSample(matrix.GetJ(), time);
        self.SampleCount++;
        self.BlendStartVelocity = self.PredictedVelocity;
        self.BlendEndVelocity = self.Position.ProjectVelocity(self.Position.GetConvergeTime());
        self.ConvergeTime = self.Position.GetConvergeTime();
        self.SimulationTime = 0.0;
    }

    void Advance(double time)
    {
        SimulationTime += time;
        Position.Advance(time);
        OrientationX.Advance(time);
        OrientationY.Advance(time);
        OrientationX.NormalizeProjectedPosition();
        OrientationX.NormalizeTrackedPosition();
        OrientationY.NormalizeProjectedPosition();
        OrientationY.NormalizeTrackedPosition();

        Vector xAxis = OrientationX.GetProjectedPosition();
        Vector yAxis = OrientationY.GetProjectedPosition();
        yAxis = yAxis - xAxis * Vector.Dot(xAxis, yAxis);
        yAxis *= 1.0f / yAxis.Magnitude();
        Vector zAxis = Vector.Cross(xAxis, yAxis);
        SimulationState.PredictedOrientation = new Quaternion(new Matrix3(xAxis.X, yAxis.X, zAxis.X, xAxis.Y, yAxis.Y, zAxis.Y, xAxis.Z, yAxis.Z, zAxis.Z));
        SimulationState.PredictedPosition = Position.GetProjectedPosition();
        if (SimulationTime < ConvergeTime)
        {
            PredictedVelocity = Vector.Lerp(BlendStartVelocity, BlendEndVelocity, (float)(SimulationTime / ConvergeTime));
        }
        else
        {
            PredictedVelocity = Position.ProjectVelocity(SimulationTime);
        }
    }

    bool CheckForSync(in Vector observer, in Vector position, in Quaternion orientation)
    {
        if (SimulationTime > SyncInterval)
        {
            SyncInterval = RemotePhysicsSimulationState.SyncPeriod;
            return true;
        }

        double scale = 1.0;
        float distance = (observer - position).Magnitude();
        if (distance > 500.0)
        {
            scale = distance * 0.002;
            if (scale > 10.0)
            {
                scale = 10.0;
            }
        }

        bool sync = false;
        if (Position.PositionError(position) > RemotePhysicsSimulationState.SyncPositionTolerance * scale)
        {
            sync = true;
        }
        else
        {
            Matrix3 matrix = new(orientation);
            if (OrientationX.AngleError(matrix.GetI()) > RemotePhysicsSimulationState.SyncOrientationTolerance ||
                OrientationY.AngleError(matrix.GetJ()) > RemotePhysicsSimulationState.SyncOrientationTolerance)
            {
                sync = true;
            }
        }
        if (sync)
        {
            SyncInterval = RemotePhysicsSimulationState.SyncPeriod;
        }
        return sync;
    }
}
