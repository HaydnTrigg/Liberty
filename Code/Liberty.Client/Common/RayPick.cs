namespace Liberty.Client.Common;

public class RayPick
{
    public Vector Origin;

    public Vector Direction;

    public int Hits;
    public float NearestNegativeCosine;

    public RayPick()
    {
        Hits = 0;
        NearestNegativeCosine = 0.0f;
    }

    public void SetRay(in Vector start, in Vector target)
    {
        Origin = start;
        Direction = target - Origin;
        Direction.Normalize();
        Hits = 0;
        NearestNegativeCosine = 0.0f;
    }

    public static float Closest(in Vector origin, in Vector direction, in Vector center, float radius, ref Vector rayPoint, ref Vector spherePoint, in Transform transform)
    {
        float result = 1.0f;
        Vector world = transform * center;
        Vector toCenter = world - origin;

        float alongRay = Vector.Dot(toCenter, direction);
        if (alongRay < 0.0f)
        {
            rayPoint = origin;
        }
        else
        {
            rayPoint = origin + direction * alongRay;
            result = alongRay / toCenter.Magnitude();
        }

        Vector offset = rayPoint - world;
        float distance = offset.Magnitude();
        spherePoint = world + offset * (radius / distance);
        if (distance < radius)
        {
            rayPoint = spherePoint;
        }

        return result;
    }

    public bool Pick(int instance, float maxDistance)
    {
        bool hit = false;
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if (Pick(child, maxDistance))
            {
                hit = true;
            }
        }

        float radius;
        Vector center;
        EngineHost.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out center);

        Vector onRay = default;
        Vector onSphere = default;
        float cosine = Closest(Origin, Direction, center, radius, ref onRay, ref onSphere, EngineHost.Engine.GetTransform(instance));
        if (cosine > 0.5f)
        {
            Vector gap = onRay - onSphere;
            float negativeCosine = -cosine;
            if (gap.Magnitude() <= maxDistance && (Hits == 0 || negativeCosine < NearestNegativeCosine))
            {
                NearestNegativeCosine = negativeCosine;
                Hits++;
                hit = true;
            }
        }

        return hit;
    }
}
