
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubMisc_cpp;

public static partial class Pub
{
    public static int TranslateGoodToMsgIdPrefix(uint good, ref string prefix)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        if (info == null)
        {
            return -4;
        }
        prefix = Text.Fit(((CommReferrable)info).GetMsgIdPrefix(), 64 - 1);
        return 0;
    }

    public static int TranslateShipToMsgIdPrefix(uint arch_id, ref string prefix)
    {
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -4;
        }
        prefix = Text.Fit(((CommReferrable)ship).GetMsgIdPrefix(), 64 - 1);
        return 0;
    }

    public static int TranslateSystemToMsgIdPrefix(uint system, ref string prefix)
    {
        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return -4;
        }
        prefix = Text.Fit(info.GetMsgIdPrefix(), 64 - 1);
        return 0;
    }

    public static bool SinglePlayer()
    {
        return global::Liberty.Game.Common.Globals.SinglePlayer();
    }

    public static int GetFullHealth(uint arch_id, ref uint hit_pts)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -2;
        }
        hit_pts = (uint)FloatToInt(ship.hitPoints);
        return 0;
    }

    public static int GetShipArchSTRID(uint arch_id, ref uint name)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }

        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -2;
        }
        name = ship.idsName;
        return (name & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int FindHardpoint(string? name, uint arch_id, ref Vector position, ref Matrix3 orientation)
    {
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -2;
        }

        int archetype = 0;
        if (!Archetype.Load(ship.archName, ref archetype,
            ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>()))
        {
            return -2;
        }

        int result = HardpointPositionA(archetype, name, ref position, ref orientation) ? 0 : -3;
        DALib.Engine.ReleaseArchetype(archetype);
        return result;
    }

    public static int GetShipID(ref uint arch_id, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        arch_id = Archetype.GetShipID(new ID_String(nickname));
        return (arch_id & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int GetType(uint arch_id, ref uint type)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -2;
        }
        type = ship.type;
        return 0;
    }

    public static int GetSolarType(uint arch_id, ref uint type)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        Archetype.Solar? solar = Archetype.GetSolar(arch_id);
        if (solar == null)
        {
            return -2;
        }
        type = solar.type;
        return 0;
    }

    public static int GetMaxHitPoints(uint arch_id, ref int hit_pts)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        Archetype.Solar? solar = Archetype.GetSolar(arch_id);
        if (solar == null)
        {
            return -2;
        }
        hit_pts = FloatToInt(solar.hitPoints);
        return 0;
    }

    public static int GetGoodProperties(uint good, ref float volume, ref float price)
    {
        if ((good & 0x3FFFFFFF) == 0)
        {
            return -4;
        }

        Archetype.Equipment? equipment = Archetype.GetEquipment(Good2Arch(good));
        if (equipment == null)
        {
            return -2;
        }
        volume = equipment.volume;
        price = equipment.mass;
        return 0;
    }

    public static int IsCommodity(uint good, ref bool commodity)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        if (info == null)
        {
            return -4;
        }
        commodity = info.type == 0;
        return 0;
    }

    public static int GetCargoHoldSize(uint arch_id, ref uint volume)
    {
        volume = 0;
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return -2;
        }
        volume = (uint)FloatToInt(ship.holdSize);
        return 0;
    }

    public static int GetLoadoutName(uint loadout, ref string name, int size)
    {
        if (name == null || name.Length == 0)
        {
            return -2;
        }

        Loadout.Map? map = Loadout.Get(loadout);
        if (map == null)
        {
            return -2;
        }
        string? nickname = map.nickname.get_string();
        if (nickname == null)
        {
            return -2;
        }

        CopyTruncated(ref name, size, nickname);
        return 0;
    }

    public static int GetLoadoutID(ref uint loadout, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        uint id = Loadout.GetID(nickname);
        if (id == 0)
        {
            return -2;
        }
        loadout = id;
        return 0;
    }

    public static int GetLoadout(EquipDescVector equipment, uint loadout)
    {
        if (loadout == 0)
        {
            return -4;
        }
        Loadout.Map? map = Loadout.Get(loadout);
        if (map == null)
        {
            return -2;
        }
        equipment.CopyFrom(map.equipment);
        return 0;
    }

    public static int GetEquipmentID(ref uint arch_id, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        arch_id = Archetype.GetEquipmentID(new ID_String(nickname));
        return (arch_id & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int GetGoodID(ref uint good, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        GoodInfo? info = GoodList.find_by_nickname(nickname);
        if (info == null)
        {
            return -2;
        }
        good = info.goodID;
        return (good & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int TranslateArchToGood(uint arch_id, ref uint good)
    {
        if (arch_id == 0)
        {
            return -4;
        }
        good = Arch2Good(arch_id);
        return (good & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int GetVoiceID(ref uint voice, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        voice = CreateID(nickname);
        return 0;
    }

    public static int GetCostumeID(ref int costume_id, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        costume? found = GetCostumeDescriptions().find_costume(nickname);
        costume_id = found != null ? (int)found.id : 0;
        return costume_id != 0 ? 0 : -2;
    }

    public static global::Liberty.Files.FileSystems.FileSystem? GetDataPath()
    {
        return DALib.Data;
    }

    public static int GetTime(ref double seconds)
    {
        seconds = Globals.GetGameTime() * DaysPerSecond;
        return 0;
    }

    public static int GetRwTime(ref double seconds)
    {
        seconds = Globals.GetGameTime();
        return 0;
    }

    public static bool NextSystemID(ref uint system)
    {
        Universe.ISystem? info = Universe.GetFirstSystem();
        if (system != 0)
        {
            while (info != null)
            {
                bool found = info.get_id() == system;
                info = Universe.GetNextSystem();
                if (found)
                {
                    break;
                }
            }
        }

        if (info == null)
        {
            return false;
        }
        system = info.get_id();
        return true;
    }

    public static bool NextBaseID(ref uint @base)
    {
        Universe.IBase? info = Universe.GetFirstBase();
        if (@base != 0)
        {
            while (info != null)
            {
                bool found = info.get_id() == @base;
                info = Universe.GetNextBase();
                if (found)
                {
                    break;
                }
            }
        }

        if (info == null)
        {
            return false;
        }
        @base = info.get_id();
        return true;
    }

    public static int GetSystemID(ref uint system, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }
        uint id = Universe.get_system_id(nickname);
        if ((id & 0x3FFFFFFF) == 0)
        {
            return -2;
        }
        system = id;
        return 0;
    }

    public static int GetSystemGateConnection(uint gate, ref uint system)
    {
        system = Universe.get_gate_system(gate);
        return (system & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public static int GetBaseID(ref uint @base, string? nickname)
    {
        @base = 0;
        if (nickname == null || nickname.Length == 0)
        {
            return -4;
        }

        uint id = Universe.get_base_id(nickname);
        if ((id & 0x3FFFFFFF) == 0)
        {
            return -4;
        }
        @base = id;
        return 0;
    }

    public static int BuildSystemReader(INI_Reader ini, uint system)
    {
        ini.close();

        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return -2;
        }

        string path = "";
        Universe.get_filename(ref path, info.get_file());
        if (!ini.open(path, false))
        {
            SERVER_ERROR("Server/pubMisc.cpp", 505, "missing System file '%s'", path);
            return -2;
        }
        return 0;
    }

    public static int BuildBaseReader(INI_Reader ini, uint @base)
    {
        ini.close();

        Universe.IBase? info = Universe.get_base(@base);
        if (info == null)
        {
            return -2;
        }

        string directory = Text.Fit(DALib.Data.GetFileName(), CRuntime.MAX_PATH - 1);
        string path = CRuntime._makepath(null, directory, info.get_file(), null);
        return ini.open(path, false) ? 0 : -2;
    }

    public static uint GetSystemNickname(ref string nickname, uint size, uint system)
    {
        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return 0;
        }
        string? text = info.get_nickname();
        uint needed = (uint)text.Length + 1;
        if (size < needed)
        {
            return needed;
        }
        nickname = text;
        return 0;
    }

    public static uint GetBaseNickname(ref string nickname, uint size, uint @base)
    {
        Universe.IBase? info = Universe.get_base(@base);
        if (info == null)
        {
            return 0;
        }
        string? text = info.get_nickname();
        uint needed = (uint)text.Length + 1;
        if (size < needed)
        {
            return needed;
        }
        nickname = text;
        return 0;
    }

    public static int GetBaseStridName(ref uint name, uint @base)
    {
        Universe.IBase? info = Universe.get_base(@base);
        if (info == null)
        {
            return -2;
        }
        name = info.get_name();
        return 0;
    }

    internal static readonly string[] GetLocations_rooms = ["Bar", "Deck", "Trader", "Equipment", "Cityscape", "ShipDealer", "Planetside"];

    public static int GetLocations(uint @base, global::System.Span<uint> locations, uint max_locations, ref uint count)
    {
        uint found = 0;
        if (BaseDataList_get().get_base_data(@base) != null)
        {
            foreach (string room in GetLocations_rooms)
            {
                uint location = MakeLocationID(@base, room);
                if (BaseDataList_get().get_room_data(location) != null && found < max_locations)
                {
                    locations[(int)found++] = location;
                }
            }
        }
        count = found;
        return 0;
    }

    public static uint GetLocationNickname(ref string nickname, uint size, uint location)
    {
        RoomData? room = BaseDataList_get().get_room_data(location);
        if (room == null)
        {
            return 0;
        }
        string? text = room.nickname;
        uint needed = (uint)text.Length + 1;
        if (size < needed)
        {
            return needed;
        }
        nickname = text;
        return 0;
    }

    public static int GetBases(uint system, global::System.Span<uint> bases, uint max_bases, ref uint count)
    {
        uint found = 0;
        for (Universe.IBase? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            if (@base.get_system() == system && found < max_bases)
            {
                bases[(int)found++] = @base.get_id();
            }
        }
        count = found;
        return 0;
    }

    public static int GetSystem(ref uint system, uint @base)
    {
        system = 0;
        Universe.IBase? info = Universe.get_base(@base);
        if (info == null)
        {
            return -2;
        }
        system = info.get_system();
        return 0;
    }

    public static int SetTimer(uint controller, Pub.Controller.TimerExpired expired, float seconds)
    {
        if (seconds < 0.0f)
        {
            return -4;
        }

        Timer timer = new();
        timer.controller = controller;
        timer.expired.CopyFrom(expired);
        timer.time = seconds;
        timers.push_back(timer);
        return 0;
    }

    public static uint GetNicknameId(string? nickname)
    {
        return CreateID(nickname);
    }

    public static ushort MakeId(string? name)
    {
        return global::Liberty.Game.Common.Globals.MakeId(name);
    }

    public static void DebugPrint(string? text, int level)
    {
        switch (level)
        {
            case 1:
                SERVER_WARNING("Server/pubMisc.cpp", 691, "pub: %s", text);
                break;

            case 2:
                SERVER_ERROR("Server/pubMisc.cpp", 695, "pub: %s", text);
                break;
        }
    }

    public static int Save(uint client, uint slot)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && Players.is_valid(client))
        {
            if (slot == 1)
            {
                Players[client].save();
            }
            else
            {
                Players[client].save(slot);
            }
        }
        return 0;
    }

    public static int GetNavMapScale(uint system, ref float scale)
    {
        scale = 0.0f;
        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return -1;
        }
        scale = info.get_nav_map_scale();
        return 0;
    }
}

public static partial class Pub
{
    public static partial class Audio
    {
        public static int SetMusic(uint client, in Pub.Audio.Tryptich music)
        {
            pClient.Send_FLPACKET_SERVER_SET_MUSIC(client, music.spaceMusic, music.dangerMusic, music.battleMusic, music.overrideMusic,
                music.playOnce, music.crossFadeDuration);
            return 0;
        }

        public static int CancelMusic(uint client)
        {
            pClient.Send_FLPACKET_SERVER_CANCEL_MUSIC(client);
            return 0;
        }

        public static int PlaySoundEffect(uint client, uint sound)
        {
            pClient.Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(client, sound);
            return 0;
        }
    }
}

public static partial class Globals
{
    public static void UpdateTimers(float delta)
    {
        StdList<Timer>.Iterator[] fired = new StdList<Timer>.Iterator[MAX_FIRED_TIMERS];
        uint count = 0;

        for (StdList<Timer>.Iterator it = timers.begin(); it != timers.end(); ++it)
        {
            it.Value.time -= delta;
            if (count < MAX_FIRED_TIMERS && it.Value.time < 0.0f)
            {
                fired[count++] = it;
                if (count == MAX_FIRED_TIMERS)
                {
                    string text = Text.Fit(CFormat.Sprintf("%x timers are trying to fire on the same frame.  Only 64 will fire now.  The next ones will " +
                        "fire on the next frame.", (uint)timers.size()), 256 - 1);
                    SERVER_WARNING("Server/pubMisc.cpp", 69, "%s", text);
                }
            }
        }

        for (uint i = 0; i < count; i++)
        {
            Pub.Controller._SendMessage(fired[i].Value.controller, (int)ControllerMessage.CONTROLLER_MSG_TIMER_EXPIRED, fired[i].Value.expired);
            timers.erase(fired[i]);
        }
    }
}

internal static partial class pubMisc_cpp
{
    public partial class Timer : IClone<Timer>
    {
        public uint controller;
        public Pub.Controller.TimerExpired expired = new();
        public float time;

        public Timer Clone()
        {
            Timer copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Timer other)
        {
            controller = other.controller;
            expired.CopyFrom(other.expired);
            time = other.time;
        }
    }

    internal static StdList<Timer> timers = new(() => new Timer());
    internal const uint MAX_FIRED_TIMERS = 128;
}
