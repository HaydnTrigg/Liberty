
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ShipClasses_cpp;

public static partial class Globals
{
    public static void ClearShipClasses()
    {
        ship_classes.clear();
    }

    public static VectorSet<uint>? FindShipClass(uint ship_class)
    {
        StdMap<uint, VectorSet<uint>>.Iterator it = ship_classes.find(ship_class);
        if (it != ship_classes.end())
        {
            return it.Value.second;
        }
        return null;
    }

    public static bool PickShipClass(ref ID_String ship_class, StdVector<uint> archs)
    {
        for (StdMap<uint, VectorSet<uint>>.Iterator it = ship_classes.begin();
            it != ship_classes.end(); ++it)
        {
            if (global::System.MemoryExtensions.SequenceEqual(it.Value.second.data(), archs.data()))
            {
                ship_class.id = it.Value.first;
                return true;
            }
        }
        return false;
    }

    public static void LoadShipClasses(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("ShipClass"))
            {
                continue;
            }

            VectorSet<uint> members = new();
            ID_String nickname = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    nickname.id = CreateID(ini.get_value_string());
                }
                else if (ini.is_value("member"))
                {
                    uint member = CreateID(ini.get_value_string());
                    VectorSet<uint>? member_class = FindShipClass(member);
                    if (member_class != null)
                    {
                        members.insert(member_class.begin(), member_class.end());
                    }
                    else
                    {
                        members.insert(member);
                    }
                }
            }
            ship_classes.insert(new StdPair<uint, VectorSet<uint>>(nickname.id, members));
        }
    }

    public static void LoadShipProperties(INI_Reader ini)
    {
        if (ship_properties_read)
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Ship"))
            {
                continue;
            }

            VectorSet<uint> classes = new();
            uint archetype = 0;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    Pub.GetShipID(ref archetype, ini.get_value_string());
                }
                else if (ini.is_value("mission_property"))
                {
                    string? property = ini.get_value_string();
                    if (CRuntime.StrICmp(property, "can_use_berths") == 0)
                    {
                        classes.insert(SHIPCLASS_CAN_USE_BERTHS);
                    }
                    else if (CRuntime.StrICmp(property, "can_use_med_moors") == 0)
                    {
                        classes.insert(SHIPCLASS_CAN_USE_MEDIUM_MOORS);
                    }
                    else if (CRuntime.StrICmp(property, "can_use_large_moors") == 0)
                    {
                        classes.insert(SHIPCLASS_CAN_USE_LARGE_MOORS);
                    }
                }
            }
            ship_properties.insert(new StdPair<uint, StdVector<uint>>(archetype, classes.Clone()));
        }

        ship_properties_read = true;
    }

    public static bool GetShipClasses(uint ship_arch, VectorSet<uint> classes)
    {
        StdMap<uint, StdVector<uint>>.Iterator it = ship_properties.find(ship_arch);
        if (it == ship_properties.end())
        {
            return false;
        }
        foreach (uint ship_class in it.Value.second)
        {
            classes.insert(ship_class);
        }
        return true;
    }

    public static StdMap<uint, VectorSet<uint>> CensusShipClasses()
    {
        return ship_classes;
    }

    public static StdMap<uint, StdVector<uint>> CensusShipProperties()
    {
        return ship_properties;
    }
}

internal static partial class ShipClasses_cpp
{
    internal static StdMap<uint, VectorSet<uint>> ship_classes = new(() => new VectorSet<uint>());
    internal static StdMap<uint, StdVector<uint>> ship_properties = new();
    internal static bool ship_properties_read = false;
}
