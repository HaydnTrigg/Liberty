using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public static class ServerCensus
{
    internal static void WriteRecords<T>(CensusWriter census, string key, RecordList<T> records) where T : BroadcastRecord, IBroadcastRecord
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", records.GetRecords().Count);
        int index = 0;
        foreach (T record in records.GetRecords())
        {
            using CensusScope element = new(census, $"[{index++}]");
            census.Hex("id", record.GetId());
            census.Integer("client", record.Client.Value);
        }
    }

    internal static string DataRelative(string path)
    {
        string directory = global::Liberty.Files.FileSystems.DataFolder.Files != null ? global::Liberty.Files.FileSystems.DataFolder.Files.GetFileName() : "";
        if (directory.Length != 0 && path.StartsWith(directory, global::System.StringComparison.OrdinalIgnoreCase))
        {
            return path.Substring(directory.Length).TrimStart('\\', '/');
        }
        return path;
    }

    internal static void CensusGame(CensusWriter census)
    {
        census.Section("server.game");
        census.Text("game.initial_world", ServerModule.Current._initialWorld);
        census.Double("game.time", GameServer.GetGameTime());

        census.Section("server.system");
        foreach ((SystemId id, StarSystem system) in ServerModule.Current._systemMap)
        {
            using CensusScope scope = new(census, $"system 0x{id:x8}");
            census.Hex("id", system.GetSystem() is { } universeSystem ? universeSystem.GetId().Value : 0);
            census.Flag("started", system.Started);
            census.Integer("ships", system.Ships.Count());
            census.Integer("solars", system.Solars.Count());
            census.Integer("loot", system.Loot.Count());
            census.Integer("asteroids", system.Asteroids.Count());
        }
        using CensusScope listScope = new(census, "system");
        census.Integer("count", ServerModule.Current._systemMap.Count);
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

    public static bool WriteCensus(string path, bool withCommon = true)
    {
        CensusWriter? census = CensusWriter.Create(path);
        if (census == null)
        {
            GameLog.Error($"cannot write the census to '{path}'");
            return false;
        }

        if (withCommon)
        {
            CommonCensus.Write(census);
        }

        bool complete = true;
        if (global::Liberty.Game.Content.ContentModule.IsLoaded)
        {
            ContentCensus.Write(census);
        }
        else
        {
            GameLog.Error("Content.dll is not loaded or has no census");
            complete = false;
        }

        CensusGame(census);
        WriteBases(census);
        WriteFuses(census);

        if (!census.Close())
        {
            GameLog.Error($"cannot write the census to '{path}'");
            return false;
        }
        return complete;
    }

    public static void WriteBases(CensusWriter census)
    {
        census.Section("server.base");
        BaseDatabase database = BaseDatabase.Get();
        int index = 0;
        foreach (ServerBaseInfo @base in database._bases)
        {
            using CensusScope scope = new(census, $"base[{index++}]");
            census.Hex("id", @base._id.Value);
            census.Hex("data", @base.Data != null ? @base.Data.GetBaseId().Value : 0);
            WriteRecords(census, "mission", @base._missions);
            WriteRecords(census, "news", @base._news);
            census.Integer("clients", @base._clients.Count);

            using CensusScope rooms = new(census, "room");
            census.Integer("count", @base._rooms.Count);
            int roomIndex = 0;
            foreach (BaseRoom room in @base._rooms)
            {
                using CensusScope element = new(census, $"[{roomIndex++}]");
                census.Hex("id", room._id.Value);
                census.Hex("data", room._data != null ? room._data.RoomId.Value : 0);
                census.Hex("start_room", room.GetStartRoom().Value);
                census.Integer("placements", room.GetPlacementCount());
                WriteRecords(census, "character", room._characters);
                WriteRecords(census, "behavior", room._behaviors);
                WriteRecords(census, "ambient", room._ambients);
                census.Integer("clients", room._clients.Count);
            }
        }
        {
            using CensusScope scope = new(census, "base");
            census.Integer("count", index);
        }

        using CensusScope listScope = new(census, "base_db");
        census.Integer("base_map", database._baseMap.Count);
        foreach ((BaseId id, ServerBaseInfo @base) in database._baseMap)
        {
            census.Hex($"base_map 0x{id:x8}", @base.GetId().Value);
        }
        census.Integer("room_map", database._roomMap.Count);
        foreach ((RoomId id, BaseRoom room) in database._roomMap)
        {
            census.Hex($"room_map 0x{id:x8}", room.GetId().Value);
        }
        census.Integer("character_map", database._characterRooms.Count);
        census.Integer("behavior_map", database._behaviorRooms.Count);
        census.Integer("mission_map", database._missionBases.Count);
        census.Integer("news_map", database._newsBases.Count);
        census.Integer("ambient_map", database._ambientRooms.Count);
    }

    public static void WriteFuses(CensusWriter census)
    {
        census.Section("server.fuse");
        {
            using CensusScope scope = new(census, "fuse_file");
            census.Integer("count", ServerFuseDatabase.FuseIniFiles.Count);
            int index = 0;
            foreach (string file in ServerFuseDatabase.FuseIniFiles)
            {
                census.Text($"[{index++}]", DataRelative(file));
            }
        }

        global::System.Collections.Generic.SortedDictionary<uint, ServerFuse> fuses = ServerFuseDatabase.GetFuses();
        foreach ((uint id, ServerFuse fuse) in fuses)
        {
            using CensusScope scope = new(census, $"fuse 0x{id:x8}");
            census.Hex("name", fuse.Name.Id);
            census.Real("lifetime", fuse.Lifetime);
            census.Flag("death_fuse", fuse.DeathFuse);
            census.Flag("randomize", fuse.Randomize);
            census.Flag("destroy_root", fuse.DestroyRoot);
            census.Integer("burnings", fuse.Burnings.Count);

            using CensusScope actions = new(census, "action");
            census.Integer("count", fuse.Actions.Count);
            int index = 0;
            foreach ((float time, FuseAction timed) in fuse.Actions)
            {
                ServerFuseAction action = (ServerFuseAction)timed;
                using CensusScope element = new(census, $"[{index++}]");
                census.Text("kind", ActionName(action));
                census.Real("key", time);
                census.Real("at_t", action.TriggerTime);
                census.Real("at_t_max", action.TriggerTimeMax);

                global::System.Type type = action.GetType();
                if (type == typeof(IgniteFuseAction))
                {
                    IgniteFuseAction ignite = (IgniteFuseAction)action;
                    census.Hex("fuse", ignite.Fuse.Id);
                    census.Real("fuse_t", ignite.FuseStartTime);
                }
                else if (type == typeof(DamageRootAction))
                {
                    DamageRootAction damage = (DamageRootAction)action;
                    census.Integer("hitpoints", damage.Hitpoints);
                    census.Flag("relative", damage.Relative);
                }
                else if (type == typeof(DestroyGroupAction))
                {
                    DestroyGroupAction destroy = (DestroyGroupAction)action;
                    census.Text("group_name", destroy.GroupName.Value);
                    census.Integer("fate", (long)destroy.Fate);
                }
                else if (type == typeof(DamageGroupAction))
                {
                    DamageGroupAction damage = (DamageGroupAction)action;
                    census.Text("group_name", damage.GroupName.Value);
                    census.Integer("hitpoints", damage.Hitpoints);
                    census.Flag("relative", damage.Relative);
                }
                else if (type == typeof(DestroyHardpointAttachmentAction))
                {
                    DestroyHardpointAttachmentAction destroy = (DestroyHardpointAttachmentAction)action;
                    census.Text("hardpoint", destroy.Hardpoint.Value);
                    census.Integer("fate", (long)destroy.Fate);
                }
                else if (type == typeof(DamageHardpointAttachmentAction))
                {
                    DamageHardpointAttachmentAction damage = (DamageHardpointAttachmentAction)action;
                    census.Text("hardpoint", damage.Hardpoint.Value);
                    census.Integer("hitpoints", damage.Hitpoints);
                    census.Flag("relative", damage.Relative);
                }
                else if (type == typeof(ImpulseAction))
                {
                    ImpulseAction impulse = (ImpulseAction)action;
                    census.Text("hardpoint", impulse.Hardpoint.Value);
                    census.Real("force", impulse.Force);
                    census.Real("radius", impulse.Radius);
                    census.Real("damage", impulse.Damage);
                    census.Vector("pos_offset", impulse.PositionOffset);
                }
                else if (type == typeof(TumbleAction))
                {
                    TumbleAction tumble = (TumbleAction)action;
                    census.Real("ang_drag_scale", tumble.AngularDragScale);
                    census.Vector("turn_throttle_low", tumble.TurnThrottleLow);
                    census.Vector("turn_throttle_high", tumble.TurnThrottleHigh);
                    census.Real("throttle_low", tumble.ThrottleLow);
                    census.Real("throttle_high", tumble.ThrottleHigh);
                    census.Flag("engine_kill", tumble.EngineKill);
                }
                else if (type == typeof(MakeInvincibleAction))
                {
                    census.Flag("turn_on", ((MakeInvincibleAction)action).TurnOn);
                }
                else if (type == typeof(DumpCargoAction))
                {
                    census.Text("origin_hardpoint", ((DumpCargoAction)action).OriginHardpoint.Value);
                }
            }
        }
        using CensusScope listScope = new(census, "fuse");
        census.Integer("count", fuses.Count);
    }
}
