
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VignetteParams_cpp;

public partial class SystemZoneReader
{
    public override void zone(uint id, INI_Reader ini)
    {
        SystemZone info = new(id, system);
        SystemPathLabel point = new();

        if (info.read(ini, point, full))
        {
            zones!.push_back(info);
            if (points != null && point.zone != 0)
            {
                points.push_back(point);
            }
        }
    }
}

public partial class SystemZone
{
    public bool read(INI_Reader ini, SystemPathLabel point, bool full)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
                if (ini.get_value_string()!.IndexOf("Tradelane", global::System.StringComparison.Ordinal) != -1)
                {
                    ZoneShape shape = default;
                    Pub.Zone.GetShape(zone, ref shape);
                    if (shape == ZS_BOX)
                    {
                        Vector size = default;
                        Pub.Zone.GetSize(zone, ref size);
                        if (size.X * 10.0f < size.Z && size.Y * 10.0f < size.Z)
                        {
                            trade_lane = true;
                        }
                    }
                }
                else if (ini.get_value_string()!.IndexOf("vignette", global::System.StringComparison.Ordinal) != -1)
                {
                    lawful_missions = true;
                }
            }
            else if (ini.is_value("path_label"))
            {
                point.zone = zone;
                point.label.id = CreateID(ini.get_value_string(0));
                point.indices.insert((uint)ini.get_value_int(1));
                for (uint i = 2; !ini.is_value_empty(i); i++)
                {
                    point.indices.insert((uint)ini.get_value_int(i));
                }
            }
            else if (ini.is_value("usage"))
            {
                for (uint i = 0; !ini.is_value_empty(i); i++)
                {
                    string? usage = ini.get_value_string(i);
                    if (CRuntime.StrICmp(usage, "trade") == 0)
                    {
                        point.usage |= 0x10;
                    }
                    else if (CRuntime.StrICmp(usage, "patrol") == 0)
                    {
                        point.usage |= 1;
                    }
                }
            }
            else if (ini.is_value("mission_eligible"))
            {
                point.mission_eligible = ini.get_value_bool(0);
            }
            else if (ini.is_value("faction"))
            {
            }
            else if (ini.is_value("density"))
            {
                population.density = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("repop_time"))
            {
                population.repop_time = ini.get_value_float(0);
                if (population.repop_time <= 0.0f)
                {
                    population.repop_time = 1.0f;
                }
            }
            else if (ini.is_value("mission_type"))
            {
                lawful_missions = false;
                for (uint i = 0; !ini.is_value_empty(i); i++)
                {
                    string? type = ini.get_value_string(i);
                    if (CRuntime.StrICmp(type, "unlawful") == 0)
                    {
                        unlawful_missions = true;
                    }
                    else if (CRuntime.StrICmp(type, "lawful") == 0)
                    {
                        lawful_missions = true;
                    }
                }
                if (!unlawful_missions && !lawful_missions)
                {
                    lawful_missions = true;
                }
            }
            else if (ini.is_value("vignette_type"))
            {
                string? type = ini.get_value_string(0);
                if (CRuntime.StrICmp(type, "field") == 0)
                {
                    this.type = 2;
                }
                else if (CRuntime.StrICmp(type, "exclusion") == 0)
                {
                    this.type = 4;
                }
                else
                {
                    this.type = 1;
                }
            }
            else if (full)
            {
                population.read(ini, system, this);
            }
        }

        if (full)
        {
            unpopulated = !population.populated && point.zone == 0;
        }

        return !unpopulated || point.zone != 0 || lawful_missions || unlawful_missions;
    }

    public weighted_vector<uint>? get_population()
    {
        weighted_vector<uint>? table = null;
        Pub.Zone.GetPopulation(zone, ref table);
        return table;
    }

    public float get_attack_weight()
    {
        if (unpopulated)
        {
            return 0.0f;
        }
        return population.tradelane_attack;
    }

    public bool get_ends(ref Vector start, ref Vector end)
    {
        Vector size = default;
        Pub.Zone.GetSize(zone, ref size);

        Matrix3 orientation = default;
        Pub.Zone.GetOrientation(zone, ref orientation);
        Transform transform = new(orientation, Pub.Zone.GetPos(zone));

        start = transform.RotateTranslate(new Vector(0.0f, size.Y * 0.5f, 0.0f));
        end = transform.RotateTranslate(new Vector(0.0f, size.Y * -0.5f, 0.0f));
        return true;
    }

    public void set_path(SystemPatrolPath? path)
    {
        this.path = path;
    }

    public SystemPatrolPath? get_path()
    {
        return path;
    }
}

internal static partial class VignetteParams_cpp
{
}
