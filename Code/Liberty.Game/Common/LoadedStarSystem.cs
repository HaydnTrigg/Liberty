using System.Collections.Generic;

namespace Liberty.Game.Common;

internal class LoadedStarSystem : Universe.StarSystem, ICommReferrable
{
    public LoadedStarSystem()
    {
        Id.Id = 0;
    }

    protected virtual void Destruct()
    {
        if (ZoneTree != null)
        {
            SpatialPartition<Universe.Zone>.Free(ZoneTree);
            ZoneTree = null;
        }
    }

    public void Delete() => Destruct();

    public IdString Id = new();
    public CacheString Nickname = new();
    public List<Universe.StarSystem.Connection> Connections = [];
    public VisitState Visit;
    public StringId IdsName = StringId.None;
    public StringId IdsInfo = StringId.None;
    public CacheString File = new();
    public Vector Position = new(0.0f, 0.0f, 0.0f);
    public List<Universe.StarSystem.ZoneEntry> Zones = [];
    public SpatialPartition<Universe.Zone>? ZoneTree;
    public float NavMapScale = 1.0f;
    public uint SpaceMusic = 0;

    public CommReferrableState CommReferrableState { get; } = new();

    internal static List<Universe.StarSystem.SystemObject> s_systemFileObjects = [];

    internal static LoadedStarSystem? s_systemFileOwner;

    internal static void ReadSystemObject(Universe.StarSystem.SystemObject @object, IniFileReader ini)
    {
        @object.Zero();

        bool star = false;
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                @object.Nickname = ini.GetValueText();
            }
            else if (ini.IsValue("next_ring"))
            {
                @object.NextRing = ini.GetValueText();
            }
            else if (ini.IsValue("prev_ring"))
            {
                @object.PreviousRing = ini.GetValueText();
            }
            else if (ini.IsValue("pos"))
            {
                float z = (float)ini.GetValueNumber(2);
                float y = (float)ini.GetValueNumber(1);
                float x = (float)ini.GetValueNumber(0);
                @object.Position = new Vector(x, y, z);
            }
            else if (ini.IsValue("archetype"))
            {
                @object.ArchetypeId = Archetype.GetSolarId(new IdString(ini.GetValueText()));
            }
            else if (ini.IsValue("ids_name"))
            {
                @object.IdsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info") || ini.IsValue("ids_info_card") || ini.IsValue("infocard_ids"))
            {
                @object.IdsInfo = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("goto"))
            {
                @object.GotoSystem = SystemId.FromNickname(ini.GetIndexedValue(0));
            }
            else if (ini.IsValue("dock_with"))
            {
                @object.DockWith = BaseId.FromNickname(ini.GetIndexedValue(0));
            }
            else if (ini.IsValue("reputation"))
            {
                @object.Reputation = ini.GetIndexedValue(0);
            }
            else if (ini.IsValue("visit"))
            {
                @object.Visit = (VisitState)ini.GetValueInt(0);
            }
            else if (ini.IsValue("base"))
            {
                @object.BaseId = Universe.GetBaseId(ini.GetValueString());
            }
            else if (ini.IsValue("star"))
            {
                star = true;
            }
        }
        if (star)
        {
            @object.Visit = VisitState.Seen;
        }
    }

    internal static void LoadSystemObjects(string file)
    {
        LoadedStarSystem.s_systemFileObjects.Clear();

        string path = "";
        Universe.GetFilename(ref path, file);

        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }
        LoadedStarSystem.s_systemFileObjects.EnsureCapacity(300);
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Object"))
            {
                Universe.StarSystem.SystemObject @object = new();
                LoadedStarSystem.s_systemFileObjects.Add(@object);
                LoadedStarSystem.ReadSystemObject(@object, ini);
            }
        }
    }

    public override SystemId GetId()
    {
        return new SystemId(Id.Id);
    }

    public override string GetMessageIdPrefix()
    {
        return CommReferrableState.MessageIdPrefix;
    }

    public override string? GetNickname()
    {
        return Nickname.Value;
    }

    public override StringId GetName()
    {
        return IdsName;
    }

    public override StringId GetIdsInfo()
    {
        return IdsInfo;
    }

    public override string GetFile()
    {
        return File.Value;
    }

    public override List<Universe.StarSystem.ZoneEntry> GetZones()
    {
        return Zones;
    }

    public SpatialPartition<Universe.Zone> MakeZoneTree()
    {
        if (ZoneTree == null)
        {
            ZoneTree = SpatialPartition<Universe.Zone>.CreateTree();
            foreach (Universe.StarSystem.ZoneEntry entry in Zones)
            {
                ZoneTree.Add(entry.Zone, entry.Zone.GetPosition(),
                    entry.Zone.GetRadius());
            }
        }
        return ZoneTree;
    }

    public override SpatialPartition<Universe.Zone> GetZoneTree()
    {
        return MakeZoneTree();
    }

    public override ZoneProperties GetZoneProperties(Geometry.Sphere sphere)
    {
        SpatialPartition<Universe.Zone> tree = MakeZoneTree();
        SpatialPartition<Universe.Zone>.QueryResult found = new();
        tree.Query(sphere, found);

        ZoneProperties best = ZoneProperties.None;
        float bestRadius = 0.0f;
        ZoneProperties others = ZoneProperties.None;
        for (uint foundIndex = 0; foundIndex < found.Count; foundIndex++)
        {
            Universe.Zone zone = found.Require(foundIndex);
            if (Geometry.SphereCull(sphere, zone))
            {
                continue;
            }
            ZoneProperties zoneProperties = zone.GetProperties();
            if ((zoneProperties & ZoneProperties.Density) == 0)
            {
                others |= zoneProperties;
            }
            else if (best == ZoneProperties.None || zone.GetRadius() < bestRadius)
            {
                best = zoneProperties;
                bestRadius = zone.GetRadius();
            }
        }
        return best | others;
    }

    public override ZoneProperties GetNestedProperties(Geometry.Sphere sphere)
    {
        SpatialPartition<Universe.Zone>.QueryResult found = new();
        MakeZoneTree().Query(sphere, found);

        ZoneProperties zoneProperties = ZoneProperties.None;
        for (uint foundIndex = 0; foundIndex < found.Count; foundIndex++)
        {
            Universe.Zone zone = found.Require(foundIndex);
            if (!Geometry.SphereCull(sphere, zone))
            {
                zoneProperties |= zone.GetProperties();
            }
        }
        return zoneProperties;
    }

    public Universe.Zone? SmallestZone(in Vector position, float reach, global::System.Func<Universe.Zone, bool> accept)
    {
        SpatialPartition<Universe.Zone> tree = MakeZoneTree();

        SpatialPartition<Universe.Zone>.QueryResult found = new();
        if (tree.Query(new Geometry.Sphere(position, reach), found) == 0)
        {
            return null;
        }

        Universe.Zone? best = null;
        float bestRadius = 1e20f;
        for (uint foundIndex = 0; foundIndex < found.Count; foundIndex++)
        {
            Universe.Zone zone = found.Require(foundIndex);
            if (accept(zone) && zone.GetRadius() < bestRadius && zone.InZone(position, 0.0f))
            {
                best = zone;
                bestRadius = zone.GetRadius();
            }
        }
        return best;
    }

    public override Universe.Zone? FindFlightZone(in Vector position)
    {
        return SmallestZone(position, 0.1f, (Universe.Zone zone) =>
        {
            return zone.ChangesFlight();
        });
    }

    public override Universe.Zone? FindZoneWithProperties(in Vector position, ZoneProperties zoneProperties)
    {
        return SmallestZone(position, 1.0f, (Universe.Zone zone) =>
        {
            return (zone.GetProperties() & zoneProperties) != 0;
        });
    }

    public override int GetConnectionCount()
    {
        return Connections.Count;
    }

    public override void GetConnection(int index, Universe.StarSystem.Connection connection)
    {
        if ((uint)index < (uint)Connections.Count)
        {
            connection.CopyFrom(Connections[index]);
        }
    }

    public override uint GetObjectCount()
    {
        if (this != s_systemFileOwner)
        {
            LoadSystemObjects(File.Value);
            s_systemFileOwner = this;
        }
        return (uint)s_systemFileObjects.Count;
    }

    public override bool GetObject(int index, Universe.StarSystem.SystemObject @object)
    {
        if ((uint)index >= GetObjectCount() || (uint)index >= (uint)s_systemFileObjects.Count)
        {
            return false;
        }
        @object.CopyFrom(s_systemFileObjects[index]);
        return true;
    }

    public override ref readonly Vector GetPosition()
    {
        return ref Position;
    }

    public override VisitState GetVisit()
    {
        return Visit;
    }

    public override float GetNavMapScale()
    {
        return NavMapScale;
    }

    public override uint GetMusic()
    {
        return SpaceMusic;
    }
}
