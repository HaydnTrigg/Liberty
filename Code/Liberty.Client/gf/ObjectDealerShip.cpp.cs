
namespace Liberty.Client;
using static Liberty.Client.ObjectDealerShip_cpp;

public partial class DealerShipDesc
{
    public DealerShipDesc()
    {
        ship = null;
        position = new Vector(0.0f, 0.0f, 0.0f);
        orientation = Matrix3.Identity;
        casts_shadow = false;
        floor_height = 0.0f;
        equipment = null;
    }
}

public partial class DealerShipObject
{
    public DealerShipObject(RoomObject? room, DealerShipDesc desc) : base(room)
    {
        casts_shadow = false;
        equipment.init();
        init(desc);
    }

    protected override void Destruct()
    {
        equipment.release();
        if (instance != -1)
        {
            DALib.Engine.DestroyInstance(instance);
        }
        equipment.Delete();
        base.Destruct();
    }

    public void init(DealerShipDesc desc)
    {
        casts_shadow = desc.casts_shadow;
        set_floor_height(desc.floor_height - 1.6f);

        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)desc.ship.cliObj;
        int arch = -1;
        instance = LoadModelInstance(desc.ship.archName, DALib.Data, null, 0, root.materialLibs, materials, ref arch);
        if (instance != -1)
        {
            Csys csys = new Csys();
            csys.init(desc.position, desc.orientation);
            MountInstance(instance, csys);
            envmap = root.envmapMaterial.get_string().Length != 0;
            equipment.load(instance);
            equipment.attach(desc.equipment);
        }
        light_group = 3;
        sort_group = 0;
        render_type = 0;
        apply_lods(root, arch);
    }

    public override void update(double dt)
    {
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, (float)dt);
    }

    public override void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (casts_shadow)
        {
            room.draw_shadow(instance, get_floor_height(), false);
        }
        room.draw_object(this);
    }
}

internal static partial class ObjectDealerShip_cpp
{
}
