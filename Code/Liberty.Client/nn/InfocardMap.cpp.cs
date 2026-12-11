
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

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
        instances = [];
    }

    public void release()
    {
        foreach (ref MaterialLibEntry? lib in CollectionsMarshal.AsSpan(materials))
        {
            MaterialLib_Release(ref lib);
        }
        materials.Clear();

        for (int i = 0; i < count; i++)
        {
            if (instances[i] != -1)
            {
                EngineHost.Engine.DestroyInstance(instances[i]);
                instances[i] = -1;
            }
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
        instances = new int[count];
        Array.Fill(instances, -1);
    }

    public void mount(int hardpoint, Archetype.Equipment? arch)
    {
        if (instances[hardpoint] != -1)
        {
            return;
        }

        uint id = arch!.archID.id;
        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)arch.cliObj;
        GoodInfo? good = GoodList.find_by_archetype(id);
        if (good == null || !good.has_visual_attachment())
        {
            return;
        }

        instances[hardpoint] = LoadModelInstance(good.attachmentArchetype, null, root!.materialLibs,
            materials);
        string? childHp = good.hpChild;
        if (!string.IsNullOrEmpty(childHp))
        {
            EngineHost.Hardpoint.Connect(hardpoints!.get_instance(hardpoint), global::Liberty.Engine.Scene.PartName.Of(hardpoints.get_name(hardpoint)),
                instances[hardpoint], global::Liberty.Engine.Scene.PartName.Of(childHp));
        }
        else
        {
            global::Liberty.Engine.Scene.JointInfo joint = new global::Liberty.Engine.Scene.JointInfo { Type = global::Liberty.Engine.Scene.JointType.Fixed };
            global::Liberty.Engine.Scene.HardpointInfo info = hardpoints!.get_info(hardpoint);
            joint.ChildPoint = info.Point;
            joint.RelativeOrientation = info.Orientation;
            EngineHost.Engine.CreateJoint(hardpoints.get_instance(hardpoint), instances[hardpoint], joint);
        }
    }

    public void unmount(int hardpoint)
    {
        if (instances[hardpoint] != -1)
        {
            EngineHost.Engine.DestroyInstance(instances[hardpoint]);
            instances[hardpoint] = -1;
        }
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
            infocardMap = [];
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

        if (!infocardMap.TryGetValue((uint)ids, out InfocardMapEntry? found))
        {
            return false;
        }

        entry = found;
        return true;
    }

    public static void CensusInfocardMap(CensusWriter census)
    {
        bool made = infocardMap == null;
        InfocardMap_Create();
        census.section("client.infocard_map");
        foreach ((uint ids, InfocardMapEntry entry) in infocardMap!)
        {
            using CensusScope scope = new(census, $"infocard_map {ids}");
            census.integer("infocard", entry.infocard);
            census.integer("flag1", entry.tradesEquipment);
            census.integer("flag2", entry.tradesGoods);
            census.integer("flag3", entry.tradesShips);
        }
        census.integer("infocard_map.count", infocardMap.Count);
        if (made)
        {
            InfocardMap_Destroy();
        }
    }
}

internal static partial class InfocardMap_cpp
{
    internal static SortedDictionary<uint, InfocardMapEntry>? infocardMap = null;

    internal static void LoadInfocardMap(SortedDictionary<uint, InfocardMapEntry> entries)
    {
        string path = "";
        GetFileSysPath(ref path, "interface\\InfocardMap.ini", null);

        INI_Reader ini = new();
        if (!ini.open(path))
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
                entry.tradesEquipment = 1;
                entry.tradesGoods = 1;
                entry.tradesShips = 1;
                if (!ini.is_value_empty(2))
                {
                    entry.tradesEquipment = FloatToInt(ini.get_value_float(2));
                }
                if (!ini.is_value_empty(3))
                {
                    entry.tradesGoods = FloatToInt(ini.get_value_float(3));
                }
                if (!ini.is_value_empty(4))
                {
                    entry.tradesShips = FloatToInt(ini.get_value_float(4));
                }
                entries.TryAdd(ids, entry);
            }
        }
    }
}
