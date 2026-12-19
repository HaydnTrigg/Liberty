using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Bases;

public class DealerShipObject : SupportObject
{
    public override bool IsAmbientLit() => false;

    public override EngineInstance? GetInstance() => Instance;

    public EngineInstance? Instance;
    public bool CastsShadow;
    public readonly ShipEquipmentModels Equipment = new();

    public DealerShipObject(RoomObject? room, DealerShipDescription description) : base(room)
    {
        Equipment.Initialize();
        Init(description);
    }

    public override void Delete()
    {
        Equipment.Release();
        if (Instance != null)
        {
            Instance?.Destroy();
        }
        Equipment.Delete();
        base.Delete();
    }

    public void Init(DealerShipDescription description)
    {
        CastsShadow = description.CastsShadow;
        SetFloorHeight(description.FloorHeight - 1.6f);

        ArchetypeClient.Root root = description.Ship.RequireClientObject<ArchetypeClient.Root>();
        Instance = ModelLoader.LoadInstance(description.Ship.ArchetypeFile, null, root.MaterialLibraries, Materials, out EngineArchetype? engineArchetype);
        if (Instance != null)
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
        RenderType = ThornRenderType.Model;
        ApplyLods(root, engineArchetype);
    }

    public override void Update(double deltaTime) => Instance?.UpdateJoints();

    public override void Draw(IRenderCamera camera)
    {
        if (CastsShadow)
        {
            RequiredOwnerRoom.DrawShadow(Instance, GetFloorHeight(), false);
        }
        RequiredOwnerRoom.DrawObject(this);
    }
}
