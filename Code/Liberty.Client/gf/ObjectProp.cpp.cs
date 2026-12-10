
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
                DALib.Engine.DestroyInstance(part);
            }
            DALib.Engine.DestroyInstance(instance);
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: No valid archetype for prop %s\n", "Lancer/gf/ObjectProp.cpp", 86, name);
            return;
        }

        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)arch.cliObj;
        int index = -1;
        envmap = root.envmapMaterial.value.Length != 0;
        instance = LoadModelInstance(arch.archName, DALib.Data, animations, 0, root.materialLibs, materials, ref index);
        apply_lods(root, index);
    }

    public void load_petal(PetalInterfaceDatabase.petal_record? record, string? name)
    {
        if (record == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: No valid PetalDB archetype for prop %s\n", "Lancer/gf/ObjectProp.cpp", 101, name);
            return;
        }

        StdVector<Archetype_Client.MaterialLibRef> libs = new StdVector<Archetype_Client.MaterialLibRef>();
        foreach (UniqueCacheString file in record.hardpoints)
        {
            libs.push_back(new Archetype_Client.MaterialLibRef(file, -1));
        }
        instance = LoadModelInstance(record.name, DALib.Data, animations, 0, libs, materials, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
    }

    public uint get_archetype_id(string? name)
    {
        if (CRuntime.CharAt(name, 0) != '$')
        {
            return CreateID(name);
        }

        Universe.IBase? @base = Universe.get_base(room.@base);
        if (CRuntime.StrICmp(name, ShipSml01) == 0)
        {
            return @base.get_ship_sml_01();
        }
        if (CRuntime.StrICmp(name, ShipSml02) == 0)
        {
            return @base.get_ship_sml_02();
        }
        if (CRuntime.StrICmp(name, ShipSml03) == 0)
        {
            return @base.get_ship_sml_03();
        }
        if (CRuntime.StrICmp(name, ShipMdm01) == 0)
        {
            return @base.get_ship_mdm_01();
        }
        if (CRuntime.StrICmp(name, ShipMdm02) == 0)
        {
            return @base.get_ship_mdm_02();
        }
        if (CRuntime.StrICmp(name, ShipMdm03) == 0)
        {
            return @base.get_ship_mdm_03();
        }
        if (CRuntime.StrICmp(name, ShipLrg01) == 0)
        {
            return @base.get_ship_lrg_01();
        }
        if (CRuntime.StrICmp(name, ShipLrg02) == 0)
        {
            return @base.get_ship_lrg_02();
        }
        if (CRuntime.StrICmp(name, ShipLrg03) == 0)
        {
            return @base.get_ship_lrg_03();
        }
        if (CRuntime.StrICmp(name, TerrainTiny) == 0)
        {
            return @base.get_terrain_tiny();
        }
        if (CRuntime.StrICmp(name, TerrainSml) == 0)
        {
            return @base.get_terrain_sml();
        }
        if (CRuntime.StrICmp(name, TerrainMdm) == 0)
        {
            return @base.get_terrain_mdm();
        }
        if (CRuntime.StrICmp(name, TerrainLrg) == 0)
        {
            return @base.get_terrain_lrg();
        }
        if (CRuntime.StrICmp(name, TerrainDyna01) == 0)
        {
            return @base.get_terrain_dyna_01();
        }
        if (CRuntime.StrICmp(name, TerrainDyna02) == 0)
        {
            return @base.get_terrain_dyna_02();
        }

        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid indirection template name %s in prop\n", "Lancer/gf/ObjectProp.cpp", 183, name);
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
            DALib.Engine.SetTransform(instance, desc.csys.get_transform());
            DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }

    public void load_loadout(string? name)
    {
        Loadout.Map? loadout = Loadout.Get(CreateID(name));
        if (loadout == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to find loadout %s\n", "Lancer/gf/ObjectProp.cpp", 232, name);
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
            int part = LoadModelInstance(equipment.archName, DALib.Data, null, 0, root.materialLibs, materials, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
            parts.push_back(part);
            int arch = DALib.Engine.GetInstanceArchetype(part);
            root.ApplyLodsTo(arch, null, false);
            DALib.Engine.ReleaseArchetype(arch);

            string? parent_hp = item.get_hardpoint();
            string? child_hp = ((Archetype.AttachedEquipment)equipment).hpChild;
            if (parent_hp != null && child_hp != null)
            {
                int parent = hardpoints.find_name_instance(parent_hp);
                if (parent != -1)
                {
                    DALib.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.Of(parent_hp), part, global::Liberty.Engine.Scene.PartName.Of(child_hp));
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
        DALib.Anim.UpdateInstance(instance, (float)dt);
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.UpdateComponents, (float)dt);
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
                return GetConfigOption((int)CONFIG_BACKGROUND) >= 1;
            case PROP_SHIP:
                return GetConfigOption((int)CONFIG_OBJECTS) != 0 && GetConfigOption((int)CONFIG_SHIPS) != 0;
            default:
                return GetConfigOption((int)CONFIG_OBJECTS) != 0;
        }
    }
}
