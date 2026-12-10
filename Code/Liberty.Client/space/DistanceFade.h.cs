
namespace Liberty.Client;

public partial struct DistanceFade
{
    public float approach(float target, float dt)
    {
        if (level < target)
        {
            level += dt * rate;
            if (level > target)
            {
                level = target;
            }
        }
        else if (level > target)
        {
            level -= dt * rate;
            if (level < target)
            {
                level = target;
            }
        }
        return level;
    }

    public float far_distance;
    public float near_distance;
    public float level;
    public float rate;
}
