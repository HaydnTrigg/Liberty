using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;

namespace Liberty.Client.Bases;

public class PropObject : SupportObject
{
    public override int GetInstance()
    {
        return Instance;
    }

    public void SetRoomSet(bool value)
    {
        RoomSet = value;
    }

    public bool IsRoomSet()
    {
        return RoomSet;
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? GetScriptSet()
    {
        return Animations.Scripts;
    }

    public int Instance = -1;
    public int Category;
    public string Name = "";
    public bool Connected = false;
    public bool RoomSet = false;
    public ModelAnimations Animations = new();
    public HardpointSummary? Hardpoints;
    public List<int> Parts = [];
    public HardpointLights Lights = new();

    public const string SmallShip1 = "$ship_sml_01";
    public const string SmallShip2 = "$ship_sml_02";
    public const string SmallShip3 = "$ship_sml_03";
    public const string MediumShip1 = "$ship_mdm_01";
    public const string MediumShip2 = "$ship_mdm_02";
    public const string MediumShip3 = "$ship_mdm_03";
    public const string LargeShip1 = "$ship_lrg_01";
    public const string LargeShip2 = "$ship_lrg_02";
    public const string LargeShip3 = "$ship_lrg_03";
    public const string TinyTerrain = "$terrain_tiny";
    public const string SmallTerrain = "$terrain_sml";
    public const string MediumTerrain = "$terrain_mdm";
    public const string LargeTerrain = "$terrain_lrg";
    public const string DynamicTerrain1 = "$terrain_dyna_01";
    public const string DynamicTerrain2 = "$terrain_dyna_02";

    internal static bool IsCategoryDrawn(int category)
    {
        switch (category)
        {
            case CategoryRoom:
                return ClientConfig.GetOption(ConfigOption.Background) >= 1;
            case CategoryShip:
                return ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Ships);
            default:
                return ClientConfig.IsOptionOn(ConfigOption.Objects);
        }
    }

    public const int CategoryRoom = 0;
    public const int CategoryShip = 1;
    public const int CategorySolar = 2;
    public const int CategoryAsteroid = 3;
    public const int CategoryEquipment = 4;
    public const int CategoryEquipmentCart = 5;
    public const int CategoryProp = 6;

    public PropObject(RoomObject? room, PropDescription description) : base(room)
    {
        Animations.Initialize();
        Init(description);
    }

    protected override void Destruct()
    {
        if (!Connected && Instance != -1)
        {
            foreach (int part in Parts)
            {
                EngineHost.Engine.DestroyInstance(part);
            }
            EngineHost.Engine.DestroyInstance(Instance);
        }
        Animations.Release();
        Hardpoints?.Delete();
        Hardpoints = null;

        Lights.Delete();
        Animations.Delete();
        base.Destruct();
    }

    public void LoadModel(Archetype.Root? archetype, string? name)
    {
        if (archetype == null)
        {
            GameLog.Error($"No valid archetype for prop {name}");
            return;
        }

        ArchetypeClient.Root? root = (ArchetypeClient.Root?)archetype.ClientObject;
        int engineArchetype = -1;
        Envmap = root.EnvmapMaterial.Value.Length != 0;
        Instance = ModelLoader.LoadInstance(archetype.ArchetypeFile, Animations, root.MaterialLibraries, Materials, ref engineArchetype);
        ApplyLods(root, engineArchetype);
    }

    public void LoadPetal(PetalInterfaceDatabase.PetalRecord? record, string? name)
    {
        if (record == null)
        {
            GameLog.Error($"No valid PetalDB archetype for prop {name}");
            return;
        }

        List<ArchetypeClient.MaterialLibraryFile> materialLibraries = [];
        foreach (UniqueCacheString file in record.Hardpoints)
        {
            materialLibraries.Add(new ArchetypeClient.MaterialLibraryFile(file, -1));
        }
        Instance = ModelLoader.LoadInstance(record.Name, Animations, materialLibraries, Materials);
    }

    public uint GetArchetypeId(string? name)
    {
        if (!name!.StartsWith('$'))
        {
            return NicknameId.Create(name);
        }

        Universe.Base? @base = Universe.GetBase(OwnerRoom.Base);
        if (string.Equals(name, SmallShip1, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetSmallShip1();
        }
        if (string.Equals(name, SmallShip2, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetSmallShip2();
        }
        if (string.Equals(name, SmallShip3, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetSmallShip3();
        }
        if (string.Equals(name, MediumShip1, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetMediumShip1();
        }
        if (string.Equals(name, MediumShip2, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetMediumShip2();
        }
        if (string.Equals(name, MediumShip3, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetMediumShip3();
        }
        if (string.Equals(name, LargeShip1, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetLargeShip1();
        }
        if (string.Equals(name, LargeShip2, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetLargeShip2();
        }
        if (string.Equals(name, LargeShip3, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetLargeShip3();
        }
        if (string.Equals(name, TinyTerrain, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainTiny();
        }
        if (string.Equals(name, SmallTerrain, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainSmall();
        }
        if (string.Equals(name, MediumTerrain, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainMedium();
        }
        if (string.Equals(name, LargeTerrain, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainLarge();
        }
        if (string.Equals(name, DynamicTerrain1, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainDynamic1();
        }
        if (string.Equals(name, DynamicTerrain2, StringComparison.OrdinalIgnoreCase))
        {
            return @base.GetTerrainDynamic2();
        }

        GameLog.Error($"Invalid indirection template name {name} in prop");
        return 0;
    }

    public void Init(PropDescription description)
    {
        Name = description.Name;
        Category = description.Category;
        string archetype = description.Archetype;
        switch (description.Category)
        {
            case CategoryRoom:
            case CategoryEquipmentCart:
            case CategoryProp:
                LoadPetal(PetalDatabase.Get().FindRecord(description.Category, GetArchetypeId(archetype)), archetype);
                break;
            case CategoryShip:
                LoadModel(Archetype.GetShip(GetArchetypeId(archetype)), archetype);
                break;
            case CategorySolar:
                LoadModel(Archetype.GetSolar(GetArchetypeId(archetype)), archetype);
                break;
            case CategoryAsteroid:
                LoadModel(Archetype.GetAsteroid(GetArchetypeId(archetype)), archetype);
                break;
            case CategoryEquipment:
                LoadModel(Archetype.GetEquipment(GetArchetypeId(archetype)), archetype);
                break;
        }

        if (description.Category == CategoryShip && description.Loadout.Length != 0 && RtcSlider.IsEnabled("ship_loadouts"))
        {
            LoadLoadout(description.Loadout);
        }

        if (Instance != -1)
        {
            EngineHost.Engine.SetTransform(Instance, description.Csys.GetTransform());
            EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }

    public void LoadLoadout(string? name)
    {
        Loadout.Map? loadout = Loadout.Get(NicknameId.Create(name));
        if (loadout == null)
        {
            GameLog.Error($"Failed to find loadout {name}");
            return;
        }

        Hardpoints = new HardpointSummary();
        Hardpoints.AnalyzeInstance(Instance);
        foreach (EquipmentItem item in loadout.Equipment.Equip)
        {
            LoadEquipment(item, Hardpoints);
        }
    }

    public void LoadEquipment(EquipmentItem item, HardpointSummary? hardpoints)
    {
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
        ArchetypeClient.Root? root = (ArchetypeClient.Root?)equipment.ClientObject;
        if (equipment.GetClassType() == Archetype.ClassType.Light)
        {
            if (((Archetype.Light)equipment).AlwaysOn)
            {
                int hardpoint = hardpoints.FindName(item.GetHardpoint());
                if (hardpoint != -1)
                {
                    Lights.Add((ArchetypeClient.Light?)root, hardpoint);
                }
            }
        }
        else if (equipment.IsAttached())
        {
            int part = ModelLoader.LoadInstance(equipment.ArchetypeFile, null, root.MaterialLibraries, Materials);
            Parts.Add(part);
            int engineArchetype = EngineHost.Engine.GetInstanceArchetype(part);
            root.ApplyLodsTo(engineArchetype, null);
            EngineHost.Engine.ReleaseArchetype(engineArchetype);

            string? parentHardpoint = item.GetHardpoint();
            string? childHardpoint = ((Archetype.AttachedEquipment)equipment).ChildHardpoint;
            if (parentHardpoint != null && childHardpoint != null)
            {
                int parent = hardpoints.FindNameInstance(parentHardpoint);
                if (parent != -1)
                {
                    EngineHost.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.FromName(parentHardpoint), part, global::Liberty.Engine.Scene.PartName.FromName(childHardpoint));
                }
            }
        }
    }

    public override void Update(double deltaTime)
    {
        if (RunningLights)
        {
            Lights.Update(Hardpoints, (float)deltaTime);
        }
        EngineHost.Animation.UpdateInstance(Instance, (float)deltaTime);
        EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.UpdateComponents, (float)deltaTime);
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!IsCategoryDrawn(Category) || Connected)
        {
            return;
        }

        if (Category == CategoryEquipmentCart)
        {
            OwnerRoom.DrawShadow(GetInstance(), 0.0f, false);
        }
        OwnerRoom.DrawObject(this);
    }

    public override void DrawLights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!IsCategoryDrawn(Category))
        {
            return;
        }

        if (!Connected && RunningLights)
        {
            Lights.Draw(camera);
        }
    }
}
