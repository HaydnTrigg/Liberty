
namespace Liberty.Client;
using static Liberty.Client.LocationController_cpp;

public partial class LocationBaseState
{
    public MirrorDatabase<MissionVendorProperties> missions = new();
    public MirrorDatabase<NewsBroadcastProperties> news = new();
    public LocationMarket market = new();
    public uint news_item = unchecked((uint)(-1));
    public uint start_room = 0;
}

public partial class LocationRoomState
{
    public MirrorDatabase<CharacterProperties> characters = new();
    public MirrorDatabase<ScriptBehavior> behaviors = new();
    public MirrorDatabase<AmbientScriptProperties> ambients = new();
}

public partial class LocationController
{
    public LocationController()
    {
        base_object = 0;
        base_entered = false;
        offline = false;
        reset();
    }

    protected virtual void Destruct()
    {
        shutdown();
    }

    public void Delete() => Destruct();

    public void reset()
    {
        @base = 0;
        room = 0;
        current_base = null;
        current = null;
        pending_location = 0;
        pending_sounds = false;
        elapsed = 0.0f;
        delay = 0.0f;
        changing_location = false;
    }

    public void refresh_inventory()
    {
        Win3D? window = Win3D_Find("NN_Inventory");
        if (window != null && window.as_control() != null)
        {
            window.as_control()!.handle_message(INVENTORY_GOODS_CHANGED, 0, 0);
        }
    }

    public void force_release_room(LocationRoomEntry entry)
    {
        uint location = entry.data!.roomID;
        LocationRoomEntry? room_entry = find_room(location);
        if (room_entry!.refs > 0)
        {
            release_room(location);
            room_entry.refs = 0;
        }
    }

    public void force_release_base(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        if (entry!.refs > 0)
        {
            release_base(base_id);
            entry.refs = 0;
        }
    }

    public void shutdown()
    {
        foreach (LocationBaseEntry entry in bases)
        {
            foreach (LocationRoomEntry room_entry in entry.rooms)
            {
                force_release_room(room_entry);
            }
            force_release_base(entry.data!.get_base_id());
        }
        bases.clear();
        room_map.clear();
        base_map.clear();
        NavBar_Close();
    }

    public void startup()
    {
        foreach (BaseData? data in BaseDataList_get()!.baseDataList)
        {
            LocationBaseEntry entry = new();
            entry.data = data;
            entry.state = null;
            entry.refs = 0;
            foreach (RoomData? room_data in data!.roomDataList)
            {
                LocationRoomEntry room_entry = new();
                room_entry.data = room_data;
                room_entry.state = null;
                room_entry.control = null;
                room_entry.refs = 0;
                entry.rooms.push_back(room_entry);
            }
            bases.push_back(entry);
        }

        foreach (LocationBaseEntry entry in bases)
        {
            base_map.insert(StdPair.make_pair<uint, LocationBaseEntry?>(entry.data!.get_base_id(), entry));
            foreach (LocationRoomEntry room_entry in entry.rooms)
            {
                room_map.insert(StdPair.make_pair<uint, LocationRoomEntry?>(room_entry.data!.roomID, room_entry));
            }
        }
    }

    public void update(float dt)
    {
        if (!IsNullID(pending_location))
        {
            elapsed += dt;
            if (elapsed >= delay)
            {
                go_to_location(pending_location);
                if (pending_sounds)
                {
                    play_room_sounds(pending_location);
                }
                pending_location = 0;
                pending_sounds = false;
            }
        }
    }

    public LocationBaseEntry? find_base(uint base_id)
    {
        var it = base_map.find(base_id);
        if (it != base_map.end())
        {
            return it.Value.second;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not find base id %d\n", "Lancer/gf/LocationController.cpp", 261,
            base_id);
        return null;
    }

    public LocationRoomEntry? find_room(uint location)
    {
        var it = room_map.find(location);
        if (it != room_map.end())
        {
            return it.Value.second;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not find location id %d\n", "Lancer/gf/LocationController.cpp",
            274, location);
        return null;
    }

    public LocationBaseState? base_state(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        return entry != null ? entry.state : null;
    }

    public LocationRoomState? room_state(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        return entry != null ? entry.state : null;
    }

    public LocationBaseEntry? find_location_base(uint location)
    {
        RoomData? data = BaseDataList_get()!.get_unloaded_room_data(location);
        if (data != null)
        {
            return find_base(data.baseID);
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not find location %d\n", "Lancer/gf/LocationController.cpp", 297,
            location);
        return null;
    }

    public void unref_room(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        if (entry != null && --entry.refs == 0)
        {
            release_room(location);
        }
    }

    public void acquire_base(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        BaseData? data = entry!.data;
        entry.state = new LocationBaseState();
        foreach (LocationRoomEntry room_entry in entry.rooms)
        {
            room_entry.data!.load();
        }
        if (offline)
        {
            return;
        }

        LocationBaseState state = entry.state;
        state.missions.reset();
        state.news.reset();
        if (Globals.g_pServer != null)
        {
            Globals.g_pServer.BaseInfoRequest(base_id, clientID, true);
        }
        if (!state.missions.synchronize() || !state.news.synchronize())
        {
            SynchronizationFailed();
            return;
        }

        int count = state.news.count();
        if (count > 0)
        {
            state.news_item = state.news.at(CRuntime.rand() * count / (CRuntime.RAND_MAX + 1))!.get_key();
        }
        else
        {
            state.news_item = unchecked((uint)-1);
        }
        state.market.init(data!.get_price_variance(), null);

        base_object = FindBaseObject(base_id);
        if (base_object != 0)
        {
            byte visited = 0;
            Player_GetVisitedState(base_object, ref visited);
            visited |= 0x1E;
            Player_SetVisitedState(base_object, visited, true);
        }
        StoryStar_ForgetLastObjective();
    }

    public void release_base(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.BaseInfoRequest(base_id, clientID, false);
        }
        foreach (LocationRoomEntry room_entry in entry!.rooms)
        {
            room_entry.data!.unload();
        }
        entry.state = null;
    }

    public void acquire_room(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        uint base_id = find_base(entry!.data!.baseID)!.data!.get_base_id();
        entry.state = new LocationRoomState();
        entry.state.characters.reset();
        entry.state.behaviors.reset();
        entry.state.ambients.reset();
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.LocationInfoRequest(location, clientID, true);
        }
        entry.control = new RoomObject();
        entry.control.init(base_id, location);
        if (!offline)
        {
            if (!entry.state.characters.synchronize() || !entry.state.behaviors.synchronize()
                || !entry.state.ambients.synchronize())
            {
                SynchronizationFailed();
                return;
            }
        }
        entry.control.enter();
        NavBar_Open();
    }

    public void release_room(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.LocationInfoRequest(location, clientID, false);
        }
        entry!.control?.Delete();
        entry.control = null;
        entry.state = null;
    }

    public BaseData? get_base_data(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        return entry != null ? entry.data : null;
    }

    public bool is_room_loaded(uint location)
    {
        RoomData? data = get_room_data(location);
        return data != null && data.loaded;
    }

    public RoomData? get_room_data(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        return entry != null ? entry.data : null;
    }

    public RoomObject? get_current_room()
    {
        if (!IsNullID(room))
        {
            return find_room(room)!.control;
        }
        return null;
    }

    public uint location_id(uint base_id, string? room_name)
    {
        return MakeLocationID(base_id, room_name);
    }

    public LocationMarket? get_market(uint base_id)
    {
        LocationBaseState? state = base_state(base_id);
        return state != null ? state.market : null;
    }

    public void set_start_room(uint base_id, uint start_room)
    {
        LocationBaseState? state = base_state(base_id);
        if (state != null)
        {
            state.start_room = start_room;
        }
    }

    public MirrorDatabase<NewsBroadcastProperties>? get_news(uint base_id)
    {
        LocationBaseState? state = base_state(base_id);
        return state != null ? state.news : null;
    }

    public void update_news_broadcast(NewsBroadcastProperties news)
    {
        LocationBaseState? state = base_state(news.@base);
        if (state != null)
        {
            state.news.update(news);
        }
    }

    public void destroy_news_broadcast(uint base_id, uint key)
    {
        LocationBaseState? state = base_state(base_id);
        if (state != null)
        {
            state.news.destroy(key);
        }
    }

    public void complete_news_broadcast_list(uint base_id)
    {
        LocationBaseState? state = base_state(base_id);
        if (state != null)
        {
            state.news.complete();
        }
    }

    public MirrorDatabase<MissionVendorProperties>? get_missions(uint base_id)
    {
        LocationBaseState? state = base_state(base_id);
        return state != null ? state.missions : null;
    }

    public void update_mission_computer(MissionVendorProperties mission)
    {
        LocationBaseState? state = base_state(mission.@base);
        if (state != null)
        {
            state.missions.update(mission);
        }
    }

    public void destroy_mission_computer(uint base_id, uint key)
    {
        LocationBaseState? state = base_state(base_id);
        if (state != null)
        {
            state.missions.destroy(key);
        }
    }

    public void complete_mission_computer_list(uint base_id)
    {
        LocationBaseState? state = base_state(base_id);
        if (state != null)
        {
            state.missions.complete();
        }
    }

    public MirrorDatabase<CharacterProperties>? get_characters(uint location)
    {
        LocationRoomState? state = room_state(location);
        return state != null ? state.characters : null;
    }

    public void update_character(CharacterProperties character)
    {
        LocationRoomEntry? entry = find_room(character.room);
        if (entry == null)
        {
            return;
        }
        if (entry.state != null)
        {
            entry.state.characters.update(character);
        }
        if (entry.control != null)
        {
            entry.control.update_character(character);
        }
    }

    public void destroy_character(uint location, uint key)
    {
    }

    public void complete_character_list(uint location)
    {
        LocationRoomState? state = room_state(location);
        if (state != null)
        {
            state.characters.complete();
        }
    }

    public MirrorDatabase<ScriptBehavior>? get_script_behaviors(uint location)
    {
        LocationRoomState? state = room_state(location);
        return state != null ? state.behaviors : null;
    }

    public void update_script_behavior(ScriptBehavior behavior)
    {
        LocationRoomState? state = room_state(behavior.room);
        if (state != null)
        {
            state.behaviors.update(behavior);
        }
    }

    public void destroy_script_behavior(uint location, uint key)
    {
        LocationRoomState? state = room_state(location);
        if (state != null)
        {
            state.behaviors.destroy(key);
        }
    }

    public void complete_script_behavior_list(uint location)
    {
        LocationRoomState? state = room_state(location);
        if (state != null)
        {
            state.behaviors.complete();
        }
    }

    public MirrorDatabase<AmbientScriptProperties>? get_ambient_scripts(uint location)
    {
        LocationRoomState? state = room_state(location);
        return state != null ? state.ambients : null;
    }

    public void update_ambient_script(AmbientScriptProperties script)
    {
        LocationRoomState? state = room_state(script.room);
        if (state != null)
        {
            state.ambients.update(script);
        }
    }

    public void destroy_ambient_script(uint location, uint key)
    {
        LocationRoomState? state = room_state(location);
        if (state != null)
        {
            state.ambients.destroy(key);
        }
    }

    public void complete_ambient_script_list(uint location)
    {
        LocationRoomState? state = room_state(location);
        if (state != null)
        {
            state.ambients.complete();
        }
    }

    public void enter_base_at_start(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        if (entry == null)
        {
            return;
        }
        enter_base(base_id);
        uint start = entry.state!.start_room;
        if (start == 0)
        {
            if (Globals.g_pServer != null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/gf/LocationController.cpp", 645,
                    "Failed to get start location\n");
            }
            start = entry.data!.get_start_location();
        }
        play_room_sounds(start);
        go_to_location(start);
    }

    public void leave_base(uint base_id)
    {
        if (!IsNullID(room))
        {
            leave_room(room);
        }
        LocationBaseEntry? entry = find_base(base_id);
        if (entry != null && --entry.refs == 0)
        {
            release_base(base_id);
        }
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.BaseExit(base_id, clientID);
        }
        @base = 0;
        NavBar_Close();
    }

    public void leave_current_base()
    {
        if (!IsNullID(@base))
        {
            leave_base(@base);
        }
    }

    public void enter_base(uint base_id)
    {
        LocationBaseEntry? entry = find_base(base_id);
        if (entry == null)
        {
            return;
        }
        @base = base_id;
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.BaseEnter(base_id, clientID);
        }
        if (entry.refs == 0)
        {
            acquire_base(base_id);
        }
        entry.refs++;
    }

    public BaseData? get_current_base_data()
    {
        return get_base_data(@base);
    }

    public uint location_base_id(uint location)
    {
        if (location != 0)
        {
            LocationBaseEntry? entry = find_location_base(location);
            if (entry != null)
            {
                return entry.data!.get_base_id();
            }
        }
        return 0;
    }

    public void go_to_location(uint location)
    {
        LocationRoomEntry? entry = find_room(location);
        if (entry == null)
        {
            return;
        }
        changing_location = true;
        uint from = location_base_id(room);
        uint to = location_base_id(location);
        if (from != 0 && to != 0 && from != to)
        {
            leave_base(from);
            enter_base(to);
            Player_SetBase(to);
            Player_SetLocation(location);
            MissionBriefing_SetBase(to);
        }
        else if (!IsNullID(room))
        {
            leave_room(room);
        }

        room = location;
        current_base = find_location_base(location);
        current = entry;
        elapsed = 0.0f;
        delay = 0.0f;
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.LocationEnter(location, clientID);
        }

        if (entry.refs == 0)
        {
            acquire_room(room);
        }
        entry.refs++;
        changing_location = false;
    }

    public void leave_room(uint location)
    {
        ArrivalText_Close();
        unref_room(room);
        if (!offline && Globals.g_pServer != null)
        {
            Globals.g_pServer.LocationExit(location, clientID);
        }
        room = 0;
        current_base = null;
        current = null;
        refresh_inventory();
    }

    public void go_to_location_later(uint location, float seconds, bool play_sounds)
    {
        pending_location = location;
        pending_sounds = play_sounds;
        elapsed = 0.0f;
        delay = seconds;
    }

    public void play_room_sounds(uint location)
    {
        RoomData? data = get_room_data(location);
        if (data == null)
        {
            return;
        }
        ID_String music = data.music;
        ID_String ambience = data.ambientSound;
        if (!base_entered)
        {
            if (!data.musicLooped)
            {
                music.clear();
            }
            if (!data.ambientSoundLooped)
            {
                ambience.clear();
            }
        }
        Sound_PlayMusic(music, data.musicLooped, -1.0f);
        Sound_PlayAmbience(ambience, data.ambientSoundLooped, -1.0f);
        base_entered = false;
        float fade = ScriptSequenceController.default_fade_time();
        scriptSequences.set_volume(-96.0f);
        scriptSequences.fade_volume(0.0f, fade);
    }

    public void draw_current_room()
    {
        if (current != null && current.control != null)
        {
            current.control.draw_room();
        }
    }

    public uint get_base_name()
    {
        BaseData? data = get_current_base_data();
        if (data == null)
        {
            return 0;
        }
        Universe.IBase? universe_base = Universe.get_base(data.get_base_id());
        if (universe_base == null)
        {
            return 0;
        }
        return universe_base.get_name();
    }

    public uint get_base_object()
    {
        return base_object;
    }
}

public static partial class Globals
{
    public static RoomObject? LocationController_GetRoom()
    {
        if (!IsNullID(locationController.room))
        {
            return locationController.find_room(locationController.room)!.control;
        }
        return null;
    }

    public static BaseCamera? LocationController_GetCamera()
    {
        RoomObject? room = LocationController_GetRoom();
        if (room == null)
        {
            return null;
        }
        return room.get_camera();
    }
}

internal static partial class LocationController_cpp
{
    internal const uint INVENTORY_GOODS_CHANGED = 0x4B;

    internal static LocationController? MakeLocationController_controller;
    internal static bool MakeLocationController_controller_guard;

    internal static LocationController MakeLocationController()
    {
        if (!MakeLocationController_controller_guard)
        {
            MakeLocationController_controller = new LocationController();
            MakeLocationController_controller_guard = true;
        }
        return MakeLocationController_controller!;
    }

    internal static void SynchronizationFailed()
    {
        if (SinglePlayer())
        {
            Main_ReturnToIntro();
        }
        else
        {
            serverConnectionLost = true;
        }
    }

    internal static uint FindBaseObject(uint @base)
    {
        if (Globals.g_pServer != null)
        {
            Universe.ISystem? system = Universe.get_system(Player_GetSystem());
            Universe.ISystem.Object @object = new();
            uint objects = system!.get_object_count();
            for (uint i = 0; i < objects; i++)
            {
                if (system.get_object((int)i, @object) && @object.baseID == @base)
                {
                    return CreateID(@object.nickname);
                }
            }
        }
        return 0;
    }
}
