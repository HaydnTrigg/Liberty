
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.ObjectProp_cpp;

public partial class PropDesc
{
    public PropDesc()
    {
        category = -1;
        csys.set_identity();
    }
}

public partial class PropObject
{
    public PropObject(RoomObject? room, PropDesc desc) : base(room)
    {
        animations.init();
        init(desc);
    }

    protected override void Destruct()
    {
        if (!connected && instance != -1)
        {
            foreach (int part in parts)
            {
                EngineHost.Engine.DestroyInstance(part);
            }
            EngineHost.Engine.DestroyInstance(instance);
        }
        animations.release();
        hardpoints?.Delete();
        hardpoints = null;

        lights.Delete();
        animations.Delete();
        base.Destruct();
    }

    public void load_model(Archetype.Root? arch, string? name)
    {
        if (arch == null)
        {
            GameLog.Error($"Lancer/gf/ObjectProp.cpp(86) : *** ERROR: No valid archetype for prop {name}\n");
            return;
        }

        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)arch.cliObj;
        int index = -1;
        envmap = root.envmapMaterial.value.Length != 0;
        instance = LoadModelInstance(arch.archName, animations, root.materialLibs, materials, ref index);
        apply_lods(root, index);
    }

    public void load_petal(PetalInterfaceDatabase.petal_record? record, string? name)
    {
        if (record == null)
        {
            GameLog.Error($"Lancer/gf/ObjectProp.cpp(101) : *** ERROR: No valid PetalDB archetype for prop {name}\n");
            return;
        }

        List<Archetype_Client.MaterialLibRef> libs = [];
        foreach (UniqueCacheString file in record.hardpoints)
        {
            libs.Add(new Archetype_Client.MaterialLibRef(file, -1));
        }
        instance = LoadModelInstance(record.name, animations, libs, materials);
    }

    public uint get_archetype_id(string? name)
    {
        if (!name!.StartsWith('$'))
        {
            return CreateID(name);
        }

        Universe.IBase? @base = Universe.get_base(room.@base);
        if (string.Equals(name, ShipSml01, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_sml_01();
        }
        if (string.Equals(name, ShipSml02, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_sml_02();
        }
        if (string.Equals(name, ShipSml03, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_sml_03();
        }
        if (string.Equals(name, ShipMdm01, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_mdm_01();
        }
        if (string.Equals(name, ShipMdm02, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_mdm_02();
        }
        if (string.Equals(name, ShipMdm03, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_mdm_03();
        }
        if (string.Equals(name, ShipLrg01, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_lrg_01();
        }
        if (string.Equals(name, ShipLrg02, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_lrg_02();
        }
        if (string.Equals(name, ShipLrg03, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_ship_lrg_03();
        }
        if (string.Equals(name, TerrainTiny, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_tiny();
        }
        if (string.Equals(name, TerrainSml, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_sml();
        }
        if (string.Equals(name, TerrainMdm, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_mdm();
        }
        if (string.Equals(name, TerrainLrg, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_lrg();
        }
        if (string.Equals(name, TerrainDyna01, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_dyna_01();
        }
        if (string.Equals(name, TerrainDyna02, StringComparison.OrdinalIgnoreCase))
        {
            return @base.get_terrain_dyna_02();
        }

        GameLog.Error($"Lancer/gf/ObjectProp.cpp(183) : *** ERROR: Invalid indirection template name {name} in prop\n");
        return 0;
    }

    public void init(PropDesc desc)
    {
        name = desc.name;
        category = desc.category;
        string archetype = desc.archetype;
        switch (desc.category)
        {
            case PROP_ROOM:
            case PROP_EQUIPMENT_CART:
            case PROP_PROP:
                load_petal(PetalDB_get().find_record(desc.category, get_archetype_id(archetype)), archetype);
                break;
            case PROP_SHIP:
                load_model(Archetype.GetShip(get_archetype_id(archetype)), archetype);
                break;
            case PROP_SOLAR:
                load_model(Archetype.GetSolar(get_archetype_id(archetype)), archetype);
                break;
            case PROP_ASTEROID:
                load_model(Archetype.GetAsteroid(get_archetype_id(archetype)), archetype);
                break;
            case PROP_EQUIPMENT:
                load_model(Archetype.GetEquipment(get_archetype_id(archetype)), archetype);
                break;
        }

        if (desc.category == PROP_SHIP && desc.loadout.Length != 0 && RtcSlider.is_enabled("ship_loadouts"))
        {
            load_loadout(desc.loadout);
        }

        if (instance != -1)
        {
            EngineHost.Engine.SetTransform(instance, desc.csys.get_transform());
            EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }

    public void load_loadout(string? name)
    {
        Loadout.Map? loadout = Loadout.Get(CreateID(name));
        if (loadout == null)
        {
            GameLog.Error($"Lancer/gf/ObjectProp.cpp(232) : *** ERROR: Failed to find loadout {name}\n");
            return;
        }

        hardpoints = new HardpointSummary();
        hardpoints.analyze_instance(instance);
        foreach (EquipDesc item in loadout.equipment.equip)
        {
            load_equipment(item, hardpoints);
        }
    }

    public void load_equipment(EquipDesc item, HardpointSummary? hardpoints)
    {
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)equipment.cliObj;
        if (equipment.get_class_type() == Archetype.AClassType.LIGHT)
        {
            if (((Archetype.Light)equipment).alwaysOn)
            {
                int hardpoint = hardpoints.find_name(item.get_hardpoint());
                if (hardpoint != -1)
                {
                    lights.add((Archetype_Client.CliEQLight?)root, hardpoint);
                }
            }
        }
        else if (equipment.is_attached())
        {
            int part = LoadModelInstance(equipment.archName, null, root.materialLibs, materials);
            parts.Add(part);
            int arch = EngineHost.Engine.GetInstanceArchetype(part);
            root.ApplyLodsTo(arch, null);
            EngineHost.Engine.ReleaseArchetype(arch);

            string? parent_hp = item.get_hardpoint();
            string? child_hp = ((Archetype.AttachedEquipment)equipment).hpChild;
            if (parent_hp != null && child_hp != null)
            {
                int parent = hardpoints.find_name_instance(parent_hp);
                if (parent != -1)
                {
                    EngineHost.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.Of(parent_hp), part, global::Liberty.Engine.Scene.PartName.Of(child_hp));
                }
            }
        }
    }

    public override void update(double dt)
    {
        if (running_lights)
        {
            lights.update(hardpoints, (float)dt);
        }
        EngineHost.Anim.UpdateInstance(instance, (float)dt);
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.UpdateComponents, (float)dt);
    }

    public override void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!IsCategoryDrawn(category) || connected)
        {
            return;
        }

        if (category == PROP_EQUIPMENT_CART)
        {
            room.draw_shadow(get_instance(), 0.0f, false);
        }
        room.draw_object(this);
    }

    public override void draw_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!IsCategoryDrawn(category))
        {
            return;
        }

        if (!connected && running_lights)
        {
            lights.draw(camera);
        }
    }
}

internal static partial class ObjectProp_cpp
{
    internal static bool IsCategoryDrawn(int category)
    {
        switch (category)
        {
            case PROP_ROOM:
                return GetConfigOption(CONFIG_BACKGROUND) >= 1;
            case PROP_SHIP:
                return ConfigOptionOn(CONFIG_OBJECTS) && ConfigOptionOn(CONFIG_SHIPS);
            default:
                return ConfigOptionOn(CONFIG_OBJECTS);
        }
    }
}
