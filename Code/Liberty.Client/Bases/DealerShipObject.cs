using Liberty.Client.Screens;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class DealerShipObject : SupportObject
{
    public override bool IsAmbientLit()
    {
        return false;
    }

    public override int GetInstance()
    {
        return Instance;
    }

    public int Instance = -1;
    public bool CastsShadow;
    public ShipEquipmentModels Equipment = new();

    public DealerShipObject(RoomObject? room, DealerShipDescription description) : base(room)
    {
        CastsShadow = false;
        Equipment.Initialize();
        Init(description);
    }

    protected override void Destruct()
    {
        Equipment.Release();
        if (Instance != -1)
        {
            EngineHost.Engine.DestroyInstance(Instance);
        }
        Equipment.Delete();
        base.Destruct();
    }

    public void Init(DealerShipDescription description)
    {
        CastsShadow = description.CastsShadow;
        SetFloorHeight(description.FloorHeight - 1.6f);

        ArchetypeClient.Root? root = (ArchetypeClient.Root?)description.Ship.ClientObject;
        int engineArchetype = -1;
        Instance = ModelLoader.LoadInstance(description.Ship.ArchetypeFile, null, root.MaterialLibraries, Materials, ref engineArchetype);
        if (Instance != -1)
        {
            Csys csys = new Csys();
            csys.Initialize(description.Position, description.Orientation);
            RoomShips.MountInstance(Instance, csys);
            Envmap = root.EnvmapMaterial.GetString().Length != 0;
            Equipment.Load(Instance);
            Equipment.Attach(description.Equipment);
        }
        LightGroup = 3;
        SortGroup = 0;
        RenderType = 0;
        ApplyLods(root, engineArchetype);
    }

    public override void Update(double deltaTime)
    {
        EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, (float)deltaTime);
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (CastsShadow)
        {
            OwnerRoom.DrawShadow(Instance, GetFloorHeight(), false);
        }
        OwnerRoom.DrawObject(this);
    }
}
