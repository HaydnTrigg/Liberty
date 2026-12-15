namespace Liberty.Game.Server.Space;

public static class Zones
{
    public static SystemId GetSystem(uint zone)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        return found != null ? found.GetSystem() : SystemId.None;
    }

    public static void GetPopulation(uint zone, ref WeightedVector<ReputationGroupId>? population)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            population = null;
            return;
        }
        population = found.GetPopulation();
    }

    public static Vector GetPosition(uint zone)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        return found != null ? found.GetPosition() : new Vector(0.0f, 0.0f, 0.0f);
    }

    public static void GetOrientation(uint zone, ref Matrix3 orientation)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            return;
        }
        orientation = found.GetOrientation();
    }

    public static float GetRadius(uint zone)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        return found != null ? found.GetRadius() : 0.0f;
    }

    public static void GetSize(uint zone, ref Vector size)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            return;
        }
        size = found.GetSize();
    }

    public static void GetShape(uint zone, ref ZoneShape shape)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            shape = ZoneShape.None;
            return;
        }
        shape = found.GetShape();
    }

    public static float ClassifyPoint(uint zone, in Vector position)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        return found != null ? found.ClassifyPoint(position) : 1.0f;
    }

    public static float GetDistance(uint zone, in Vector position)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        return found != null ? found.GetDistance(position) : 0.0f;
    }

    public static void GetProperties(uint zone, ref ZoneProperties properties)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            return;
        }
        properties = found.GetProperties();
    }

    public static bool GetName(uint zone, ref StringId name)
    {
        Universe.Zone? found = Universe.GetZone(zone);
        if (found == null)
        {
            return false;
        }
        name = found.GetName();
        return true;
    }
}
