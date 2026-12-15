using System;
using System.Collections.Generic;
using System.IO;

namespace Liberty.Game.Common;

public static class Universe
{
    public abstract class Base
    {
        public abstract BaseId GetId();

        public abstract string? GetNickname();

        public abstract StringId GetName();

        public abstract string GetFile();

        public abstract SystemId GetSystem();

        public abstract string GetBaseRunBy();

        public abstract ArchetypeId GetSmallShip1();

        public abstract ArchetypeId GetSmallShip2();

        public abstract ArchetypeId GetSmallShip3();

        public abstract ArchetypeId GetMediumShip1();

        public abstract ArchetypeId GetMediumShip2();

        public abstract ArchetypeId GetMediumShip3();

        public abstract ArchetypeId GetLargeShip1();

        public abstract ArchetypeId GetLargeShip2();

        public abstract ArchetypeId GetLargeShip3();

        public abstract ArchetypeId GetTerrainTiny();

        public abstract ArchetypeId GetTerrainSmall();

        public abstract ArchetypeId GetTerrainMedium();

        public abstract ArchetypeId GetTerrainLarge();

        public abstract ArchetypeId GetTerrainDynamic1();

        public abstract ArchetypeId GetTerrainDynamic2();

        public abstract bool IsAutosaveForbidden();

        public abstract void SetSystem(SystemId system);

        public abstract ObjectId GetSpaceObject();

        public abstract VisitState GetVisit();

        public abstract void SetSpaceObject(ObjectId @object);

        public abstract void SetVisit(VisitState visit);
    }

    public abstract class StarSystem
    {
        public class ZoneEntry
        {
            public IniFileReader.State State = new();
            public required Universe.Zone Zone;
        }

        public class SystemObject
        {
            public string Nickname = "";
            public Vector Position;
            public ArchetypeId ArchetypeId;
            public StringId IdsName;
            public StringId IdsInfo;
            public string Reputation = "";
            public BaseId DockWith;
            public SystemId GotoSystem;

            public BaseId BaseId;

            public string NextRing = "";

            public string PreviousRing = "";

            public VisitState Visit;

            public void CopyFrom(SystemObject other)
            {
                Nickname = other.Nickname;
                Position = other.Position;
                ArchetypeId = other.ArchetypeId;
                IdsName = other.IdsName;
                IdsInfo = other.IdsInfo;
                Reputation = other.Reputation;
                DockWith = other.DockWith;
                GotoSystem = other.GotoSystem;
                BaseId = other.BaseId;
                NextRing = other.NextRing;
                PreviousRing = other.PreviousRing;
                Visit = other.Visit;
            }

            public void Zero()
            {
                Nickname = "";
                Position = default;
                ArchetypeId = ArchetypeId.None;
                IdsName = StringId.None;
                IdsInfo = StringId.None;
                Reputation = "";
                DockWith = BaseId.None;
                GotoSystem = SystemId.None;
                BaseId = BaseId.None;
                NextRing = "";
                PreviousRing = "";
                Visit = default;
            }
        }

        public class Connection
        {
            public SystemId DestinationSystem;

            public IdString GateNickname = new();

            public ObjectId Gate;

            public Vector Position;

            public VisitState Visit;

            public GateKind Type;

            public void CopyFrom(Connection other)
            {
                DestinationSystem = other.DestinationSystem;
                GateNickname = other.GateNickname;
                Gate = other.Gate;
                Position = other.Position;
                Visit = other.Visit;
                Type = other.Type;
            }

            public void Zero()
            {
                DestinationSystem = SystemId.None;
                GateNickname = default;
                Gate = ObjectId.None;
                Position = default;
                Visit = default;
                Type = GateKind.None;
            }
        }

        public abstract SystemId GetId();

        public abstract string GetMessageIdPrefix();

        public abstract string? GetNickname();

        public abstract StringId GetName();

        public abstract StringId GetIdsInfo();

        public abstract string GetFile();

        public abstract List<Universe.StarSystem.ZoneEntry> GetZones();

        public abstract SpatialPartition<Universe.Zone> GetZoneTree();

        public abstract ZoneProperties GetZoneProperties(Geometry.Sphere sphere);

        public abstract ZoneProperties GetNestedProperties(Geometry.Sphere sphere);

        public abstract Universe.Zone? FindFlightZone(in Vector position);

        public abstract Universe.Zone? FindZoneWithProperties(in Vector position, ZoneProperties properties);

        public abstract int GetConnectionCount();

        public abstract void GetConnection(int index, Universe.StarSystem.Connection connection);

        public abstract uint GetObjectCount();

        public abstract bool GetObject(int index, Universe.StarSystem.SystemObject @object);

        public abstract ref readonly Vector GetPosition();

        public abstract VisitState GetVisit();

        public abstract float GetNavMapScale();

        public abstract uint GetMusic();
    }

    public abstract class ZoneImmersion
    {
        public abstract float GetImmersion(in Vector position);
    }

    public abstract class Zone : Universe.ZoneImmersion
    {
        public abstract uint GetId();

        public abstract SystemId GetSystem();

        public abstract ref readonly Transform GetTransform();

        public abstract ref readonly Vector GetPosition();

        public abstract ref readonly Matrix3 GetOrientation();

        public abstract ZoneShape GetShape();

        public abstract ZoneProperties GetProperties();

        public abstract bool HasFog();

        public abstract ref readonly Vector GetFogColor();

        public abstract Vector GetSize();

        public abstract float GetRadius();

        public abstract bool InZone(in Vector position, float radius);

        public abstract bool InZoneXz(in Vector position, float radius);

        public abstract float GetDistance(in Vector position);

        public abstract float GetEdgeDistance(in Vector direction);

        public abstract Vector GetEdgePoint(in Vector position);

        public abstract float ClassifyPoint(in Vector position);

        public abstract bool Intersect(in Vector start, in Vector end, ref Vector intersection);

        public abstract float GetEdgeFraction();

        public abstract bool ChangesFlight();

        public abstract float GetDragModifier();

        public abstract float GetDamage();

        public abstract float GetInterference();

        public abstract uint GetFactionCount();

        public abstract bool GetFaction(int index, ref ReputationGroupId faction, ref float weight);

        public abstract WeightedVector<ReputationGroupId>? GetPopulation();

        public abstract bool HasPathLabel();

        public abstract IdString GetMusic();

        public abstract bool GetSpacedust(ref CacheString spacedust, ref int maxParticles);

        public abstract CommonAsteroids.LootableZone? GetLootable();

        public abstract VisitState GetVisit();

        public abstract StringId GetName();

        public abstract StringId GetIdsInfo();

        public abstract void SetLootable(CommonAsteroids.LootableZone? loot);

        public abstract void SetVisit(VisitState visit);
    }

    public static void Startup(string? fileName)
    {
        if (s_startupCount == 0)
        {
            s_theUniverse.Clear();
            if (s_universeFileSystem != null)
            {
                s_universeFileSystem.Release();
                s_universeFileSystem = null;
            }

            string path = "";
            GamePaths.GetFileSystemPath(ref path, fileName, global::Liberty.Files.FileSystems.DataFolder.Files);
            string directory = path[..(path.LastIndexOfAny(['\\', '/']) + 1)];
            s_universeFileSystem = OpenFileSystem(directory);

            if (s_theUniverse.Create(path) == 0)
            {
                GameLog.Error($"could not create universe '{path}'");
            }
        }
        s_startupCount++;
    }

    public static void Shutdown()
    {
        if (--s_startupCount == 0)
        {
            s_theUniverse.Clear();
            if (s_universeFileSystem != null)
            {
                s_universeFileSystem.Release();
                s_universeFileSystem = null;
            }
        }
    }

    public static void GetFilename(ref string path, string fileName)
    {
        if (s_universeFileSystem != null)
        {
            path = Path.Join(s_universeFileSystem.GetFileName(), fileName);
        }
        else
        {
            path = fileName;
        }
    }

    public static uint GetSystemCount()
    {
        return (uint)s_theUniverse.Systems.Count;
    }

    public static Universe.StarSystem? GetSystem(SystemId id)
    {
        return s_theUniverse.GetSystem(id);
    }

    public static Universe.StarSystem RequireSystem(SystemId id)
    {
        return GetSystem(id) ?? throw new InvalidOperationException("The universe has no such star system.");
    }

    public static SystemId GetSystemId(string? nickname)
    {
        return s_theUniverse.GetSystemId(nickname);
    }

    public static Universe.StarSystem? GetFirstSystem()
    {
        s_systemIterator = s_theUniverse.Systems.Values.GetEnumerator();
        return GetNextSystem();
    }

    public static Universe.StarSystem? GetNextSystem()
    {
        return s_systemIterator != null && s_systemIterator.MoveNext() ? s_systemIterator.Current : null;
    }

    public static uint GetBaseCount()
    {
        return (uint)s_theUniverse.Bases.Count;
    }

    public static Universe.Base? GetBase(BaseId id)
    {
        return s_theUniverse.GetBase(id);
    }

    public static BaseId GetBaseId(string? nickname)
    {
        return s_theUniverse.GetBaseId(nickname);
    }

    public static Universe.Base? GetFirstBase()
    {
        s_baseIterator = s_theUniverse.Bases.Values.GetEnumerator();
        return GetNextBase();
    }

    public static Universe.Base? GetNextBase()
    {
        return s_baseIterator != null && s_baseIterator.MoveNext() ? s_baseIterator.Current : null;
    }

    public static Universe.Zone? GetZone(uint id)
    {
        if (!s_theUniverse.Zones.TryGetValue(id, out LoadedZone? zone))
        {
            GameLog.Warning($"GetZone({id}) failed");
            return null;
        }
        return zone;
    }

    public static Universe.Zone? GetZone(string? nickname)
    {
        if (!s_theUniverse.Zones.TryGetValue(NicknameId.Create(nickname), out LoadedZone? zone))
        {
            GameLog.Warning($"GetZone({nickname}) failed");
            return null;
        }
        return zone;
    }

    public static Universe.Zone? GetWritableZone(string? nickname)
    {
        if (!s_theUniverse.Zones.TryGetValue(NicknameId.Create(nickname), out LoadedZone? zone))
        {
            GameLog.Warning($"GetWritableZone({nickname}) failed");
            return null;
        }
        return zone;
    }

    internal static LoadedUniverse s_theUniverse = new();

    internal static IEnumerator<LoadedStarSystem>? s_systemIterator;

    internal static IEnumerator<LoadedBase>? s_baseIterator;

    internal static global::Liberty.Files.FileSystems.FileSystem? s_universeFileSystem;

    internal static int s_startupCount = 0;

    internal static global::Liberty.Files.FileSystems.FileSystem? OpenFileSystem(string? directory)
    {
        global::Liberty.Files.FileSystems.OpenDescription description = new(directory, "DOS");
        global::Liberty.Files.FileSystems.FileSystem? fileSystem;
        return global::Liberty.Files.FileSystems.FileSystemFactory.Create(description, out fileSystem) ==
            global::Liberty.Files.FileSystems.GeneralResult.Ok ? fileSystem : null;
    }
}
