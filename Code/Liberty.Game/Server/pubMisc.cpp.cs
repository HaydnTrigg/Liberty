
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubMisc_cpp;

public static partial class Pub
{
    public static void TranslateGoodToMsgIdPrefix(uint good, ref string prefix)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        if (info == null)
        {
            return;
        }
        prefix = Text.Fit(((CommReferrable)info).GetMsgIdPrefix(), 64 - 1);
    }

    public static void TranslateShipToMsgIdPrefix(uint arch_id, ref string prefix)
    {
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return;
        }
        prefix = Text.Fit(((CommReferrable)ship).GetMsgIdPrefix(), 64 - 1);
    }

    public static void TranslateSystemToMsgIdPrefix(uint system, ref string prefix)
    {
        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return;
        }
        prefix = Text.Fit(info.GetMsgIdPrefix(), 64 - 1);
    }

    public static bool SinglePlayer()
    {
        return global::Liberty.Game.Common.Globals.SinglePlayer();
    }

    public static void GetShipArchSTRID(uint arch_id, ref uint name)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return;
        }

        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return;
        }
        name = ship.idsName;
    }

    public static void FindHardpoint(string? name, uint arch_id, ref Vector position, ref Matrix3 orientation)
    {
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return;
        }

        int archetype = 0;
        if (!Archetype.Load(ship.archName, ref archetype,
            ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>()))
        {
            return;
        }

        HardpointPositionA(archetype, name, ref position, ref orientation);
        DALib.Engine.ReleaseArchetype(archetype);
    }

    public static void GetShipID(ref uint arch_id, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        arch_id = Archetype.GetShipID(new ID_String(nickname));
    }

    public static void GetType(uint arch_id, ref uint type)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return;
        }
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return;
        }
        type = ship.type;
    }

    public static void GetMaxHitPoints(uint arch_id, ref int hit_pts)
    {
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return;
        }
        Archetype.Solar? solar = Archetype.GetSolar(arch_id);
        if (solar == null)
        {
            return;
        }
        hit_pts = FloatToInt(solar.hitPoints);
    }

    public static void GetGoodProperties(uint good, ref float volume)
    {
        if ((good & 0x3FFFFFFF) == 0)
        {
            return;
        }

        Archetype.Equipment? equipment = Archetype.GetEquipment(Good2Arch(good));
        if (equipment == null)
        {
            return;
        }
        volume = equipment.volume;
    }

    public static void IsCommodity(uint good, ref bool commodity)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        if (info == null)
        {
            return;
        }
        commodity = info.type == 0;
    }

    public static void GetCargoHoldSize(uint arch_id, ref uint volume)
    {
        volume = 0;
        if ((arch_id & 0x3FFFFFFF) == 0)
        {
            return;
        }
        Archetype.Ship? ship = Archetype.GetShip(arch_id);
        if (ship == null)
        {
            return;
        }
        volume = (uint)FloatToInt(ship.holdSize);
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

    public static void GetLoadout(EquipDescVector equipment, uint loadout)
    {
        if (loadout == 0)
        {
            return;
        }
        Loadout.Map? map = Loadout.Get(loadout);
        if (map == null)
        {
            return;
        }
        equipment.CopyFrom(map.equipment);
    }

    public static void GetEquipmentID(ref uint arch_id, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        arch_id = Archetype.GetEquipmentID(new ID_String(nickname));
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

    public static void TranslateArchToGood(uint arch_id, ref uint good)
    {
        if (arch_id == 0)
        {
            return;
        }
        good = Arch2Good(arch_id);
    }

    public static void GetVoiceID(ref uint voice, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        voice = CreateID(nickname);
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

    public static void GetRwTime(ref double seconds)
    {
        seconds = Globals.GetGameTime();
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

    public static void BuildSystemReader(INI_Reader ini, uint system)
    {
        ini.close();

        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return;
        }

        string path = "";
        Universe.get_filename(ref path, info.get_file());
        if (!ini.open(path, false))
        {
            SERVER_ERROR("Server/pubMisc.cpp", 505, "missing System file '%s'", path);
            return;
        }
    }

    public static void GetBaseNickname(ref string nickname, uint size, uint @base)
    {
        Universe.IBase? info = Universe.get_base(@base);
        if (info == null)
        {
            return;
        }
        string? text = info.get_nickname();
        uint needed = (uint)text.Length + 1;
        if (size < needed)
        {
            return;
        }
        nickname = text;
    }

    public static void GetBases(uint system, global::System.Span<uint> bases, uint max_bases, ref uint count)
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

    public static void SetTimer(uint controller, Pub.Controller.TimerExpired expired, float seconds)
    {
        if (seconds < 0.0f)
        {
            return;
        }

        Timer timer = new();
        timer.controller = controller;
        timer.expired.CopyFrom(expired);
        timer.time = seconds;
        timers.push_back(timer);
    }

    public static uint GetNicknameId(string? nickname)
    {
        return CreateID(nickname);
    }

    public static void Save(uint client, uint slot)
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
    }

    public static void GetNavMapScale(uint system, ref float scale)
    {
        scale = 0.0f;
        Universe.ISystem? info = Universe.get_system(system);
        if (info == null)
        {
            return;
        }
        scale = info.get_nav_map_scale();
    }
}

public static partial class Pub
{
    public static partial class Audio
    {
        public static void SetMusic(uint client, in Pub.Audio.Tryptich music)
        {
            pClient.Send_FLPACKET_SERVER_SET_MUSIC(client, music.spaceMusic, music.dangerMusic, music.battleMusic, music.overrideMusic,
                music.playOnce, music.crossFadeDuration);
        }

        public static void CancelMusic(uint client)
        {
            pClient.Send_FLPACKET_SERVER_CANCEL_MUSIC(client);
        }

        public static void PlaySoundEffect(uint client, uint sound)
        {
            pClient.Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(client, sound);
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
