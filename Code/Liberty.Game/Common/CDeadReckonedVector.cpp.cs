
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CDeadReckonedVector_cpp;

public partial class CDeadReckonedVector
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void Reset()
    {
        Vector zero = new(0.0f, 0.0f, 0.0f);

        samples[0] = samples[1] = samples[2] = zero;
        basePosition = zero;
        velocity = zero;
        acceleration = zero;
        blendBase = zero;
        blendVelocity = zero;
        blendAcceleration = zero;
        projectedVelocity = zero;
        projectedPosition = zero;
        trackedPosition = zero;
        sampleCount = 0;
        convergeTime = 0.0;
        elapsedTime = 0.0;
        maxCorrectiveConvergeTime = 0.25;
    }

    public void AddSample(in Vector sample, double time)
    {
        if (sampleCount == 0)
        {
            samples[0] = samples[1] = samples[2] = sample;
            sampleTimes[0] = sampleTimes[1] = sampleTimes[2] = time;
        }
        else
        {
            if (sampleCount != 1)
            {
                samples[2] = samples[1];
                sampleTimes[2] = sampleTimes[1];
            }
            samples[1] = samples[0];
            samples[0] = sample;
            sampleTimes[1] = sampleTimes[0];
            sampleTimes[0] = time;
        }
        sampleCount++;

        double dt1 = time - sampleTimes[1];
        double dt2 = sampleTimes[1] - sampleTimes[2];
        double dt12 = dt2 + dt1;
        basePosition = samples[0];

        double behind = elapsedTime - dt1;
        if (behind < 0.0)
        {
            behind = 0.0;
        }
        double span = behind + dt1;
        convergeTime = dt1;

        Vector p0 = samples[0];
        Vector p1 = samples[1];
        Vector p2 = samples[2];
        Vector d01 = p1 - p0;
        Vector d21 = p1 - p2;
        double len01 = d01.Magnitude();
        double len21 = d21.Magnitude();

        bool linear = false;
        bool parabola = false;
        if (dt1 == 0.0 || dt2 == 0.0 || len01 == 0.0 || len21 == 0.0)
        {
            linear = true;
        }
        else
        {
            d01 /= (float)len01;
            d21 /= (float)len21;

            double cosine = Vector.Dot(d01, d21);
            if (!(cosine > 0.0))
            {
                if (cosine < -0.996194)
                {
                    linear = true;
                }

                double inv = 1.0 / (dt12 * dt2);
                double ka = inv * dt1;
                double kb = 1.0 / dt2 + 1.0 / dt1;
                double kc = 1.0 / dt12 + 1.0 / dt1;
                velocity = p2 * (float)ka - p1 * (float)kb + p0 * (float)kc;

                double ke = inv + inv;
                double kf = 2.0 / (dt2 * dt1);
                double kg = 2.0 / (dt12 * dt1);
                acceleration = p2 * (float)ke - p1 * (float)kf + p0 * (float)kg;
                parabola = true;
            }
        }

        if (!parabola)
        {
            velocity = dt1 == 0.0 ? new Vector(0.0f, 0.0f, 0.0f) : (p0 - p1) / (float)dt1;
            acceleration = new Vector(0.0f, 0.0f, 0.0f);
            if (convergeTime > maxCorrectiveConvergeTime)
            {
                convergeTime = maxCorrectiveConvergeTime;
            }
        }

        if (convergeTime > 0.0)
        {
            Vector old = projectedPosition;
            blendBase = projectedPosition;

            float converge = (float)convergeTime;
            Vector target = basePosition + velocity * converge + acceleration * 0.5f * converge * converge;

            if (linear)
            {
                blendVelocity = (target - old) / converge;
                blendAcceleration = new Vector(0.0f, 0.0f, 0.0f);
            }
            else
            {
                double a = (1.0 / span) - (1.0 / convergeTime);
                double s = span + convergeTime;
                double b = span / (s * convergeTime);
                double c = convergeTime / (span * s);
                blendVelocity = old * (float)a - p1 * (float)c + target * (float)b;

                double ku = 2.0 / (span * (span + convergeTime));
                double kv = 2.0 / (span * convergeTime);
                double kw = 2.0 / ((span + convergeTime) * convergeTime);
                blendAcceleration = p1 * (float)ku - old * (float)kv + target * (float)kw;
            }
        }
        elapsedTime = 0.0;
    }

    public Vector ProjectVelocity(double time)
    {
        return velocity + acceleration * (float)time;
    }

    public double ConvergeTime()
    {
        return convergeTime;
    }

    public void SetMaxCorrectiveConvergeTime(double time)
    {
        maxCorrectiveConvergeTime = time;
    }

    public ref readonly Vector GetProjectedPosition()
    {
        return ref projectedPosition;
    }

    public void Doit(double time)
    {
        elapsedTime += time;
        double t = elapsedTime;

        if (sampleCount == 0)
        {
            projectedPosition = samples[0] + projectedVelocity * (float)t;
            return;
        }

        double t2 = t * t;
        trackedPosition = basePosition + velocity * (float)t + acceleration * 0.5f * (float)t2;
        if (!(t < convergeTime))
        {
            projectedPosition = trackedPosition;
            projectedVelocity = velocity + acceleration * (float)t;
            return;
        }
        projectedPosition = blendBase + blendVelocity * (float)t + blendAcceleration * 0.5f * (float)t2;
        projectedVelocity = blendVelocity + blendAcceleration * (float)t;
    }
}

internal static partial class CDeadReckonedVector_cpp
{
}
