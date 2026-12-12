namespace Liberty.Game.Common;

public class DeadReckonedVector
{
    public DeadReckonedVector()
    {
        Reset();
    }

    public double PositionError(in Vector position)
    {
        return (position - TrackedPosition).Magnitude();
    }

    public double AngleError(in Vector direction)
    {
        float lengths = TrackedPosition.Magnitude() * direction.Magnitude();
        if (lengths <= 0.0f)
        {
            return 0.0;
        }
        float cosine = Vector.Dot(TrackedPosition, direction) / lengths;
        cosine = cosine > 1.0f ? 1.0f : cosine < -1.0f ? -1.0f : cosine;
        return global::System.MathF.Acos(cosine);
    }

    public ref readonly Vector GetSample(int index)
    {
        return ref Samples[index];
    }

    public void NormalizeProjectedPosition()
    {
        float length = ProjectedPosition.Magnitude();
        if (length > 0.00001f)
        {
            ProjectedPosition *= (float)(1.0 / length);
        }
    }

    public void NormalizeTrackedPosition()
    {
        float length = TrackedPosition.Magnitude();
        if (length > 0.00001f)
        {
            TrackedPosition *= (float)(1.0 / length);
        }
    }

    public Vector[] Samples = new Vector[3];
    public double[] SampleTimes = new double[3];
    public Vector BasePosition;
    public Vector BlendBase;
    public Vector ProjectedPosition;
    public Vector TrackedPosition;
    public Vector Velocity;
    public Vector BlendVelocity;
    public Vector ProjectedVelocity;
    public Vector Acceleration;
    public Vector BlendAcceleration;
    public int SampleCount;
    public double ConvergeTime;
    public double ElapsedTime;
    public double MaxCorrectiveConvergeTime;

    public void Reset()
    {
        Vector zero = new(0.0f, 0.0f, 0.0f);

        Samples[0] = Samples[1] = Samples[2] = zero;
        BasePosition = zero;
        Velocity = zero;
        Acceleration = zero;
        BlendBase = zero;
        BlendVelocity = zero;
        BlendAcceleration = zero;
        ProjectedVelocity = zero;
        ProjectedPosition = zero;
        TrackedPosition = zero;
        SampleCount = 0;
        ConvergeTime = 0.0;
        ElapsedTime = 0.0;
        MaxCorrectiveConvergeTime = 0.25;
    }

    public void AddSample(in Vector sample, double time)
    {
        if (SampleCount == 0)
        {
            Samples[0] = Samples[1] = Samples[2] = sample;
            SampleTimes[0] = SampleTimes[1] = SampleTimes[2] = time;
        }
        else
        {
            if (SampleCount != 1)
            {
                Samples[2] = Samples[1];
                SampleTimes[2] = SampleTimes[1];
            }
            Samples[1] = Samples[0];
            Samples[0] = sample;
            SampleTimes[1] = SampleTimes[0];
            SampleTimes[0] = time;
        }
        SampleCount++;

        double latestInterval = time - SampleTimes[1];
        double previousInterval = SampleTimes[1] - SampleTimes[2];
        double bothIntervals = previousInterval + latestInterval;
        BasePosition = Samples[0];

        double behind = ElapsedTime - latestInterval;
        if (behind < 0.0)
        {
            behind = 0.0;
        }
        double span = behind + latestInterval;
        ConvergeTime = latestInterval;

        Vector newestSample = Samples[0];
        Vector middleSample = Samples[1];
        Vector oldestSample = Samples[2];
        Vector newestToMiddle = middleSample - newestSample;
        Vector oldestToMiddle = middleSample - oldestSample;
        double newestToMiddleLength = newestToMiddle.Magnitude();
        double oldestToMiddleLength = oldestToMiddle.Magnitude();

        bool linear = false;
        bool parabola = false;
        if (latestInterval == 0.0 || previousInterval == 0.0 || newestToMiddleLength == 0.0 || oldestToMiddleLength == 0.0)
        {
            linear = true;
        }
        else
        {
            newestToMiddle /= (float)newestToMiddleLength;
            oldestToMiddle /= (float)oldestToMiddleLength;

            double cosine = Vector.Dot(newestToMiddle, oldestToMiddle);
            if (!(cosine > 0.0))
            {
                if (cosine < -0.996194)
                {
                    linear = true;
                }

                double inverseIntervalProduct = 1.0 / (bothIntervals * previousInterval);
                double oldestVelocityWeight = inverseIntervalProduct * latestInterval;
                double middleVelocityWeight = 1.0 / previousInterval + 1.0 / latestInterval;
                double newestVelocityWeight = 1.0 / bothIntervals + 1.0 / latestInterval;
                Velocity = oldestSample * (float)oldestVelocityWeight - middleSample * (float)middleVelocityWeight + newestSample * (float)newestVelocityWeight;

                double oldestAccelerationWeight = inverseIntervalProduct + inverseIntervalProduct;
                double middleAccelerationWeight = 2.0 / (previousInterval * latestInterval);
                double newestAccelerationWeight = 2.0 / (bothIntervals * latestInterval);
                Acceleration = oldestSample * (float)oldestAccelerationWeight - middleSample * (float)middleAccelerationWeight + newestSample * (float)newestAccelerationWeight;
                parabola = true;
            }
        }

        if (!parabola)
        {
            Velocity = latestInterval == 0.0 ? new Vector(0.0f, 0.0f, 0.0f) : (newestSample - middleSample) / (float)latestInterval;
            Acceleration = new Vector(0.0f, 0.0f, 0.0f);
            if (ConvergeTime > MaxCorrectiveConvergeTime)
            {
                ConvergeTime = MaxCorrectiveConvergeTime;
            }
        }

        if (ConvergeTime > 0.0)
        {
            Vector projection = ProjectedPosition;
            BlendBase = ProjectedPosition;

            float converge = (float)ConvergeTime;
            Vector target = BasePosition + Velocity * converge + Acceleration * 0.5f * converge * converge;

            if (linear)
            {
                BlendVelocity = (target - projection) / converge;
                BlendAcceleration = new Vector(0.0f, 0.0f, 0.0f);
            }
            else
            {
                double projectionVelocityWeight = (1.0 / span) - (1.0 / ConvergeTime);
                double fullSpan = span + ConvergeTime;
                double targetVelocityWeight = span / (fullSpan * ConvergeTime);
                double sampleVelocityWeight = ConvergeTime / (span * fullSpan);
                BlendVelocity = projection * (float)projectionVelocityWeight - middleSample * (float)sampleVelocityWeight + target * (float)targetVelocityWeight;

                double sampleAccelerationWeight = 2.0 / (span * (span + ConvergeTime));
                double projectionAccelerationWeight = 2.0 / (span * ConvergeTime);
                double targetAccelerationWeight = 2.0 / ((span + ConvergeTime) * ConvergeTime);
                BlendAcceleration = middleSample * (float)sampleAccelerationWeight - projection * (float)projectionAccelerationWeight + target * (float)targetAccelerationWeight;
            }
        }
        ElapsedTime = 0.0;
    }

    public Vector ProjectVelocity(double time)
    {
        return Velocity + Acceleration * (float)time;
    }

    public double GetConvergeTime()
    {
        return ConvergeTime;
    }

    public ref readonly Vector GetProjectedPosition()
    {
        return ref ProjectedPosition;
    }

    public void Advance(double time)
    {
        ElapsedTime += time;
        double elapsed = ElapsedTime;

        if (SampleCount == 0)
        {
            ProjectedPosition = Samples[0] + ProjectedVelocity * (float)elapsed;
            return;
        }

        double elapsedSquared = elapsed * elapsed;
        TrackedPosition = BasePosition + Velocity * (float)elapsed + Acceleration * 0.5f * (float)elapsedSquared;
        if (!(elapsed < ConvergeTime))
        {
            ProjectedPosition = TrackedPosition;
            ProjectedVelocity = Velocity + Acceleration * (float)elapsed;
            return;
        }
        ProjectedPosition = BlendBase + BlendVelocity * (float)elapsed + BlendAcceleration * 0.5f * (float)elapsedSquared;
        ProjectedVelocity = BlendVelocity + BlendAcceleration * (float)elapsed;
    }
}
