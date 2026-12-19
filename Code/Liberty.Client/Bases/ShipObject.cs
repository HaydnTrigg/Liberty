using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Bases;

public class ShipObject : SupportObject
{
    public override bool IsAmbientLit() => false;

    public override EngineInstance? GetInstance() => Instance;

    public Archetype.Ship Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public string? LaunchScript;
    public bool CastsShadow;
    public EquipmentItemList EquipmentList;
    public EngineInstance? Instance;
    public readonly ShipEquipmentModels Equipment = new();
    public EngineEffect[] Engines = [];
    public EngineSound[] EngineSounds = [];
    public EngineSound[] RumbleSounds = [];
    public ScriptState ActiveScript;

    public ShipObject(RoomObject? room, ShipDescription description) : base(room)
    {
        LaunchScript = null;
        Equipment.Initialize();
        ActiveScript = ScriptState.None;
        Init(description);
    }

    public override void Delete()
    {
        EquipmentList.Delete();
        LaunchScript = null;
        Unload();
        if (Instance != null)
        {
            Instance?.Destroy();
        }
        s_player = null;

        Equipment.Delete();
        base.Delete();
    }

    [MemberNotNull(nameof(Ship), nameof(EquipmentList))]
    public void Init(ShipDescription description)
    {
        Ship = description.Ship;
        Position = description.Position;
        Orientation = description.Orientation;
        LaunchScript = description.LaunchScript;
        CastsShadow = description.CastsShadow;
        SetFloorHeight(description.FloorHeight);
        EquipmentList = new EquipmentItemList();
        EquipmentList.CopyFrom(description.Equipment);
        ActiveScript = ScriptState.None;
        Load();
        RenderType = ThornRenderType.Model;
        LightGroup = 3;
        SortGroup = 0;
        RunningLights = false;
    }

    public void Unload()
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            Equipment.Unmount(hardpointIndex);
        }
        for (int engineIndex = Engines.Length - 1; engineIndex >= 0; engineIndex--)
        {
            Engines[engineIndex].Delete();
        }
        for (int soundIndex = EngineSounds.Length - 1; soundIndex >= 0; soundIndex--)
        {
            EngineSounds[soundIndex].Delete();
        }
        for (int soundIndex = RumbleSounds.Length - 1; soundIndex >= 0; soundIndex--)
        {
            RumbleSounds[soundIndex].Delete();
        }
        Engines = [];
        EngineSounds = [];
        RumbleSounds = [];
        Equipment.Release();
    }

    public void Load()
    {
        s_player = this;
        Unload();
        if (Instance != null)
        {
            Instance?.Destroy();
            Instance = null;
        }

        ArchetypeClient.Root root = Ship.RequireClientObject<ArchetypeClient.Root>();
        Instance = ModelLoader.LoadInstance(Ship.ArchetypeFile, null, root.MaterialLibraries, Materials, out EngineArchetype? engineArchetype);
        if (Instance != null)
        {
            ApplyDamage(Instance);
            Csys csys = new Csys();
            csys.Initialize(Position, Orientation);
            RoomShips.MountInstance(Instance, csys);
            Envmap = root.EnvmapMaterial.Value.Length != 0;
            Equipment.Load(Instance);
            if (RtcSlider.IsEnabled("ship_loadouts"))
            {
                Equipment.Attach(EquipmentList);
                Equipment.AttachLights(EquipmentList);
            }
            CreateEngines();
        }
        ApplyLods(root, engineArchetype);
    }

    public override void Update(double deltaTime)
    {
        if (!IsDrawn())
        {
            return;
        }

        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            EngineSounds[hardpointIndex].Update();
            RumbleSounds[hardpointIndex].Update();
            Engines[hardpointIndex].Update((float)deltaTime);
        }
        EngineHost.Engine.Animation.UpdateInstance(Instance, (float)deltaTime);
        Instance?.UpdateJoints();
        if (RunningLights)
        {
            Equipment.UpdateLights((float)deltaTime);
        }
    }

    public override void Draw(IRenderCamera camera)
    {
        if (IsDrawn() && !ClientConfig.IsOptionOn(ConfigOption.LikePetal) && Instance != null && camera != null)
        {
            if (CastsShadow)
            {
                RequiredOwnerRoom.DrawShadow(Instance, GetFloorHeight(), false);
            }
            RequiredOwnerRoom.DrawObject(this);
        }
    }

    public override void DrawLights(IRenderCamera camera)
    {
        if (IsDrawn() && RunningLights)
        {
            Equipment.DrawLights(camera);
        }
    }

    public override void DrawEffects(IRenderCamera camera)
    {
        if (IsDrawn() && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
            {
                Engines[hardpointIndex].Effect.Draw(camera);
            }
        }
    }

    public void CreateEngines()
    {
        int count = Equipment.HardpointCount;
        Engines = Arrays.New<EngineEffect>(count);
        EngineSounds = Arrays.New<EngineSound>(count);
        RumbleSounds = Arrays.New<EngineSound>(count);
        for (int hardpointIndex = 0; hardpointIndex < count; hardpointIndex++)
        {
            EngineSounds[hardpointIndex].Instance = Equipment.RequiredHardpoints.GetInstance(hardpointIndex);
            RumbleSounds[hardpointIndex].Instance = Equipment.RequiredHardpoints.GetInstance(hardpointIndex);
        }
    }

    public void AddItem(bool combined, ArchetypeId archetypeId, in CacheString hardpoint)
    {
        if (hardpoint.Value == EquipmentItem.CargoBayHardpointName.Value)
        {
            return;
        }

        int index = Equipment.RequiredHardpoints.FindName(hardpoint);
        if (index == -1)
        {
            Log.Error($"missing hardpoint ({hardpoint.Value})");
            return;
        }
        if (!combined)
        {
            Equipment.Mount(index, Archetype.RequireEquipment(archetypeId));
        }
    }

    public void RemoveItem(ItemRemoval result, in CacheString hardpoint)
    {
        if (hardpoint.Value == EquipmentItem.CargoBayHardpointName.Value)
        {
            return;
        }

        int index = Equipment.RequiredHardpoints.FindName(hardpoint);
        if (index == -1)
        {
            Log.Error($"missing hardpoint ({hardpoint.Value})");
            return;
        }
        if (result == ItemRemoval.Removed)
        {
            Equipment.Unmount(index);
        }
    }

    public void PlayLandingScript(string? script)
    {
        ScreenFade.SetAlpha(1.0f);
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));

        ScriptSequence sequence = ScriptSequenceController.Instance.Create(RequiredOwnerRoom, false);
        sequence.AddScript(script);
        sequence.BindingMethod = ScriptBinding.None;
        sequence.UsesLetterbox = true;
        sequence.PlaceEntities = true;
        sequence.RestoreCamera = true;
        sequence.CameraPriority = 1;
        sequence.Callback = aborted => ScriptDone(this, aborted);
        sequence.RoomProps = true;
        sequence.Start();
        ActiveScript = ScriptState.Landing;
    }

    public void Launch()
    {
        if (LaunchScript == null)
        {
            BaseSupport.EndInSpaceflight();
            return;
        }

        ScriptSequence sequence = ScriptSequenceController.Instance.Create(RequiredOwnerRoom, false);
        sequence.AddScript(LaunchScript);
        sequence.BindingMethod = ScriptBinding.None;
        sequence.UsesLetterbox = true;
        sequence.FadeOut = true;
        sequence.PlaceEntities = true;
        sequence.RestoreCamera = false;
        sequence.CameraPriority = 1;
        sequence.Transition = true;
        sequence.Callback = aborted => ScriptDone(this, aborted);
        sequence.Start();

        ActiveScript = ScriptState.Launch;
        BaseSupport.LaunchShip();
    }

    public void StartEngines()
    {
        if (FindEngine(Player.Equipment) is not { } engine)
        {
            return;
        }

        for (int nozzle = 1; nozzle <= Ship.ExhaustNozzleCount; nozzle++)
        {
            string name = $"HpEngine{nozzle:00}";
            int index = Equipment.RequiredHardpoints.FindName(name);
            if (index != -1)
            {
                HardpointInfo hardpoint = Equipment.RequiredHardpoints.GetInfo(index);
                Engines[index].Start(engine.ArchetypeId, -1.0f, Equipment.RequiredHardpoints.GetInstance(index), hardpoint.Point, hardpoint.Orientation);
            }
        }
    }

    public void StopEngines()
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            Engines[hardpointIndex].Finish();
        }
    }

    public void SetEngineSparam(float sparam)
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            Engines[hardpointIndex].SetSparam(sparam);
        }
    }

    public void StartEngineSounds()
    {
        if (FindEngine(Player.Equipment) is not { } item)
        {
            return;
        }

        Archetype.Equipment equipment = Archetype.RequireEquipment(item.GetArchetypeId());
        for (int nozzle = 1; nozzle <= Ship.ExhaustNozzleCount; nozzle++)
        {
            string name = $"HpEngine{nozzle:00}";
            int index = Equipment.RequiredHardpoints.FindName(name);
            if (index != -1)
            {
                ArchetypeClient.Engine engine = equipment.RequireClientObject<ArchetypeClient.Engine>();
                EngineSounds[index].Play(engine.CharacterLoopSound);
                RumbleSounds[index].Play(engine.RumbleSound);
            }
        }
    }

    public void StopEngineSounds()
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            EngineSounds[hardpointIndex].Stop();
            RumbleSounds[hardpointIndex].Stop();
        }
    }

    public void SetEngineSoundVolume(float volume)
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            EngineSounds[hardpointIndex].SetVolume(volume);
            RumbleSounds[hardpointIndex].SetVolume(volume);
        }
    }

    public void Reload() => Load();

    public void SetEquipment(EquipmentItemList list)
    {
        EquipmentList.Delete();
        EquipmentList = new EquipmentItemList();
        EquipmentList.CopyFrom(list);
    }

    public void SetShip(ArchetypeId id) => Ship = Archetype.RequireShip(id);

    public HardpointSummary GetHardpoints() => Equipment.RequiredHardpoints;

    public static ShipObject? GetPlayer() => s_player;

    public static ShipObject RequiredPlayer => s_player ?? throw new InvalidOperationException("The room has no player ship.");

    public static Csys GetHardpointCsys(HardpointSummary hardpoints, string name, EngineInstance? instance)
    {
        Csys csys = new Csys();
        int index = hardpoints.FindName(name);
        if (index == -1)
        {
            csys.SetIdentity();
            return csys;
        }

        EngineInstance? part = hardpoints.GetInstance(index);
        HardpointInfo hardpoint = hardpoints.GetInfo(index);
        Transform hardpointTransform = new Transform(hardpoint.Orientation, hardpoint.Point);
        Transform partTransform = part?.Transform ?? Transform.Identity;
        Transform transform = instance?.Transform ?? Transform.Identity;
        csys.SetTransform(hardpointTransform.Inverse() * (partTransform.Inverse() * transform));
        return csys;
    }

    public static void ApplyDamage(EngineInstance? instance)
    {
        ArchetypeId shipId = Player.ShipArchetype;
        List<CollisionGroupState> groups = Player.CollisionGroups;

        int count = 0;
        EngineInstance[] instances = [];
        if (instance is EngineInstance compound)
        {
            CompoundInstances.Collect(compound, ref count, ref instances);
        }
        foreach (CollisionGroupState playerGroup in groups)
        {
            if (playerGroup.Health != 0.0f)
            {
                continue;
            }
            for (int partIndex = 0; partIndex < count; partIndex++)
            {
                string name = instances[partIndex].PartName.Name ?? "";
                Archetype.CollisionGroup? group = Archetype.RequireShip(shipId).GetGroupById(playerGroup.Id);
                if (group != null && string.Equals(name, group.Part, StringComparison.OrdinalIgnoreCase))
                {
                    instances[partIndex]?.Destroy();
                }
            }
        }

        HardpointSummary hardpoints = new HardpointSummary();
        hardpoints.AnalyzeInstance(instance);
        foreach (CollisionGroupState playerGroup in groups)
        {
            if (playerGroup.Health != 0.0f)
            {
                continue;
            }
            if (Archetype.RequireShip(shipId).GetGroupById(playerGroup.Id) is not { } group)
            {
                continue;
            }
            foreach (Archetype.DamageObjectInfo damage in group.ParentDamageObjects)
            {
                string? hardpoint = damage.Hardpoint;
                Archetype.Root? root = Archetype.GetSimple(new ArchetypeId(damage.ArchetypeNickname.Id));
                if (root == null || root.ClientObject == null)
                {
                    continue;
                }
                ArchetypeClient.Root clientArchetype = root.RequireClientObject<ArchetypeClient.Root>();
                EngineInstance? child = ModelLoader.LoadInstance(root.ArchetypeFile, null, clientArchetype.MaterialLibraries, null);
                EngineHost.Engine.Hardpoints.Connect(hardpoints.FindNameInstance(hardpoint), PartName.FromName(hardpoint), child, PartName.FromName("DpConnect"));
            }
        }
        hardpoints.Destroy();
        hardpoints.Delete();
    }

    internal static ShipObject? s_player;

    public enum ScriptState
    {
        None,

        Launch,

        Landing,
    }

    internal static void ScriptDone(ShipObject ship, bool aborted)
    {
        if (ship.ActiveScript == ScriptState.Launch)
        {
            BaseSupport.EndInSpaceflight();
        }
        else if (ship.ActiveScript == ScriptState.Landing)
        {
            ship.ActiveScript = ScriptState.None;
        }
    }

    internal static bool IsDrawn() => ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Ships);

    internal static EquipmentItem? FindEngine(EquipmentItemList list)
    {
        foreach (EquipmentItem item in list.Equip)
        {
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
            if (equipment != null && equipment.GetClassType() == Archetype.ClassType.Engine)
            {
                return item;
            }
        }
        return null;
    }
}
