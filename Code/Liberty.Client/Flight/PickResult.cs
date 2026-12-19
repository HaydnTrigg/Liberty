using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class PickResult
{
    public GameObject? Object;
    public EngineInstance? Instance;
    public float Distance;

    public static PickResult PickScreen(IRenderCamera? camera, float x, float y, GameObject? ignore, bool skipCloaked)
    {
        ArgumentNullException.ThrowIfNull(camera);
        Vector direction = default;
        camera.ScreenToPoint(ref direction, x, y);
        direction *= PickResult.PickRange / direction.Magnitude();
        return PickResult.PickRay(camera, direction + camera.Position, ignore, skipCloaked);
    }

    internal const float PickRange = 10000000.0f;
    internal const int MaxHits = 8;

    internal static PickResult PickRay(IRenderCamera camera, in Vector end, GameObject? ignore, bool skipCloaked)
    {
        PickResult result = new();
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(MaxHits);
        int count = PhysicsSystem.FindRayCollisions(CurrentSystem.GetId(), camera.Position, end, hits);
        for (int hitIndex = 0; hitIndex < count; hitIndex++)
        {
            PhysicsSystem.RayHit hit = hits[hitIndex];
            if (hit.Object == ignore)
            {
                continue;
            }
            GameObject? root = Hierarchy.GetRoot(hit.RequiredObject);
            if (root == ignore)
            {
                continue;
            }
            if (hit.RequiredObject.IsShieldPart(hit.Part))
            {
                continue;
            }
            if (skipCloaked)
            {
                Ship? ship = Ship.Cast(root);
                if (ship != null && ship.IsCloaked())
                {
                    continue;
                }
            }

            EngineInstance? instance = hit.RequiredObject.PartToInstance(hit.Part) ?? hit.RequiredObject.Instance;
            result.Object = root;
            result.Instance = instance;
            result.Distance = (hit.Position - camera.Position).Magnitude();
            break;
        }
        return result;
    }
}
