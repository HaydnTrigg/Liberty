
namespace Liberty.Game.Common;

public partial class CDeadReckonedVector
{
    public CDeadReckonedVector()
    {
        Reset();
    }

    public double CalcPosError(in Vector position)
    {
        return (position - trackedPosition).Magnitude();
    }

    public double CalcAngleError(in Vector direction)
    {
        float lengths = trackedPosition.Magnitude() * direction.Magnitude();
        if (lengths <= 0.0f)
        {
            return 0.0;
        }
        float cosine = Vector.Dot(trackedPosition, direction) / lengths;
        cosine = cosine > 1.0f ? 1.0f : cosine < -1.0f ? -1.0f : cosine;
        return global::System.MathF.Acos(cosine);
    }

    public ref readonly Vector GetSample(int index)
    {
        return ref samples[index];
    }

    public void NormalizeProjectedPosition()
    {
        float length = projectedPosition.Magnitude();
        if (length > 0.00001f)
        {
            projectedPosition *= (float)(1.0 / length);
        }
    }

    public void NormalizeTrackedPosition()
    {
        float length = trackedPosition.Magnitude();
        if (length > 0.00001f)
        {
            trackedPosition *= (float)(1.0 / length);
        }
    }

    public Vector[] samples = new Vector[3];
    public double[] sampleTimes = new double[3];
    public Vector basePosition;
    public Vector blendBase;
    public Vector projectedPosition;
    public Vector trackedPosition;
    public Vector velocity;
    public Vector blendVelocity;
    public Vector projectedVelocity;
    public Vector acceleration;
    public Vector blendAcceleration;
    public int sampleCount;
    public double convergeTime;
    public double elapsedTime;
    public double maxCorrectiveConvergeTime;
}
