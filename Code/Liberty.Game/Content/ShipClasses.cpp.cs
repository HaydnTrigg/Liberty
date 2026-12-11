
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Linq;

public static partial class Globals
{
    public static void ClearShipClasses()
    {
        ContentModule.Current.ship_classes.Clear();
    }

    public static VectorSet<uint>? FindShipClass(uint ship_class)
    {
        return ContentModule.Current.ship_classes.GetValueOrDefault(ship_class);
    }

    public static void PickShipClass(ref ID_String ship_class, List<uint> archs)
    {
        foreach ((uint id, VectorSet<uint> members) in ContentModule.Current.ship_classes)
        {
            if (members.SequenceEqual(archs))
            {
                ship_class.id = id;
                return;
            }
        }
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
                        members.AddUnique(member_class);
                    }
                    else
                    {
                        members.AddUnique(member);
                    }
                }
            }
            ContentModule.Current.ship_classes.TryAdd(nickname.id, members);
        }
    }

    public static void LoadShipProperties(INI_Reader ini)
    {
        if (ContentModule.Current.ship_properties_read)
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
                    if (string.Equals(property, "can_use_berths", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(SHIPCLASS_CAN_USE_BERTHS);
                    }
                    else if (string.Equals(property, "can_use_med_moors", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(SHIPCLASS_CAN_USE_MEDIUM_MOORS);
                    }
                    else if (string.Equals(property, "can_use_large_moors", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(SHIPCLASS_CAN_USE_LARGE_MOORS);
                    }
                }
            }
            ContentModule.Current.ship_properties.TryAdd(archetype, classes);
        }

        ContentModule.Current.ship_properties_read = true;
    }

    public static bool GetShipClasses(uint ship_arch, VectorSet<uint> classes)
    {
        if (!ContentModule.Current.ship_properties.TryGetValue(ship_arch, out List<uint>? properties))
        {
            return false;
        }
        classes.AddUnique(properties);
        return true;
    }

    public static SortedDictionary<uint, VectorSet<uint>> CensusShipClasses()
    {
        return ContentModule.Current.ship_classes;
    }

    public static SortedDictionary<uint, List<uint>> CensusShipProperties()
    {
        return ContentModule.Current.ship_properties;
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, VectorSet<uint>> ship_classes = new();
    internal readonly SortedDictionary<uint, List<uint>> ship_properties = new();
    internal bool ship_properties_read = false;
}
