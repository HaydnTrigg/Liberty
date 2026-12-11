global using static Liberty.Game.Common.ZoneShape;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public enum ZoneShape
{
    ZS_NONE = 0,
    ZS_SPHERE = 1,
    ZS_ELLIPSOID = 2,
    ZS_BOX = 3,
    ZS_CYLINDER = 4,
    ZS_RING = 5,
    ZS_MESH = 6,
}

[global::System.Flags]
public enum VisitFlags : byte
{
    NONE = 0,
    SEEN = 0x01,
    INFO = 0x02,
    COMMODITIES = 0x04,
    EQUIPMENT = 0x08,
    SHIPS = 0x10,
    ZONE = 0x20,
    FACTION = 0x40,
    NEVER = 0x80,

    ZONE_MINEABLE = 0x04,
    ZONE_DESCRIBED = 0x08,

    WRECK = 0x10,
    WRECK_LOOTED = 0x08,
}

[global::System.Flags]
public enum ZoneProperties : uint
{
    NONE = 0,
    OBJECT_DENSITY_LOW = 0x1,
    OBJECT_DENSITY_MEDIUM = 0x2,
    OBJECT_DENSITY_HIGH = 0x4,
    DANGER_DENSITY_LOW = 0x8,
    DANGER_DENSITY_MEDIUM = 0x10,
    DANGER_DENSITY_HIGH = 0x20,
    ROCK = 0x40,
    DEBRIS = 0x80,
    ICE = 0x100,
    LAVA = 0x200,
    NOMAD = 0x400,
    CRYSTAL = 0x800,
    MINES = 0x1000,
    BADLANDS = 0x2000,
    VOLATILE_GASES = 0x4000,
    NEBULA = 0x8000,
    DAMAGE = 0x40000,
    DRAG = 0x80000,
    INTERFERENCE = 0x100000,
    SPACEDUST = 0x200000,
    MUSIC = 0x400000,

    DENSITY = 0x7FC0,
    FOG = 0x18000,
    EXCLUSION = 0x30000,
    FIELDS = 0x3FFC0,
}

public static partial class Universe
{
    public abstract partial class IBase
    {
        public abstract uint get_id();

        public abstract string? get_nickname();

        public abstract uint get_name();

        public abstract string? get_file();

        public abstract uint get_system();

        public abstract string? get_base_run_by();

        public abstract uint get_ship_sml_01();

        public abstract uint get_ship_sml_02();

        public abstract uint get_ship_sml_03();

        public abstract uint get_ship_mdm_01();

        public abstract uint get_ship_mdm_02();

        public abstract uint get_ship_mdm_03();

        public abstract uint get_ship_lrg_01();

        public abstract uint get_ship_lrg_02();

        public abstract uint get_ship_lrg_03();

        public abstract uint get_terrain_tiny();

        public abstract uint get_terrain_sml();

        public abstract uint get_terrain_mdm();

        public abstract uint get_terrain_lrg();

        public abstract uint get_terrain_dyna_01();

        public abstract uint get_terrain_dyna_02();

        public abstract bool is_autosave_forbidden();

        public abstract void set_system(uint system);

        public abstract uint get_space_object();

        public abstract VisitFlags get_visit();

        public abstract void set_space_object(uint @object);

        public abstract void set_visit(VisitFlags visit);
    }

    public abstract partial class ISystem
    {
        public partial class Zone
        {
            public INI_Reader.State state = new();
            public Universe.IZone? zone;
        }

        public partial class Object
        {
            public string nickname = "";
            public Vector position;
            public uint archID;
            public uint idsName;
            public uint idsInfo;
            public string reputation = "";
            public uint dockWith;
            public uint gotoSystem;
            public uint baseID;
            public string nextRing = "";
            public string prevRing = "";
            public VisitFlags visit;

            public void CopyFrom(Object other)
            {
                nickname = other.nickname;
                position = other.position;
                archID = other.archID;
                idsName = other.idsName;
                idsInfo = other.idsInfo;
                reputation = other.reputation;
                dockWith = other.dockWith;
                gotoSystem = other.gotoSystem;
                baseID = other.baseID;
                nextRing = other.nextRing;
                prevRing = other.prevRing;
                visit = other.visit;
            }

            public void Zero()
            {
                nickname = "";
                position = default;
                archID = 0;
                idsName = 0;
                idsInfo = 0;
                reputation = "";
                dockWith = 0;
                gotoSystem = 0;
                baseID = 0;
                nextRing = "";
                prevRing = "";
                visit = 0;
            }
        }

        public partial class Connection
        {
            public uint @object;
            public ID_String destination = new();
            public uint gate;
            public Vector position;
            public VisitFlags visit;
            public int type;

            public void CopyFrom(Connection other)
            {
                @object = other.@object;
                destination = other.destination;
                gate = other.gate;
                position = other.position;
                visit = other.visit;
                type = other.type;
            }

            public void Zero()
            {
                @object = 0;
                destination = default;
                gate = 0;
                position = default;
                visit = 0;
                type = 0;
            }
        }

        public abstract uint get_id();

        public abstract string GetMsgIdPrefix();

        public abstract string? get_nickname();

        public abstract uint get_name();

        public abstract uint get_ids_info();

        public abstract string? get_file();

        public abstract List<Universe.ISystem.Zone>? get_zones();

        public abstract ISpatialPartition? get_zone_tree();

        public abstract ZoneProperties get_zone_properties(Geometry.Sphere sphere);

        public abstract ZoneProperties get_nested_properties(Geometry.Sphere sphere);

        public abstract Universe.IZone? find_flight_zone(in Vector position);

        public abstract Universe.IZone? find_zone_with_properties(in Vector position, ZoneProperties properties);

        public abstract int get_connection_count();

        public abstract void get_connection(int index, Universe.ISystem.Connection connection);

        public abstract uint get_object_count();

        public abstract bool get_object(int index, Universe.ISystem.Object @object);

        public abstract ref readonly Vector get_position();

        public abstract VisitFlags get_visit();

        public abstract float get_nav_map_scale();

        public abstract uint get_music();
    }

    public abstract partial class IZoneImmersion
    {
        public abstract float get_immersion(in Vector position);
    }

    public abstract partial class IZone : Universe.IZoneImmersion
    {
        public abstract uint get_id();

        public abstract uint get_system();

        public abstract ref readonly Transform get_transform();

        public abstract ref readonly Vector get_position();

        public abstract ref readonly Matrix3 get_orientation();

        public abstract ZoneShape get_shape();

        public abstract ZoneProperties get_properties();

        public abstract bool has_fog();

        public abstract ref readonly Vector get_fog_color();

        public abstract Vector get_size();

        public abstract float get_radius();

        public abstract bool in_zone(in Vector position, float radius);

        public abstract bool in_zone_xz(in Vector position, float radius);

        public abstract float get_distance(in Vector position);

        public abstract float get_edge_distance(in Vector direction);

        public abstract Vector get_edge_point(in Vector position);

        public abstract float classify_point(in Vector position);

        public abstract bool intersect(in Vector from, in Vector to, ref Vector intersection);

        public abstract float get_edge_fraction();

        public abstract bool changes_flight();

        public abstract float get_drag_modifier();

        public abstract float get_damage();

        public abstract float get_interference();

        public abstract uint get_faction_count();

        public abstract bool get_faction(int index, ref uint faction, ref float weight);

        public abstract weighted_vector<uint>? get_population();

        public abstract bool has_path_label();

        public abstract ID_String get_music();

        public abstract bool get_spacedust(ref CacheString spacedust, ref int max_particles);

        public abstract CmnAsteroid.LootableZone? get_lootable();

        public abstract VisitFlags get_visit();

        public abstract uint get_name();

        public abstract uint get_ids_info();

        public abstract void set_lootable(CmnAsteroid.LootableZone? loot);

        public abstract void set_visit(VisitFlags visit);
    }
}
