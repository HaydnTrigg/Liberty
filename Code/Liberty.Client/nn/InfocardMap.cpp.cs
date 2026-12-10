
namespace Liberty.Client;
using static Liberty.Client.InfocardMap_cpp;

public partial class ShipEquipmentModels
{
    public ShipEquipmentModels()
    {
        init();
    }

    protected virtual void Destruct()
    {
        release();
        lights.Delete();
    }

    public void Delete() => Destruct();

    public void init()
    {
        hardpoints = null;
        count = 0;
        instances.clear();
        equipment.clear();
    }

    public void release()
    {
        foreach (ref MaterialLibEntry? lib in materials)
        {
            MaterialLib_Release(ref lib);
        }
        materials.clear();

        for (int i = 0; i < count; i++)
        {
            if (instances[i] != -1)
            {
                DALib.Engine.DestroyInstance(instances[i]);
                instances[i] = -1;
            }
            equipment[i] = 0;
        }

        lights.clear();
        if (hardpoints != null)
        {
            hardpoints.Delete();
        }
        init();
    }

    public int get_instance(int hardpoint)
    {
        return instances[hardpoint];
    }

    public void load(int root)
    {
        hardpoints = new HardpointSummary();
        hardpoints.analyze_instance(root);
        count = hardpoints.get_count();
        instances.assign(count, -1);
        equipment.assign(count, 0);
    }

    public bool mount(int hardpoint, Archetype.Equipment? arch)
    {
        if (instances[hardpoint] != -1)
        {
            return false;
        }

        uint id = arch!.archID.id;
        equipment[hardpoint] = id;
        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)arch.cliObj;
        GoodInfo? good = GoodList.find_by_archetype(id);
        if (good == null || !good.has_visual_attachment())
        {
            return false;
        }

        instances[hardpoint] = LoadModelInstance(good.attachmentArchetype, DALib.Data, null, 0, root!.materialLibs,
            materials, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
        string? childHp = good.hpChild;
        if (!string.IsNullOrEmpty(childHp))
        {
            DALib.Hardpoint.Connect(hardpoints!.get_instance(hardpoint), global::Liberty.Engine.Scene.PartName.Of(hardpoints.get_name(hardpoint)),
                instances[hardpoint], global::Liberty.Engine.Scene.PartName.Of(childHp));
        }
        else
        {
            global::Liberty.Engine.Scene.JointInfo joint = new global::Liberty.Engine.Scene.JointInfo { Type = global::Liberty.Engine.Scene.JointType.Fixed };
            global::Liberty.Engine.Scene.HardpointInfo info = hardpoints!.get_info(hardpoint);
            joint.ChildPoint = info.Point;
            joint.RelativeOrientation = info.Orientation;
            DALib.Engine.CreateJoint(hardpoints.get_instance(hardpoint), instances[hardpoint], joint);
        }
        return true;
    }

    public void unmount(int hardpoint)
    {
        if (instances[hardpoint] != -1)
        {
            DALib.Engine.DestroyInstance(instances[hardpoint]);
            instances[hardpoint] = -1;
        }
        equipment[hardpoint] = 0;
    }

    public void attach(EquipDescList? list)
    {
        foreach (EquipDesc desc in list!.equip)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(desc.get_arch_id());
            if (arch == null || desc.is_internal())
            {
                continue;
            }

            int hardpoint = hardpoints!.find_name(desc.get_hardpoint());
            if (hardpoint != -1)
            {
                mount(hardpoint, arch);
            }
        }
    }

    public void attach_lights(EquipDescList? list)
    {
        foreach (EquipDesc desc in list!.equip)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(desc.get_arch_id());
            if (arch == null || desc.is_internal())
            {
                continue;
            }

            int hardpoint = hardpoints!.find_name(desc.get_hardpoint());
            if (hardpoint == -1)
            {
                continue;
            }

            if (arch.get_class_type() == Archetype.AClassType.LIGHT && ((Archetype.Light)arch).alwaysOn)
            {
                lights.add((Archetype_Client.CliEQLight?)arch.cliObj, hardpoint);
            }
        }
    }

    public void draw_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        lights.draw(camera);
    }

    public void update_lights(float dt)
    {
        lights.update(hardpoints, dt);
    }
}

public static partial class Globals
{
    public static void InfocardMap_Create()
    {
        if (infocardMap == null)
        {
            infocardMap = new StdMap<uint, InfocardMapEntry>();
            LoadInfocardMap(infocardMap);
        }
    }

    public static void InfocardMap_Destroy()
    {
        infocardMap = null;
    }

    public static bool InfocardMap_Find(int ids, ref InfocardMapEntry? entry)
    {
        if (infocardMap == null)
        {
            return false;
        }

        var it = infocardMap.find((uint)ids);
        if (it == infocardMap.end())
        {
            return false;
        }

        entry = it.Value.second;
        return true;
    }

    public static void CensusInfocardMap(CensusWriter census)
    {
        bool made = infocardMap == null;
        InfocardMap_Create();
        census.section("client.infocard_map");
        foreach (ref var e in infocardMap!)
        {
            var ids = e.first;
            var entry = e.second;
            using CensusScope scope = new(census, "infocard_map %u", ids);
            census.integer("infocard", entry.infocard);
            census.integer("flag1", entry.flag1);
            census.integer("flag2", entry.flag2);
            census.integer("flag3", entry.flag3);
        }
        census.integer("infocard_map.count", (long)infocardMap.size());
        if (made)
        {
            InfocardMap_Destroy();
        }
    }
}

internal static partial class InfocardMap_cpp
{
    internal static StdMap<uint, InfocardMapEntry>? infocardMap = null;

    internal static void LoadInfocardMap(StdMap<uint, InfocardMapEntry> entries)
    {
        string path = "";
        GetFileSysPath(ref path, "interface\\InfocardMap.ini", null);

        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("InfocardMapTable"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (!ini.is_value("map"))
                {
                    continue;
                }

                uint ids = (uint)FloatToInt(ini.get_value_float(0));
                InfocardMapEntry entry = new();
                entry.infocard = (uint)FloatToInt(ini.get_value_float(1));
                entry.flag1 = 1;
                entry.flag2 = 1;
                entry.flag3 = 1;
                if (!ini.is_value_empty(2))
                {
                    entry.flag1 = FloatToInt(ini.get_value_float(2));
                }
                if (!ini.is_value_empty(3))
                {
                    entry.flag2 = FloatToInt(ini.get_value_float(3));
                }
                if (!ini.is_value_empty(4))
                {
                    entry.flag3 = FloatToInt(ini.get_value_float(4));
                }
                entries.insert(new StdPair<uint, InfocardMapEntry>(ids, entry));
            }
        }
    }
}
