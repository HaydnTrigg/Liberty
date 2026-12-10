
namespace Liberty.Client;
using static Liberty.Client.DistanceFade_cpp;

public partial struct DistanceFade
{
    public DistanceFade()
    {
        level = 1.0f;
    }

    public void set(float rate, float distance1, float distance2)
    {
        far_distance = distance2;
        near_distance = distance1;
        if (distance1 > distance2)
        {
            near_distance = distance2;
            far_distance = distance1;
        }

        this.rate = rate > 0.0f ? rate : 0.0f;
    }

    public float update(float dt, in Vector a, in Vector b)
    {
        if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in b))
        {
            return approach(0.0f, dt);
        }

        float distance2 = (a - b).MagnitudeSquared();

        if (distance2 >= far_distance * far_distance)
        {
            approach(0.0f, dt);
        }
        else if (distance2 <= near_distance * near_distance)
        {
            approach(1.0f, dt);
        }
        else
        {
            approach((float)(1.0 - (global::System.Math.Sqrt(distance2) - near_distance) / (far_distance - near_distance)), dt);
        }
        return level;
    }
}

internal static partial class DistanceFade_cpp
{
}
