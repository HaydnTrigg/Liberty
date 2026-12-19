using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Bases;

public class PropObject : SupportObject
{
    public override EngineInstance? GetInstance() => Instance;

    public Liberty.Engine.Scene.Animation.ScriptSet? GetScriptSet() => Animations.Scripts;

    public EngineInstance? Instance;
    public PetalCategory Category;
    public string? Name = "";
    public bool Connected;
    public bool RoomSet;
    public readonly ModelAnimations Animations = new();
    public HardpointSummary? Hardpoints;
    public readonly List<EngineInstance?> Parts = [];
    public readonly HardpointLights Lights = new();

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

    internal static bool IsCategoryDrawn(PetalCategory category) => category switch
    {
        PetalCategory.Room => ClientConfig.GetOption(ConfigOption.Background) >= 1,
        PetalCategory.Ship => ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Ships),
        _ => ClientConfig.IsOptionOn(ConfigOption.Objects),
    };

    public PropObject(RoomObject? room, PropDescription description) : base(room)
    {
        Animations.Initialize();
        Init(description);
    }

    public override void Delete()
    {
        if (!Connected && Instance != null)
        {
            foreach (EngineInstance? part in Parts)
            {
                part?.Destroy();
            }
            Instance?.Destroy();
        }
        Animations.Release();
        Hardpoints?.Delete();
        Hardpoints = null;

        Lights.Delete();
        Animations.Delete();
        base.Delete();
    }

    public void LoadModel(Archetype.Root? archetype, string? name)
    {
        if (archetype == null)
        {
            Log.Error($"No valid archetype for prop {name}");
            return;
        }

        ArchetypeClient.Root root = archetype.RequireClientObject<ArchetypeClient.Root>();
        Envmap = root.EnvmapMaterial.Value.Length != 0;
        Instance = ModelLoader.LoadInstance(archetype.ArchetypeFile, Animations, root.MaterialLibraries, Materials, out EngineArchetype? engineArchetype);
        ApplyLods(root, engineArchetype);
    }

    public void LoadPetal(PetalInterfaceDatabase.PetalRecord? record, string? name)
    {
        if (record == null)
        {
            Log.Error($"No valid PetalDB archetype for prop {name}");
            return;
        }

        List<ArchetypeClient.MaterialLibraryFile> materialLibraries = [];
        foreach (UniqueCacheString file in record.Hardpoints)
        {
            materialLibraries.Add(new ArchetypeClient.MaterialLibraryFile(file, -1));
        }
        Instance = ModelLoader.LoadInstance(record.Name, Animations, materialLibraries, Materials);
    }

    public ArchetypeId GetArchetypeId(string name)
    {
        if (!name.StartsWith('$'))
        {
            return ArchetypeId.FromNickname(name);
        }

        Universe.Base @base = RequiredOwnerRoom.UniverseBase;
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

        Log.Error($"Invalid indirection template name {name} in prop");
        return ArchetypeId.None;
    }

    public void Init(PropDescription description)
    {
        Name = description.Name;
        Category = description.Category;
        string? archetype = description.Archetype;
        switch (description.Category)
        {
            case PetalCategory.Room:
            case PetalCategory.EquipmentCart:
            case PetalCategory.Prop:
                LoadPetal(PetalDatabase.Get().FindRecord(description.Category, GetArchetypeId(description.RequiredArchetype).Value), archetype);
                break;
            case PetalCategory.Ship:
                LoadModel(Archetype.GetShip(GetArchetypeId(description.RequiredArchetype)), archetype);
                break;
            case PetalCategory.Solar:
                LoadModel(Archetype.GetSolar(GetArchetypeId(description.RequiredArchetype)), archetype);
                break;
            case PetalCategory.Asteroid:
                LoadModel(Archetype.GetAsteroid(GetArchetypeId(description.RequiredArchetype)), archetype);
                break;
            case PetalCategory.Equipment:
                LoadModel(Archetype.GetEquipment(GetArchetypeId(description.RequiredArchetype)), archetype);
                break;
        }

        if (description.Category == PetalCategory.Ship && description.Loadout.Length != 0 && RtcSlider.IsEnabled("ship_loadouts"))
        {
            LoadLoadout(description.Loadout);
        }

        if (Instance != null)
        {
            Instance.Transform = description.Csys.GetTransform();
            Instance?.UpdateJoints();
        }
    }

    public void LoadLoadout(string? name)
    {
        if (Loadout.Get(NicknameId.Create(name)) is not { } loadout)
        {
            Log.Error($"Failed to find loadout {name}");
            return;
        }

        Hardpoints = new HardpointSummary();
        Hardpoints.AnalyzeInstance(Instance);
        foreach (EquipmentItem item in loadout.Equipment.Equip)
        {
            LoadEquipment(item, Hardpoints);
        }
    }

    public void LoadEquipment(EquipmentItem item, HardpointSummary hardpoints)
    {
        Archetype.Equipment equipment = Archetype.RequireEquipment(item.GetArchetypeId());
        if (equipment.GetClassType() == Archetype.ClassType.Light)
        {
            if (((Archetype.Light)equipment).AlwaysOn)
            {
                int hardpoint = hardpoints.FindName(item.GetHardpoint());
                if (hardpoint != -1)
                {
                    Lights.Add(equipment.RequireClientObject<ArchetypeClient.Light>(), hardpoint);
                }
            }
        }
        else if (equipment.IsAttached())
        {
            ArchetypeClient.Root root = equipment.RequireClientObject<ArchetypeClient.Root>();
            EngineInstance? part = ModelLoader.LoadInstance(equipment.ArchetypeFile, null, root.MaterialLibraries, Materials);
            Parts.Add(part);
            root.ApplyLodsTo(part?.Archetype, null);

            string? parentHardpoint = item.GetHardpoint();
            string? childHardpoint = ((Archetype.AttachedEquipment)equipment).ChildHardpoint;
            if (parentHardpoint != null && childHardpoint != null)
            {
                if (hardpoints.FindNameInstance(parentHardpoint) is { } parent)
                {
                    EngineHost.Engine.Hardpoints.Connect(parent, PartName.FromName(parentHardpoint), part, PartName.FromName(childHardpoint));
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
        EngineHost.Engine.Animation.UpdateInstance(Instance, (float)deltaTime);
        EngineHost.Engine.UpdateComponents(Instance, (float)deltaTime);
    }

    public override void Draw(IRenderCamera camera)
    {
        if (!IsCategoryDrawn(Category) || Connected)
        {
            return;
        }

        if (Category == PetalCategory.EquipmentCart)
        {
            RequiredOwnerRoom.DrawShadow(GetInstance(), 0.0f, false);
        }
        RequiredOwnerRoom.DrawObject(this);
    }

    public override void DrawLights(IRenderCamera camera)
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
