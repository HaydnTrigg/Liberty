namespace Liberty.Game.Server.Space;

public static class StarSystems
{
    public class SystemObject
    {
        public string Nickname = "";
        public Vector Position;
        public uint DockWith;
    }

    public abstract class SystemObjectEnumerator
    {
        public abstract bool Invoke(StarSystems.SystemObject @object);
    }

    public abstract class ZoneEnumerator
    {
        public abstract void Zone(uint id, IniFileReader ini);
    }

    public class ConnectionEnumerator
    {
        public ConnectionEnumerator()
        {
            Count = 0;
        }

        public uint[] DestinationSystems = new uint[10];
        public uint[] Gates = new uint[10];
        public Vector[] Position = new Vector[10];
        public uint Count;
    }

    public static void ScanObjects(uint system, global::System.Span<uint> objects, uint maxObjects, in Vector position, float radius, ObjectType types, ref uint count)
    {
        count = 0;
        StarSystem? starSystem = ServerSpace.FindStarSystem(system);
        if (starSystem == null)
        {
            return;
        }
        count = starSystem.FindObjects(objects, maxObjects, position, radius, types);
    }

    public static void EnumerateZones(uint system, StarSystems.ZoneEnumerator enumerator)
    {
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }

        string file = "";
        Universe.GetFilename(ref file, universeSystem.GetFile());
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }

        foreach (var zone in universeSystem.GetZones())
        {
            ini.SetState(zone.State);
            enumerator.Zone(zone.Zone.GetId(), ini);
        }
    }

    public static bool EnumerateConnections(uint system, StarSystems.ConnectionEnumerator enumerator, ConnectionType type)
    {
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return false;
        }

        int count = universeSystem.GetConnectionCount();
        for (int connectionIndex = 0; connectionIndex < count; connectionIndex++)
        {
            Universe.StarSystem.Connection connection = new();
            universeSystem.GetConnection(connectionIndex, connection);
            if (type != 0 && ((int)type > 2 || connection.Type != (int)type))
            {
                continue;
            }
            if (enumerator.Count >= (uint)enumerator.Gates.Length)
            {
                break;
            }

            enumerator.DestinationSystems[enumerator.Count] = connection.DestinationSystem;
            enumerator.Gates[enumerator.Count] = connection.Gate;
            enumerator.Position[enumerator.Count] = connection.Position;
            enumerator.Count++;
        }
        return true;
    }

    public static bool EnumerateObjects(uint system, StarSystems.SystemObjectEnumerator enumerator)
    {
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return false;
        }

        int count = (int)universeSystem.GetObjectCount();
        for (int objectIndex = 0; objectIndex < count; objectIndex++)
        {
            Universe.StarSystem.SystemObject systemObject = new();
            universeSystem.GetObject(objectIndex, systemObject);

            StarSystems.SystemObject enumerated = new();
            enumerated.Nickname = systemObject.Nickname.Length > 31 ? systemObject.Nickname[..31] : systemObject.Nickname;
            enumerated.Position = systemObject.Position;
            enumerated.DockWith = systemObject.DockWith;
            if (!enumerator.Invoke(enumerated))
            {
                break;
            }
        }
        return true;
    }

    public static void InZones(uint system, in Vector position, float radius, global::System.Span<uint> zones, uint maxZones, ref uint count)
    {
        count = 0;
        if (radius < 0.0f)
        {
            return;
        }

        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }

        Geometry.Sphere sphere = new(position, radius);
        SpatialPartition.QueryResult found = new();
        universeSystem.GetZoneTree().Query(sphere, found);
        for (uint zoneIndex = 0; zoneIndex < found.Count && count < maxZones; zoneIndex++)
        {
            Universe.Zone? zone = (Universe.Zone?)found[zoneIndex];
            if (!Geometry.SphereCull(sphere, zone))
            {
                zones[(int)count++] = zone.GetId();
            }
        }
    }

    public static void InZones(uint system, in Transform eye, float fov, float nearPlane, float farPlane, global::System.Span<uint> zones, uint maxZones, ref uint count)
    {
        count = 0;
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }

        Geometry.Frustum frustum = new(eye, fov, nearPlane, farPlane);
        SpatialPartition.QueryResult found = new();
        universeSystem.GetZoneTree().Query(frustum, found);
        for (uint zoneIndex = 0; zoneIndex < found.Count && count < maxZones; zoneIndex++)
        {
            Universe.Zone? zone = (Universe.Zone?)found[zoneIndex];
            if (!Geometry.FrustumCull(frustum, zone))
            {
                zones[(int)count++] = zone.GetId();
            }
        }
    }

    public static void GetNestedProperties(uint system, in Vector position, ref ZoneProperties properties)
    {
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }
        properties = universeSystem.GetNestedProperties(new Geometry.Sphere(position, 0.0f));
    }

    public static void GetName(uint system, ref uint name)
    {
        name = 0;
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }
        name = universeSystem.GetName();
    }
}
