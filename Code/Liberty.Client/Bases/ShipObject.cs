using System;
using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ShipObject : SupportObject
{
    public override bool IsAmbientLit()
    {
        return false;
    }

    public override int GetInstance()
    {
        return Instance;
    }

    public Archetype.Ship? Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public string? LaunchScript;
    public bool CastsShadow;
    public EquipmentItemList? EquipmentList;
    public int Instance;
    public ShipEquipmentModels Equipment = new();
    public EngineEffect[]? Engines;
    public EngineSound[]? EngineSounds;
    public EngineSound[]? RumbleSounds;
    public int ActiveScript;

    public ShipObject(RoomObject? room, ShipDescription description) : base(room)
    {
        Ship = null;
        LaunchScript = null;
        CastsShadow = false;
        EquipmentList = null;
        Instance = -1;
        Equipment.Initialize();
        Engines = null;
        EngineSounds = null;
        RumbleSounds = null;
        ActiveScript = (int)ScriptState.None;
        Init(description);
    }

    protected override void Destruct()
    {
        EquipmentList?.Delete();
        HeapStrings.Free(ref LaunchScript);
        Unload();
        if (Instance != -1)
        {
            EngineHost.Engine.DestroyInstance(Instance);
        }
        s_player = null;

        Equipment.Delete();
        base.Destruct();
    }

    public void Init(ShipDescription description)
    {
        Ship = description.Ship;
        Position = description.Position;
        Orientation = description.Orientation;
        HeapStrings.Copy(ref LaunchScript, description.LaunchScript);
        CastsShadow = description.CastsShadow;
        SetFloorHeight(description.FloorHeight);
        EquipmentList = new EquipmentItemList();
        EquipmentList.CopyFrom(description.Equipment);
        ActiveScript = (int)ScriptState.None;
        Load();
        SetRenderType(0);
        SetLightGroup(3);
        SetSortGroup(0);
        SetRunningLights(false);
    }

    public void Unload()
    {
        for (int hardpointIndex = 0; hardpointIndex < Equipment.HardpointCount; hardpointIndex++)
        {
            Equipment.Unmount(hardpointIndex);
        }
        if (Engines != null)
        {
            for (int engineIndex = Engines.Length - 1; engineIndex >= 0; engineIndex--)
            {
                Engines[engineIndex].Delete();
            }
        }
        if (EngineSounds != null)
        {
            for (int soundIndex = EngineSounds.Length - 1; soundIndex >= 0; soundIndex--)
            {
                EngineSounds[soundIndex].Delete();
            }
        }
        if (RumbleSounds != null)
        {
            for (int soundIndex = RumbleSounds.Length - 1; soundIndex >= 0; soundIndex--)
            {
                RumbleSounds[soundIndex].Delete();
            }
        }
        Engines = null;
        EngineSounds = null;
        RumbleSounds = null;
        Equipment.Release();
    }

    public void Load()
    {
        s_player = this;
        Unload();
        if (Instance != -1)
        {
            EngineHost.Engine.DestroyInstance(Instance);
            Instance = -1;
        }

        ArchetypeClient.Root? root = (ArchetypeClient.Root?)Ship.ClientObject;
        int engineArchetype = -1;
        Instance = ModelLoader.LoadInstance(Ship.ArchetypeFile, null, root.MaterialLibraries, Materials, ref engineArchetype);
        if (Instance != -1)
        {
            ApplyDamage(Instance);
            Csys csys = new Csys();
            csys.Initialize(Position, Orientation);
            RoomShips.MountInstance(Instance, csys);
            SetEnvmap(root.EnvmapMaterial.Value.Length != 0);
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
        EngineHost.Animation.UpdateInstance(Instance, (float)deltaTime);
        EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, (float)deltaTime);
        if (RunningLights)
        {
            Equipment.UpdateLights((float)deltaTime);
        }
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (IsDrawn() && !ClientConfig.IsOptionOn(ConfigOption.LikePetal) && Instance != -1 && camera != null)
        {
            if (CastsShadow)
            {
                OwnerRoom.DrawShadow(Instance, GetFloorHeight(), false);
            }
            OwnerRoom.DrawObject(this);
        }
    }

    public override void DrawLights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (IsDrawn() && RunningLights)
        {
            Equipment.DrawLights(camera);
        }
    }

    public override void DrawEffects(global::Liberty.Engine.Cameras.IRenderCamera? camera)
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
            EngineSounds[hardpointIndex].Instance = Equipment.Hardpoints.GetInstance(hardpointIndex);
            RumbleSounds[hardpointIndex].Instance = Equipment.Hardpoints.GetInstance(hardpointIndex);
        }
    }

    public void AddItem(int result, uint archetypeId, in CacheString hardpoint)
    {
        if (hardpoint.Value == EquipmentItem.CargoBayHardpointName.Value)
        {
            return;
        }

        int index = Equipment.Hardpoints.FindName(hardpoint);
        if (index == -1)
        {
            GameLog.Error($"missing hardpoint ({hardpoint.Value})");
            return;
        }
        if (result == 0)
        {
            Equipment.Mount(index, Archetype.GetEquipment(archetypeId));
        }
    }

    public void RemoveItem(int result, in CacheString hardpoint)
    {
        if (hardpoint.Value == EquipmentItem.CargoBayHardpointName.Value)
        {
            return;
        }

        int index = Equipment.Hardpoints.FindName(hardpoint);
        if (index == -1)
        {
            GameLog.Error($"missing hardpoint ({hardpoint.Value})");
            return;
        }
        if (result == 0)
        {
            Equipment.Unmount(index);
        }
    }

    public void PlayLandingScript(string? script)
    {
        ScreenFade.SetAlpha(1.0f);
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));

        ScriptSequence? sequence = ScriptSequenceController.Instance.Create(OwnerRoom, false);
        sequence.AddScript(script);
        sequence.SetBindingMethod(0);
        sequence.UseLetterbox(true);
        sequence.SetPlaceEntities(true);
        sequence.SetRestoreCamera(true);
        sequence.SetCameraPriority(1);
        sequence.SetCallback(aborted => ScriptDone(this, aborted));
        sequence.SetRoomProps(true);
        sequence.Start();
        ActiveScript = (int)ScriptState.Landing;
    }

    public void Launch()
    {
        if (LaunchScript == null)
        {
            BaseSupport.EndInSpaceflight();
            return;
        }

        ScriptSequence? sequence = ScriptSequenceController.Instance.Create(OwnerRoom, false);
        sequence.AddScript(LaunchScript);
        sequence.SetBindingMethod(0);
        sequence.UseLetterbox(true);
        sequence.FadeOut = true;
        sequence.SetPlaceEntities(true);
        sequence.SetRestoreCamera(false);
        sequence.SetCameraPriority(1);
        sequence.SetTransition(true);
        sequence.SetCallback(aborted => ScriptDone(this, aborted));
        sequence.Start();

        ActiveScript = (int)ScriptState.Launch;
        BaseSupport.LaunchShip();
    }

    public void StartEngines()
    {
        EquipmentItem? engine = FindEngine(Player.GetEquipment());
        if (engine == null)
        {
            return;
        }

        HardpointSummary? hardpoints = Equipment.Hardpoints;
        for (int nozzle = 1; nozzle <= Ship.ExhaustNozzleCount; nozzle++)
        {
            string name = $"HpEngine{nozzle:00}";
            int index = hardpoints.FindName(name);
            if (index != -1)
            {
                global::Liberty.Engine.Scene.HardpointInfo hardpoint = hardpoints.GetInfo(index);
                Engines[index].Start(engine.ArchetypeId, -1.0f, hardpoints.GetInstance(index), hardpoint.Point, hardpoint.Orientation);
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
        EquipmentItem? item = FindEngine(Player.GetEquipment());
        if (item == null)
        {
            return;
        }

        ArchetypeClient.Engine? engine =
            (ArchetypeClient.Engine?)Archetype.GetEquipment(item.GetArchetypeId()).ClientObject;
        for (int nozzle = 1; nozzle <= Ship.ExhaustNozzleCount; nozzle++)
        {
            string name = $"HpEngine{nozzle:00}";
            int index = Equipment.Hardpoints.FindName(name);
            if (index != -1)
            {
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

    public void Reload()
    {
        Load();
    }

    public void SetEquipment(EquipmentItemList? list)
    {
        EquipmentList?.Delete();
        EquipmentList = new EquipmentItemList();
        EquipmentList.CopyFrom(list);
    }

    public void SetShip(uint id)
    {
        Ship = Archetype.GetShip(id);
    }

    public HardpointSummary? GetHardpoints()
    {
        return Equipment.Hardpoints;
    }

    public static ShipObject? GetPlayer()
    {
        return s_player;
    }

    public static Csys GetHardpointCsys(HardpointSummary? hardpoints, string? name, int instance)
    {
        Csys csys = new Csys();
        int index = hardpoints.FindName(name);
        if (index == -1)
        {
            csys.SetIdentity();
            return csys;
        }

        int part = hardpoints.GetInstance(index);
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = hardpoints.GetInfo(index);
        Transform hardpointTransform = new Transform(hardpoint.Orientation, hardpoint.Point);
        Transform partTransform = EngineHost.Engine.GetTransform(part);
        Transform transform = EngineHost.Engine.GetTransform(instance);
        csys.SetTransform(hardpointTransform.Inverse() * (partTransform.Inverse() * transform));
        return csys;
    }

    public static void ApplyDamage(int instance)
    {
        Archetype.Ship? ship = Archetype.GetShip(Player.GetShipArchetype());
        List<CollisionGroupState>? groups = Player.GetCollisionGroups();

        int count = 0;
        int[]? instances = null;
        CompoundInstances.Collect(instance, ref count, ref instances);
        foreach (CollisionGroupState playerGroup in groups)
        {
            if (playerGroup.Health != 0.0f)
            {
                continue;
            }
            for (int partIndex = 0; partIndex < count; partIndex++)
            {
                string? name = EngineHost.Engine.GetInstancePartName(instances[partIndex]).Name;
                if (name == null)
                {
                    name = "";
                }
                Archetype.CollisionGroup? group = ship.GetGroupById(playerGroup.Id);
                if (group != null && string.Equals(name, group.Part, StringComparison.OrdinalIgnoreCase))
                {
                    EngineHost.Engine.DestroyInstance(instances[partIndex]);
                    instances[partIndex] = -1;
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
            Archetype.CollisionGroup? group = ship.GetGroupById(playerGroup.Id);
            if (group == null)
            {
                continue;
            }
            foreach (Archetype.DamageObjectInfo damage in group.ParentDamageObjects)
            {
                string? hardpoint = damage.Hardpoint;
                Archetype.Root? root = Archetype.GetSimple(damage.ArchetypeNickname.Id);
                if (root == null || root.ClientObject == null)
                {
                    continue;
                }
                ArchetypeClient.Root? clientArchetype = (ArchetypeClient.Root?)root.ClientObject;
                int child = ModelLoader.LoadInstance(root.ArchetypeFile, null, clientArchetype.MaterialLibraries, null);
                EngineHost.Hardpoint.Connect(hardpoints.FindNameInstance(hardpoint), global::Liberty.Engine.Scene.PartName.FromName(hardpoint), child, global::Liberty.Engine.Scene.PartName.FromName("DpConnect"));
            }
        }
        hardpoints.Destroy();
        hardpoints.Delete();
    }

    internal static ShipObject? s_player;

    public enum ScriptState
    {
        None = 0,

        Launch = 1,

        Landing = 2,
    }

    internal static void ScriptDone(ShipObject ship, bool aborted)
    {
        if (ship.ActiveScript == (int)ScriptState.Launch)
        {
            BaseSupport.EndInSpaceflight();
        }
        else if (ship.ActiveScript == (int)ScriptState.Landing)
        {
            ship.ActiveScript = (int)ScriptState.None;
        }
    }

    internal static bool IsDrawn()
    {
        return ClientConfig.IsOptionOn(ConfigOption.Objects) && ClientConfig.IsOptionOn(ConfigOption.Ships);
    }

    internal static EquipmentItem? FindEngine(EquipmentItemList? list)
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
