
namespace Liberty.Client;
using static Liberty.Client.SpacePick_cpp;

public static partial class Globals
{
    public static PickResult Space_PickScreen(global::Liberty.Engine.Cameras.IRenderCamera? camera, float x, float y, CObject? ignore, bool skipCloaked)
    {
        Vector direction = default;
        camera.ScreenToPoint(ref direction, x, y);
        direction *= PICK_RANGE / direction.Magnitude();
        return PickRay(camera, direction + camera.Position, ignore, skipCloaked);
    }
}

internal static partial class SpacePick_cpp
{
    internal const float PICK_RANGE = 10000000.0f;
    internal const int MAX_HITS = 8;

    internal static PickResult PickRay(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector to, CObject? ignore, bool skipCloaked)
    {
        PickResult result = new();
        PhySys.RayHit[] hits = Arrays.New<PhySys.RayHit>(MAX_HITS);
        int count = PhySys.FindRayCollisions(StarSys_GetSystem(), camera.Position, to, hits);
        for (int i = 0; i < count; i++)
        {
            PhySys.RayHit hit = hits[i];
            if (hit.@object == ignore)
            {
                continue;
            }
            CObject? root = GetRoot(hit.@object);
            if (root == ignore)
            {
                continue;
            }
            if (hit.@object.is_shield_part(hit.part))
            {
                continue;
            }
            if (skipCloaked)
            {
                CShip? ship = CShip.cast(root);
                if (ship != null && ship.is_cloaked() != 0)
                {
                    continue;
                }
            }

            int instance = hit.@object.part_to_inst(hit.part);
            if (instance == -1)
            {
                instance = hit.@object.index;
            }
            result.@object = root;
            result.instance = instance;
            result.distance = (hit.position - camera.Position).Magnitude();
            result.position = hit.position;
            break;
        }
        return result;
    }
}
