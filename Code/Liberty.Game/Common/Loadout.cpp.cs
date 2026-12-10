
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Loadout_cpp;

public static partial class Loadout
{
    public static Loadout.Map? Get(uint id)
    {
        StdMap<uint, Loadout.Map>.Iterator it = Loadouts.find(id);
        if (it != Loadouts.end())
        {
            return it.Value.second;
        }
        return null;
    }

    public static uint GetID(string? nickname)
    {
        return CreateID(nickname);
    }

    public static int Load(string? file, bool arg1)
    {
        int count = Loadouts.size();

        using INI_Reader ini = new INI_Reader();
        if (ini.open(file, false))
        {
            while (ini.read_header())
            {
                if (!ini.is_header("Loadout"))
                {
                    continue;
                }

                Map? loadout = null;
                while (ini.read_value())
                {
                    if (loadout == null && (ini.is_value("equip") || ini.is_value("cargo")))
                    {
                        COMMON_WARNING("Common/Loadout.cpp", 84, "%s: [Loadout] %s line before the nickname ignored", file, ini.get_name_ptr());
                    }
                    else if (ini.is_value("nickname"))
                    {
                        if (loadout == null)
                        {
                            uint id = new ID_String(ini.get_value_string()).id;
                            StdPair<StdMap<uint, Loadout.Map>.Iterator, bool> result = Loadouts.try_emplace(id);
                            loadout = result.first.Value.second;
                            loadout.nickname.id = id;
                            if (!result.second)
                            {
                                loadout.equipment.equip.clear();
                                loadout.maker.Reset();
                            }
                        }
                    }
                    else if (ini.is_value("equip"))
                    {
                        loadout.equipment.equip.push_back(new EquipDesc());
                        ReadEquipLine(ini, loadout.equipment.equip.back());
                        loadout.equipment.equip.back().set_id(loadout.maker.CreateEquipID());
                    }
                    else if (ini.is_value("cargo"))
                    {
                        EquipDesc cargo = new EquipDesc();
                        ReadCargoLine(ini, cargo);

                        bool combine = arch_is_combinable(cargo.archID) && cargo.is_internal();
                        if (loadout.equipment.add_equipment_item(cargo, combine) == 0)
                        {
                            loadout.equipment.equip.back().set_id(loadout.maker.CreateEquipID());
                        }
                    }
                }
            }
        }
        else
        {
            COMMON_ERROR("Common/Loadout.cpp", 125, "unable to open Loadout file %s", file);
        }

        return Loadouts.size() - count;
    }

    public static void Free()
    {
        Loadouts.clear();
    }

    public static bool ReadEquipLine(INI_Reader ini, EquipDesc item)
    {
        item.set_equipped(true);
        item.set_count(1);
        item.set_arch_id(ReadArchetype(ini));

        if (!ini.is_value_empty(1))
        {
            item.set_hardpoint(new CacheString(ini.get_value_string(1)));
        }
        else
        {
            item.make_internal();
        }

        if (!ini.is_value_empty(2))
        {
            item.set_status(ini.get_value_float(2));
        }
        return true;
    }

    public static bool ReadCargoLine(INI_Reader ini, EquipDesc item)
    {
        item.set_equipped(false);
        item.set_arch_id(ReadArchetype(ini));

        if (!ini.is_value_empty(1))
        {
            item.set_count(ini.get_value_int(1));
        }

        if (!ini.is_value_empty(2))
        {
            if (CRuntime.atof(ini.get_value_string(2)) != 0.0)
            {
                return true;
            }
            item.set_hardpoint(new CacheString(ini.get_value_string(2)));
        }
        else
        {
            item.make_internal();
        }

        if (!ini.is_value_empty(3))
        {
            item.set_status(ini.get_value_float(3));
        }
        if (!ini.is_value_empty(4))
        {
            item.set_temporary(ini.get_value_bool(4));
        }
        return true;
    }
}

public static partial class Globals
{
    public static StdMap<uint, Loadout.Map> CensusLoadouts()
    {
        return Loadouts;
    }
}

internal static partial class Loadout_cpp
{
    internal static StdMap<uint, Loadout.Map> Loadouts = new(() => new Loadout.Map());

    internal static uint ReadArchetype(INI_Reader ini)
    {
        uint archID = (uint)CRuntime.LegacyAtoi(ini.get_value_string(0));
        if (archID != 0)
        {
            return archID;
        }
        return Archetype.GetEquipmentID(new ID_String(ini.get_value_string(0)));
    }
}
