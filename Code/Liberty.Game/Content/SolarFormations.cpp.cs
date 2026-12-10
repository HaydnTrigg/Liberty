
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SolarFormations_cpp;

public partial class SolarFormation
{
    public void get_optional_kinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in entries)
        {
            if (!entry.required)
            {
                kinds.insert(entry.kind);
            }
        }
    }

    public void get_required_kinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in entries)
        {
            if (entry.required)
            {
                kinds.insert(entry.kind);
            }
        }
    }

    public int get_count()
    {
        return entries.size();
    }

    public SolarFormationEntry? get_entry(uint index)
    {
        return index < (uint)entries.size() ? entries[(int)index] : null;
    }
}

public static partial class Globals
{
    public static StdMap<uint, SolarFormation> GetSolarFormations()
    {
        return solar_formations;
    }

    public static void ReadSolarFormations(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("SolarFormation"))
            {
                continue;
            }

            SolarFormation formation = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    formation.nickname = ini.get_value_string();
                }
                else if (ini.is_value("type"))
                {
                    FindNamedValue(FORMATION_TYPES, 4, ini.get_value_string(), ref formation.type);
                }
                else if (ini.is_value("pos"))
                {
                    bool required = false;
                    if (CRuntime.StrICmp(ini.get_value_string(0), "mandatory") == 0)
                    {
                        required = true;
                    }

                    uint kind = 0;
                    FindNamedValue(g_solar_kinds, 4, ini.get_value_string(1), ref kind);

                    Transform xform = Transform.Identity;
                    float z = ini.get_value_float(4);
                    float y = ini.get_value_float(3);
                    float x = ini.get_value_float(2);
                    xform.Translation = new Vector(x, y, z);
                    if (!ini.is_value_empty(5))
                    {
                        float qz = ini.get_value_float(8);
                        float qy = ini.get_value_float(7);
                        float qx = ini.get_value_float(6);
                        float qw = ini.get_value_float(5);
                        Quaternion rotation = new(qw, qx, qy, qz);
                        rotation.Normalize();
                        xform.Orientation = new Matrix3(rotation);
                    }

                    formation.entries.push_back(new SolarFormationEntry(required, xform, kind));
                }
            }

            solar_formations.insert(new StdPair<uint, SolarFormation>(formation.nickname.get_id(), formation));
        }
    }
}

internal static partial class SolarFormations_cpp
{
    internal static readonly NamedValue[] FORMATION_TYPES =
    [
        new NamedValue { name = "big_solar_formation", value = 0 },
        new NamedValue { name = "battle_background_formation", value = 1 },
        new NamedValue { name = "defensive_outpost_formation", value = 2 },
        new NamedValue { name = "loot_group_formation", value = 3 },
    ];
    internal static StdMap<uint, SolarFormation> solar_formations = new(() => new SolarFormation());
}
