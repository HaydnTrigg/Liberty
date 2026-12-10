
namespace Liberty.Game.Content;
using static Liberty.Game.Content.NpcShipArch_cpp;

public partial class SpaceNpc
{
    public SpaceNpc()
    {
        affiliation = unchecked((uint)-1);
        individual_name = 0;
        voice = 0;
    }
}

public partial struct NpcNameInfo
{
    public NpcNameInfo()
    {
        rank = 0;
        first_name = 0;
        last_name = 0;
        kind = 1;
        number = 0;
        unknown14 = false;
        level = 0;
        ship_arch = 0;
    }

    public NpcNameInfo(uint rank, int kind, uint number, uint first_name, uint last_name)
    {
        this.rank = rank;
        this.first_name = first_name;
        this.last_name = last_name;
        this.kind = kind;
        this.number = number;
    }
}

public partial class NpcRep
{
    public NpcRep(NpcRepInfo info) : base(info)
    {
        Pub.Reputation.Alloc(ref rep, info.name, info.call_sign);
        Pub.Reputation.SetAffiliation(rep, info.affiliation);
        count++;
    }

    protected override void Destruct()
    {
        int letter = 0;
        int number = 0;
        int ship_name = 0;
        int first = 0;
        int last = 0;
        int wing_number = 0;
        {
            FmtStr name = new();
            FmtStr call_sign = new();
            Pub.Reputation.GetName(rep, name, call_sign);
            GetCallSign(name, call_sign, ref letter, ref number);
            GetLargeShipName(name, call_sign, ref ship_name);
            GetFirstName(name, call_sign, ref first);
            GetLastName(name, call_sign, ref last);
            GetWingNumber(name, call_sign, ref wing_number);
        }

        FactionNames? names = FindFactionNames(get_affiliation());
        if (letter != 1 || number != 1)
        {
            names.release_name(letter, number, false);
        }
        if (ship_name != 1)
        {
            names.release_large_ship_name((uint)ship_name, false);
        }
        if (first != 1)
        {
            names.release_formation(first, last, false);
        }

        if (rep != -1)
        {
            Pub.Reputation.Free(rep);
        }
        count--;
        base.Destruct();
    }

    public bool get_first_name(ref int first)
    {
        FmtStr name = new();
        FmtStr call_sign = new();
        Pub.Reputation.GetName(rep, name, call_sign);
        return GetFirstName(name, call_sign, ref first);
    }

    public bool get_last_name(ref int last)
    {
        FmtStr name = new();
        FmtStr call_sign = new();
        Pub.Reputation.GetName(rep, name, call_sign);
        return GetLastName(name, call_sign, ref last);
    }

    public bool get_wing_number(ref int value)
    {
        FmtStr name = new();
        FmtStr call_sign = new();
        Pub.Reputation.GetName(rep, name, call_sign);
        return GetWingNumber(name, call_sign, ref value);
    }
}

public partial class NpcShipArch
{
    public int get_level()
    {
        return level;
    }
}

public partial class NpcCharacter
{
    public NpcCharacter()
    {
        voice = 0;
        individual_name = 0;
        affiliation = unchecked((uint)-1);
    }

    public bool read_value(INI_Reader ini, ref ID_String nickname)
    {
        if (ini.is_value("base_appr"))
        {
            int id = 0;
            if (Pub.GetCostumeID(ref id, ini.get_value_string()) == 0)
            {
                Pub.GF.GetCostumeByID(id, ref costume);
            }
        }
        else if (ini.is_value("head"))
        {
            costume.head = (uint)Pub.GF.GetBodyPart(ini.get_value_string(), 1);
        }
        else if (ini.is_value("body"))
        {
            costume.body = (uint)Pub.GF.GetBodyPart(ini.get_value_string(), 0);
        }
        else if (ini.is_value("lefthand"))
        {
            costume.leftHand = (uint)Pub.GF.GetBodyPart(ini.get_value_string(), 2);
        }
        else if (ini.is_value("righthand"))
        {
            costume.rightHand = (uint)Pub.GF.GetBodyPart(ini.get_value_string(), 3);
        }
        else if (ini.is_value("accessory"))
        {
            if (costume.accessories < 8)
            {
                costume.accessory[costume.accessories] = (uint)Pub.GF.GetAccessory(ini.get_value_string());
                costume.accessories++;
            }
        }
        else if (ini.is_value("nickname"))
        {
            nickname = ini.get_value_string();
            this.nickname = nickname;
        }
        else if (ini.is_value("voice"))
        {
            Pub.GetVoiceID(ref voice, ini.get_value_string());
        }
        else if (ini.is_value("individual_name"))
        {
            individual_name = ini.get_value_int(0);
        }
        else if (ini.is_value("affiliation"))
        {
            Pub.Reputation.GetReputationGroup(ref affiliation, ini.get_value_string());
        }
        else
        {
            return false;
        }
        return true;
    }

    public bool is_valid()
    {
        return costume.body != 0 && voice != 0 && individual_name != 0;
    }
}

public static partial class Globals
{

    public static bool ReadSpaceCostume(ref Costume costume, INI_Reader ini)
    {
        costume.head = (uint)Pub.GF.GetBodyPart(ini.get_value_string(0), 1);
        costume.body = (uint)Pub.GF.GetBodyPart(ini.get_value_string(1), 0);
        for (uint i = 2; !ini.is_value_empty(i) && costume.accessories < 8; i++)
        {
            costume.accessory[costume.accessories] = (uint)Pub.GF.GetAccessory(ini.get_value_string(i));
            costume.accessories++;
        }
        return costume.head != 0 && costume.body != 0;
    }

    public static bool ReadSpaceNpc(ref ID_String nickname, SpaceNpc npc, INI_Reader ini)
    {
        npc.voice = 0;
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
                npc.nickname = nickname;
            }
            else if (ini.is_value("space_costume"))
            {
                ReadSpaceCostume(ref npc.costume, ini);
            }
            else if (ini.is_value("voice"))
            {
                Pub.GetVoiceID(ref npc.voice, ini.get_value_string());
            }
            else if (ini.is_value("npc_ship_arch"))
            {
                npc.npc_ship_arch.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("affiliation"))
            {
                Pub.Reputation.GetReputationGroup(ref npc.affiliation, ini.get_value_string());
            }
            else if (ini.is_value("individual_name"))
            {
                npc.individual_name = ini.get_value_int(0);
            }
        }
        return !nickname.IsEmpty();
    }

    public static bool CreateNpcRep(NpcRepInfo info, ref RepInstance? rep)
    {
        rep = new NpcRep(info);
        return rep != null;
    }

    public static bool CreateNpcRep(SpaceNpc npc, ref RepInstance? rep)
    {
        NpcRepInfo info = new();
        info.call_sign.begin_mad_lib((uint)npc.individual_name);
        info.call_sign.end_mad_lib();
        info.affiliation = npc.affiliation;

        rep = new NpcRep(info);
        return rep != null;
    }

    public static bool PickNpcGender(uint faction, NpcRepInfo info)
    {
        FactionProps? props = FindFactionProps(faction);
        return props != null && props.pick_gender(ref info.gender);
    }

    public static bool CreateNpcName(uint faction, in NpcNameInfo name, NpcRepInfo info, bool personal)
    {
        info.affiliation = faction;
        FactionNames? names = FindFactionNames(faction);

        if (name.rank == 0)
        {
            if (personal)
            {
                info.name.begin_mad_lib((uint)NameMadLib.NAME_PERSONAL);
                info.name.append_string(names.get_short_name());
                AppendFormation(info.name, names, in name);
                info.name.end_mad_lib();
            }

            if (name.level != 0)
            {
                info.call_sign.begin_mad_lib((uint)NameMadLib.CALLSIGN_RANKED);
                info.call_sign.append_string(names.get_rank_desig(name.level));
            }
            else
            {
                info.call_sign.begin_mad_lib((uint)NameMadLib.CALLSIGN_PLAIN);
            }

            uint first = 0;
            uint last = 0;
            names.pick_name(ref first, ref last, info.gender, true);
            info.call_sign.append_string(first);
            info.call_sign.append_string(last);
            info.call_sign.end_mad_lib();
            return true;
        }

        uint type = 0;
        Pub.GetType(name.ship_arch, ref type);
        bool fighter = (type & (OBJ_FIGHTER | OBJ_FREIGHTER)) != 0;

        if (name.kind == 1)
        {
            info.name.begin_mad_lib((uint)(fighter ? NameMadLib.NAME_FIGHTER : NameMadLib.NAME_LARGE_SHIP));
        }
        else if (fighter)
        {
            info.name.begin_mad_lib((uint)(name.number == 0 ? NameMadLib.NAME_FIGHTER_WING : NameMadLib.NAME_FIGHTER_NUMBERED));
        }
        else
        {
            info.name.begin_mad_lib((uint)NameMadLib.NAME_LARGE_SHIP_WING);
        }
        info.name.append_string(names.get_short_name());
        info.name.append_string(names.get_text((int)name.rank));
        AppendFormation(info.name, names, in name);
        info.name.end_mad_lib();

        FmtStr call_sign = info.call_sign;
        if (fighter)
        {
            if (name.kind == 1)
            {
                call_sign.begin_mad_lib((uint)NameMadLib.CALLSIGN_FIGHTER);
            }
            else
            {
                call_sign.begin_mad_lib((uint)(name.number == 0 ? NameMadLib.CALLSIGN_FIGHTER_WING : NameMadLib.CALLSIGN_FIGHTER_NUMBERED));
            }

            uint first = 0;
            uint last = 0;
            if (call_sign.strid != (uint)NameMadLib.CALLSIGN_FIGHTER_NUMBERED)
            {
                call_sign.append_string(names.get_rank_desig(name.level));
                names.pick_name(ref first, ref last, info.gender, true);
                call_sign.append_string(first);
                call_sign.append_string(last);
            }
            else
            {
                call_sign.append_string((uint)NameMadLib.NUMBER_TEXT);
                call_sign.append_int(name.number);
                call_sign.append_string(names.get_rank_desig(name.level));
                names.pick_name(ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>(), ref last, info.gender, true);
                call_sign.append_string(last);
            }
            call_sign.end_mad_lib();
            return true;
        }

        call_sign.begin_mad_lib((uint)(name.kind == 1 ? NameMadLib.CALLSIGN_LARGE_SHIP : NameMadLib.CALLSIGN_LARGE_SHIP_WING));
        uint strid = 0;
        Pub.GetShipArchSTRID(name.ship_arch, ref strid);
        call_sign.append_string(strid);
        call_sign.append_string(names.get_large_ship_desig());
        uint ship_name = 0;
        names.pick_large_ship_name(ref ship_name, true);
        call_sign.append_string(ship_name);
        call_sign.end_mad_lib();
        return true;
    }

    public static bool GetCallSign(FmtStr name, FmtStr call_sign, ref int letter, ref int number)
    {
        number = 1;
        letter = 1;

        switch (call_sign.strid)
        {
            case (uint)NameMadLib.CALLSIGN_FIGHTER:
            case (uint)NameMadLib.CALLSIGN_FIGHTER_WING:
            case (uint)NameMadLib.CALLSIGN_RANKED:
                letter = ValueOf(call_sign.vals.next);
                number = ValueOf(call_sign.vals.next.next);
                return true;

            case (uint)NameMadLib.CALLSIGN_PLAIN:
                letter = ValueOf(call_sign.vals);
                number = ValueOf(call_sign.vals.next);
                return true;

            case (uint)NameMadLib.CALLSIGN_FIGHTER_NUMBERED:
                number = ValueOf(call_sign.vals.next.next.next);
                return true;
        }
        return false;
    }

    public static bool GetLargeShipName(FmtStr name, FmtStr call_sign, ref int ship_name)
    {
        ship_name = 1;

        switch (call_sign.strid)
        {
            case (uint)NameMadLib.CALLSIGN_LARGE_SHIP:
            case (uint)NameMadLib.CALLSIGN_LARGE_SHIP_WING:
                ship_name = ValueOf(call_sign.vals.next.next);
                return true;
        }
        return false;
    }

    public static bool GetFirstName(FmtStr name, FmtStr call_sign, ref int first)
    {
        first = 1;

        switch (name.strid)
        {
            case (uint)NameMadLib.NAME_FIGHTER:
            case (uint)NameMadLib.NAME_LARGE_SHIP:
            case (uint)NameMadLib.NAME_LARGE_SHIP_WING:
            case (uint)NameMadLib.NAME_FIGHTER_NUMBERED:
            case (uint)NameMadLib.NAME_FIGHTER_WING:
                first = ValueOf(name.vals.next.next);
                return true;

            case (uint)NameMadLib.NAME_PERSONAL:
                first = ValueOf(name.vals.next);
                return true;
        }
        return false;
    }

    public static bool GetLastName(FmtStr name, FmtStr call_sign, ref int last)
    {
        last = -1;

        switch (name.strid)
        {
            case (uint)NameMadLib.NAME_FIGHTER:
            case (uint)NameMadLib.NAME_LARGE_SHIP:
            case (uint)NameMadLib.NAME_LARGE_SHIP_WING:
            case (uint)NameMadLib.NAME_FIGHTER_NUMBERED:
            case (uint)NameMadLib.NAME_FIGHTER_WING:
                last = ValueOf(name.vals.next.next.next);
                return true;

            case (uint)NameMadLib.NAME_PERSONAL:
                last = ValueOf(name.vals.next.next);
                return true;
        }
        return false;
    }

    public static bool GetWingNumber(FmtStr name, FmtStr call_sign, ref int value)
    {
        value = RandomIndex(5) + 1;
        return false;
    }

    public static NpcShipArch? FindNpcShipArch(uint nickname, StdMap<uint, NpcShipArch> archs)
    {
        StdMap<uint, NpcShipArch>.Iterator it = archs.find(nickname);
        if (it != archs.end())
        {
            return it.Value.second;
        }
        return null;
    }

    public static NpcShipArch? FindNpcShipArchByShip(uint ship_arch, StdMap<uint, NpcShipArch> archs)
    {
        for (StdMap<uint, NpcShipArch>.Iterator it = archs.begin(); it != archs.end(); ++it)
        {
            if (it.Value.second.ship_arch == ship_arch)
            {
                return it.Value.second;
            }
        }
        return null;
    }

    public static void LoadNpcShipArchs(INI_Reader ini, StdMap<uint, NpcShipArch> archs)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("NPCShipArch"))
            {
                continue;
            }

            NpcShipArch arch = new();
            ID_String nickname = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    nickname = new ID_String(ini.get_value_string(0));
                    arch.nickname = nickname;
                }
                else if (ini.is_value("ship_archetype"))
                {
                    Pub.GetShipID(ref arch.ship_arch, ini.get_value_string(0));
                }
                else if (ini.is_value("pilot"))
                {
                    arch.pilot = new ID_String(ini.get_value_string(0));
                }
                else if (ini.is_value("loadout"))
                {
                    Pub.GetLoadoutID(ref arch.loadout, ini.get_value_string(0));
                }
                else if (ini.is_value("state_graph"))
                {
                    arch.state_graph = Pub.StateGraph.get_state_graph(ini.get_value_string(0),
                        (Pub.StateGraph.Type)0);
                }
                else if (ini.is_value("npc_class"))
                {
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        arch.npc_class.insert(CreateID(ini.get_value_string(i)));
                    }
                }
                else if (ini.is_value("level"))
                {
                    string level = ini.get_value_string(0);
                    int index = 0;
                    while (CRuntime.CharAt(level, index) != 0 && (CRuntime.CharAt(level, index) < '0' || CRuntime.CharAt(level, index) > '9'))
                    {
                        index++;
                    }
                    arch.level = CRuntime.atoi(level.Substring(index));
                }
            }
            archs.insert(new StdPair<uint, NpcShipArch>(nickname.get_id(), arch));
        }
    }

    public static void ClearNpcShipArchs()
    {
        g_npc_ship_archs.clear();
    }

    public static bool ReadNpcCharacter(ref ID_String nickname, NpcCharacter npc, INI_Reader ini)
    {
        while (ini.read_value())
        {
            npc.read_value(ini, ref nickname);
        }
        return !nickname.IsEmpty() && npc.is_valid();
    }
}

internal static partial class NpcShipArch_cpp
{
    public enum NameMadLib : uint
    {
        NAME_FIGHTER = 0x3F17,
        CALLSIGN_FIGHTER = 0x3F18,
        NAME_LARGE_SHIP = 0x3F19,
        CALLSIGN_LARGE_SHIP = 0x3F1A,
        NAME_LARGE_SHIP_WING = 0x3F1B,
        CALLSIGN_LARGE_SHIP_WING = 0x3F1C,
        NAME_FIGHTER_NUMBERED = 0x3F1D,
        CALLSIGN_FIGHTER_NUMBERED = 0x3F1E,
        NUMBER_TEXT = 0x3F1F,
        NAME_FIGHTER_WING = 0x3F20,
        CALLSIGN_FIGHTER_WING = 0x3F21,
        CALLSIGN_RANKED = 0x3F22,
        CALLSIGN_PLAIN = 0x3F23,
        NAME_PERSONAL = 0x3F24,
    }

    internal static int ValueOf(FmtStr.Val? val)
    {
        return unchecked((int)(uint)val.value);
    }

    internal static void AppendFormation(FmtStr name, FactionNames? names, in NpcNameInfo info)
    {
        uint designation = info.first_name;
        int number = (int)info.last_name;
        if (designation != 0)
        {
            names.use_formation(designation, number);
        }
        else
        {
            names.pick_formation(ref designation, ref number, true);
        }
        name.append_string(designation);
        name.append_int((uint)number);
    }
}
