
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CRemotePhysicsSimulation_cpp;

public partial class CRemotePhysicsSimulation_State
{
    public CRemotePhysicsSimulation_State()
    {
        ((CRemotePhysicsSimulation)this).Reset();
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public partial interface CRemotePhysicsSimulation
{
    private static CFile? tracef_trace;

    void tracef(string? format, params object?[] args)
    {
        if (!logging)
        {
            return;
        }

        string buffer = Text.Fit(CFormat.Sprintf(format!, args), 1024 - 1);

        if (!IsMPServer())
        {
            CFile? file = CFile.fopen("c:\\client.updates", "a+");
            if (file != null)
            {
                CFile.fprintf(file, "%s", buffer);
                CFile.fclose(file);
            }
        }
        else
        {
            if (tracef_trace == null)
            {
                tracef_trace = CFile.fopen("c:\\flservertrace.txt", "wt");
            }
            if (tracef_trace != null)
            {
                CFile.fputs(buffer, tracef_trace);
                CFile.fflush(tracef_trace);
            }
        }
    }

    void Reset()
    {
        Vector zero = new(0.0f, 0.0f, 0.0f);

        predictedVelocity = zero;
        blendStartVelocity = zero;
        blendEndVelocity = zero;
        predictedPosition = zero;
        sampleCount = 0;
        convergeTime = 0.0;
        simulationTime = 0.0;
        syncInterval = 0.0;
    }

    void RemoteUpdate(in Vector pos, in Quaternion orientation, double time)
    {
        RemoteUpdate_Own(this, pos, orientation, time);
    }

    static void RemoteUpdate_Own(CRemotePhysicsSimulation self, in Vector pos, in Quaternion orientation, double time)
    {
        Matrix3 matrix = new(orientation);

        self.position.AddSample(pos, time);
        self.orientationX.AddSample(matrix.GetI(), time);
        self.orientationY.AddSample(matrix.GetJ(), time);
        self.sampleCount++;
        self.blendStartVelocity = self.predictedVelocity;
        self.blendEndVelocity = self.position.ProjectVelocity(self.position.ConvergeTime());
        self.convergeTime = self.position.ConvergeTime();
        self.simulationTime = 0.0;
    }

    void Doit(double time)
    {
        simulationTime += time;
        position.Doit(time);
        orientationX.Doit(time);
        orientationY.Doit(time);
        orientationX.NormalizeProjectedPosition();
        orientationX.NormalizeTrackedPosition();
        orientationY.NormalizeProjectedPosition();
        orientationY.NormalizeTrackedPosition();

        Vector i = orientationX.GetProjectedPosition();
        Vector j = orientationY.GetProjectedPosition();
        j = j - i * Vector.Dot(i, j);
        j *= 1.0f / j.Magnitude();
        Vector k = Vector.Cross(i, j);
        predictedOrientation = new Quaternion(new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z));
        predictedPosition = position.GetProjectedPosition();
        if (simulationTime < convergeTime)
        {
            predictedVelocity = Vector.Lerp(blendStartVelocity, blendEndVelocity, (float)(simulationTime / convergeTime));
        }
        else
        {
            predictedVelocity = position.ProjectVelocity(simulationTime);
        }
    }

    bool CheckForSync(in Vector observer, in Vector pos, in Quaternion orientation)
    {
        if (simulationTime > syncInterval)
        {
            syncInterval = SYNC_INTERVAL_VALUE;
            return true;
        }

        double scale = 1.0;
        float distance = (observer - pos).Magnitude();
        if (distance > 500.0)
        {
            scale = distance * 0.002;
            if (scale > 10.0)
            {
                scale = 10.0;
            }
        }

        bool sync = false;
        if (position.CalcPosError(pos) > SYNC_POSITION_TOLERANCE * scale)
        {
            sync = true;
        }
        else
        {
            Matrix3 matrix = new(orientation);
            if (orientationX.CalcAngleError(matrix.GetI()) > SYNC_ORIENTATION_TOLERANCE ||
                orientationY.CalcAngleError(matrix.GetJ()) > SYNC_ORIENTATION_TOLERANCE)
            {
                sync = true;
            }
        }
        if (sync)
        {
            syncInterval = SYNC_INTERVAL_VALUE;
        }
        return sync;
    }
}

public partial class CRemotePhysicsController
{
    public CRemotePhysicsController(global::Liberty.Physics.PhysicsBody? @object, in global::Liberty.Physics.PhysicsGolemParms parms, in Vector position, in Vector velocity, in Quaternion orientation)
    {
        golem = global::Liberty.Physics.PhysicsGolem.Create(@object, parms, this);
        RemoteUpdate_Own(position, orientation, 0.0);
        CRemotePhysicsSimulation_state.predictedVelocity = velocity;
        this.@object = @object;
        CRemotePhysicsSimulation_state.sampleCount = 0;
    }

    public virtual void RemoteUpdate(in Vector position, in Quaternion orientation, double time)
    {
        RemoteUpdate_Own(position, orientation, time);
    }

    private void RemoteUpdate_Own(in Vector position, in Quaternion orientation, double time)
    {
        CRemotePhysicsSimulation.RemoteUpdate_Own(this, position, orientation, time);
        golem.Wake();
    }

    public void Predict(float delta, out Vector position, out Vector velocity, out Quaternion orientation)
    {
        ((CRemotePhysicsSimulation)this).Doit(delta);
        position = CRemotePhysicsSimulation_state.predictedPosition;
        velocity = CRemotePhysicsSimulation_state.predictedVelocity;
        orientation = CRemotePhysicsSimulation_state.predictedOrientation;
    }
}

internal static partial class CRemotePhysicsSimulation_cpp
{
    internal const double SYNC_POSITION_TOLERANCE = 2.0;
    internal const double SYNC_ORIENTATION_TOLERANCE = 0.5;
    internal const double SYNC_INTERVAL_VALUE = 5.0;
}
