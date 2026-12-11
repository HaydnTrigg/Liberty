
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Census_cpp;

public static partial class Globals
{
    public static void CensusBaseDB(CensusWriter census)
    {
        census.section("server.base");
        BaseDB db = BaseDB.get()!;
        int index = 0;
        foreach (BaseInfo @base in db.bases)
        {
            using CensusScope scope = new(census, $"base[{index++}]");
            census.hex("id", @base.id);
            census.hex("data", @base.data != null ? @base.data.get_base_id() : 0);
            WriteRecords(census, "mission", @base.missions);
            WriteRecords(census, "news", @base.news);
            census.integer("clients", @base.clients.Count);

            using CensusScope rooms = new(census, "room");
            census.integer("count", @base.rooms.Count);
            int roomIndex = 0;
            foreach (BaseRoom room in @base.rooms)
            {
                using CensusScope element = new(census, $"[{roomIndex++}]");
                census.hex("id", room.id);
                census.hex("data", room.data != null ? room.data.roomID : 0);
                census.hex("start_room", room.get_start_room());
                census.integer("placements", room.get_placement_count());
                WriteRecords(census, "character", room.characters);
                WriteRecords(census, "behavior", room.behaviors);
                WriteRecords(census, "ambient", room.ambients);
                census.integer("clients", room.clients.Count);
            }
        }
        {
            using CensusScope scope = new(census, "base");
            census.integer("count", index);
        }

        using CensusScope scope1 = new(census, "base_db");
        census.integer("base_map", db.baseMap.Count);
        foreach ((uint id, BaseInfo @base) in db.baseMap)
        {
            census.hex($"base_map 0x{id:x8}", @base.get_id());
        }
        census.integer("room_map", db.roomMap.Count);
        foreach ((uint id, BaseRoom room) in db.roomMap)
        {
            census.hex($"room_map 0x{id:x8}", room.get_id());
        }
        census.integer("character_map", db.characterMap.Count);
        census.integer("behavior_map", db.behaviorMap.Count);
        census.integer("mission_map", db.missionMap.Count);
        census.integer("news_map", db.newsMap.Count);
        census.integer("ambient_map", db.ambientMap.Count);
    }

    public static void CensusFuses(CensusWriter census)
    {
        census.section("server.fuse");
        {
            using CensusScope scope = new(census, "fuse_file");
            census.integer("count", ServerFuseDB.m_FuseINIFiles.Count);
            int index = 0;
            foreach (string file in ServerFuseDB.m_FuseINIFiles)
            {
                census.text($"[{index++}]", DataRelative(file));
            }
        }

        global::System.Collections.Generic.SortedDictionary<uint, ServerFuse> fuses = ServerFuseDB.GetFuses();
        foreach ((uint id, ServerFuse fuse) in fuses)
        {
            using CensusScope scope = new(census, $"fuse 0x{id:x8}");
            census.hex("name", fuse.name.id);
            census.real("lifetime", fuse.lifetime);
            census.flag("death_fuse", fuse.deathFuse);
            census.flag("randomize", fuse.randomize);
            census.flag("destroy_root", fuse.destroyRoot);
            census.integer("burnings", fuse.burnings.Count);

            using CensusScope actions = new(census, "action");
            census.integer("count", fuse.actions.Count);
            int index = 0;
            foreach ((float time, FuseAction timed) in fuse.actions)
            {
                ServerFuseAction action = (ServerFuseAction)timed;
                using CensusScope element = new(census, $"[{index++}]");
                census.text("kind", ActionName(action));
                census.real("key", time);
                census.real("at_t", action.triggerTime);
                census.real("at_t_max", action.triggerTimeMax);

                global::System.Type type = action.GetType();
                if (type == typeof(IgniteFuseAction))
                {
                    IgniteFuseAction ignite = (IgniteFuseAction)action;
                    census.hex("fuse", ignite.fuse.id);
                    census.real("fuse_t", ignite.fuseT);
                }
                else if (type == typeof(DamageRootAction))
                {
                    DamageRootAction damage = (DamageRootAction)action;
                    census.integer("hitpoints", damage.hitpoints);
                    census.flag("relative", damage.relative);
                }
                else if (type == typeof(DestroyGroupAction))
                {
                    DestroyGroupAction destroy = (DestroyGroupAction)action;
                    census.text("group_name", destroy.groupName.value);
                    census.integer("fate", (long)destroy.fate);
                }
                else if (type == typeof(DamageGroupAction))
                {
                    DamageGroupAction damage = (DamageGroupAction)action;
                    census.text("group_name", damage.groupName.value);
                    census.integer("hitpoints", damage.hitpoints);
                    census.flag("relative", damage.relative);
                }
                else if (type == typeof(DestroyHardpointAttachmentAction))
                {
                    DestroyHardpointAttachmentAction destroy = (DestroyHardpointAttachmentAction)action;
                    census.text("hardpoint", destroy.hardpoint.value);
                    census.integer("fate", (long)destroy.fate);
                }
                else if (type == typeof(DamageHardpointAttachmentAction))
                {
                    DamageHardpointAttachmentAction damage = (DamageHardpointAttachmentAction)action;
                    census.text("hardpoint", damage.hardpoint.value);
                    census.integer("hitpoints", damage.hitpoints);
                    census.flag("relative", damage.relative);
                }
                else if (type == typeof(ImpulseAction))
                {
                    ImpulseAction impulse = (ImpulseAction)action;
                    census.text("hardpoint", impulse.hardpoint.value);
                    census.real("force", impulse.force);
                    census.real("radius", impulse.radius);
                    census.real("damage", impulse.damage);
                    census.vector("pos_offset", impulse.posOffset);
                }
                else if (type == typeof(TumbleAction))
                {
                    TumbleAction tumble = (TumbleAction)action;
                    census.real("ang_drag_scale", tumble.angDragScale);
                    census.vector("turn_throttle_low", tumble.turnThrottleLow);
                    census.vector("turn_throttle_high", tumble.turnThrottleHigh);
                    census.real("throttle_low", tumble.throttleLow);
                    census.real("throttle_high", tumble.throttleHigh);
                    census.flag("engine_kill", tumble.engineKill);
                }
                else if (type == typeof(MakeInvincibleAction))
                {
                    census.flag("turn_on", ((MakeInvincibleAction)action).turnOn);
                }
                else if (type == typeof(DumpCargoAction))
                {
                    census.text("origin_hardpoint", ((DumpCargoAction)action).originHardpoint.value);
                }
            }
        }
        using CensusScope scope1 = new(census, "fuse");
        census.integer("count", fuses.Count);
    }

    public static bool WriteCensus(string? path, bool withCommon = true)
    {
        CensusWriter? census = CensusWriter.Create(path!);
        if (census == null)
        {
            SERVER_ERROR("Server/Census.cpp", 322, $"cannot write the census to '{path}'\n");
            return false;
        }

        if (withCommon)
        {
            CensusCommon(census);
        }

        bool complete = true;
        if (global::Liberty.Game.Content.ContentModule.Current != null)
        {
            global::Liberty.Game.Content.Globals.ContentCensus(census);
        }
        else
        {
            SERVER_ERROR("Server/Census.cpp", 339, "Content.dll is not loaded or has no census\n");
            complete = false;
        }

        CensusGame(census);
        CensusBaseDB(census);
        CensusFuses(census);

        if (!census.Close())
        {
            SERVER_ERROR("Server/Census.cpp", 350, $"cannot write the census to '{path}'\n");
            return false;
        }
        return complete;
    }
}

internal static partial class Census_cpp
{
    internal static void WriteRecords<T>(CensusWriter census, string? key, RecordList<T> records) where T : BroadcastRecord, IBroadcastRecord
    {
        using CensusScope scope = new(census, key);
        census.integer("count", records.get_records().Count);
        int index = 0;
        foreach (T record in records.get_records())
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.hex("id", record.get_id());
            census.integer("client", record.client);
        }
    }

    internal static string? DataRelative(string? path)
    {
        string directory = global::Liberty.Files.FileSystems.DataFolder.Files != null ? global::Liberty.Files.FileSystems.DataFolder.Files.GetFileName() : "";
        if (directory.Length != 0 && path!.StartsWith(directory, global::System.StringComparison.OrdinalIgnoreCase))
        {
            return path.Substring(directory.Length).TrimStart('\\', '/');
        }
        return path!;
    }

    internal static void CensusGame(CensusWriter census)
    {
        census.section("server.game");
        census.text("game.initial_world", ServerModule.Current.initialWorld);
        census.real64("game.time", Globals.GetGameTime());

        census.section("server.system");
        foreach ((uint id, StarSystem system) in ServerModule.Current.SysMap)
        {
            using CensusScope scope = new(census, $"system 0x{id:x8}");
            census.hex("id", system.system != null ? system.system.get_id() : 0);
            census.flag("started", system.started);
            census.integer("ships", system.ships.count());
            census.integer("solars", system.solars.count());
            census.integer("loot", system.loot.count());
            census.integer("asteroids", system.asteroids.count());
        }
        using CensusScope scope1 = new(census, "system");
        census.integer("count", ServerModule.Current.SysMap.Count);
    }

    internal static string? ActionName(FuseAction action)
    {
        global::System.Type type = action.GetType();
        if (type == typeof(IgniteFuseAction))
        {
            return "ignite_fuse";
        }
        if (type == typeof(DestroyRootAction))
        {
            return "destroy_root";
        }
        if (type == typeof(DamageRootAction))
        {
            return "damage_root";
        }
        if (type == typeof(DestroyGroupAction))
        {
            return "destroy_group";
        }
        if (type == typeof(DamageGroupAction))
        {
            return "damage_group";
        }
        if (type == typeof(DestroyHardpointAttachmentAction))
        {
            return "destroy_hp_attachment";
        }
        if (type == typeof(DamageHardpointAttachmentAction))
        {
            return "damage_hp_attachment";
        }
        if (type == typeof(ImpulseAction))
        {
            return "impulse";
        }
        if (type == typeof(TumbleAction))
        {
            return "tumble";
        }
        if (type == typeof(MakeInvincibleAction))
        {
            return "make_invincible";
        }
        if (type == typeof(DumpCargoAction))
        {
            return "dump_cargo";
        }
        return "unknown";
    }
}
