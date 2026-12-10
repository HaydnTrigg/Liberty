
namespace Liberty.Client;
using static Liberty.Client.RayPick_cpp;

public partial class RayPick
{
    public RayPick(bool flag)
    {
        hits = 0;
        nearest = 0.0f;
        instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        unknown4C = flag;
    }

    public void set_ray(in Vector from, in Vector to)
    {
        origin = from;
        direction = to - origin;
        direction.Normalize();
        length = -1.0f;
        hits = 0;
        instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        nearest = 0.0f;
    }

    public static float closest(in Vector origin, in Vector direction, in Vector center, float radius, ref Vector ray_point, ref Vector sphere_point, in Transform transform)
    {
        float result = 1.0f;
        Vector world = transform * center;
        Vector to_center = world - origin;

        float t = Vector.Dot(to_center, direction);
        if (t < 0.0f)
        {
            ray_point = origin;
        }
        else
        {
            ray_point = origin + direction * t;
            result = t / to_center.Magnitude();
        }

        Vector offset = ray_point - world;
        float distance = offset.Magnitude();
        sphere_point = world + offset * (radius / distance);
        if (distance < radius)
        {
            ray_point = sphere_point;
        }

        return result;
    }

    public bool pick(int instance, float max_distance)
    {
        bool hit = false;
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if (pick(child, max_distance))
            {
                hit = true;
            }
        }

        float radius;
        Vector center;
        DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out center);

        Vector on_ray = default;
        Vector on_sphere = default;
        float cosine = closest(origin, direction, center, radius, ref on_ray, ref on_sphere, DALib.Engine.GetTransform(instance));
        if (cosine > 0.5f)
        {
            Vector gap = on_ray - on_sphere;
            float key = -cosine;
            if (gap.Magnitude() <= max_distance && (hits == 0 || key < nearest))
            {
                nearest = key;
                ray_point = on_ray;
                sphere_point = on_sphere;
                hits++;
                hit = true;
            }
        }

        return hit;
    }
}

internal static partial class RayPick_cpp
{
}
