using Liberty.Engine.Scene;

namespace Liberty.Client.Common;

public class RayPick
{
    public Vector Origin;

    public Vector Direction;

    public int Hits;
    public float NearestNegativeCosine;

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

    public bool Pick(EngineInstance? instance, float maxDistance)
    {
        bool hit = false;
        EngineInstance? live = EngineInstance.Live(instance);
        if (live != null)
        {
            foreach (EngineInstance child in live.Children)
            {
                if (Pick(child, maxDistance))
                {
                    hit = true;
                }
            }
        }

        float radius = -1.0f;
        Vector center = default;
        live?.GetBoundingSphere(out radius, out center, recurse: false);

        Vector onRay = default;
        Vector onSphere = default;
        float cosine = Closest(Origin, Direction, center, radius, ref onRay, ref onSphere, live?.Transform ?? Transform.Identity);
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
