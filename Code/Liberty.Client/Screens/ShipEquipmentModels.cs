using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Screens;

public class ShipEquipmentModels
{
    public HardpointSummary? Hardpoints;
    public int HardpointCount;
    public EngineInstance?[] MountedInstances = [];
    public readonly List<ModelLibraries?> MaterialLibraries = [];
    public readonly HardpointLights Lights = new();

    internal HardpointSummary RequiredHardpoints => Hardpoints ?? throw new InvalidOperationException("No ship's hardpoints are loaded.");

    public ShipEquipmentModels() => Initialize();

    public virtual void Delete()
    {
        Release();
        Lights.Delete();
    }

    public void Initialize()
    {
        Hardpoints = null;
        HardpointCount = 0;
        MountedInstances = [];
    }

    public void Release()
    {
        foreach (ref ModelLibraries? materialLibrary in CollectionsMarshal.AsSpan(MaterialLibraries))
        {
            ModelLibraryRegister.Release(ref materialLibrary);
        }
        MaterialLibraries.Clear();

        for (int hardpointIndex = 0; hardpointIndex < HardpointCount; hardpointIndex++)
        {
            if (MountedInstances[hardpointIndex] != null)
            {
                MountedInstances[hardpointIndex]?.Destroy();
                MountedInstances[hardpointIndex] = null;
            }
        }

        Lights.Clear();
        Hardpoints?.Delete();
        Initialize();
    }

    public EngineInstance? GetInstance(int hardpointIndex) => MountedInstances[hardpointIndex];

    public void Load(EngineInstance? shipInstance)
    {
        Hardpoints = new HardpointSummary();
        Hardpoints.AnalyzeInstance(shipInstance);
        HardpointCount = Hardpoints.GetCount();
        MountedInstances = new EngineInstance?[HardpointCount];
    }

    public void Mount(int hardpointIndex, Archetype.Equipment archetype)
    {
        if (MountedInstances[hardpointIndex] != null)
        {
            return;
        }

        ArchetypeId archetypeId = archetype.GetId();
        GoodInfo? good = GoodList.FindByArchetype(archetypeId);
        if (good == null || !good.HasVisualAttachment())
        {
            return;
        }

        MountedInstances[hardpointIndex] = ModelLoader.LoadInstance(good.AttachmentArchetype, null, archetype.RequireClientObject<ArchetypeClient.Root>().MaterialLibraries,
            MaterialLibraries);
        string? childHardpoint = good.ChildHardpoint;
        if (!string.IsNullOrEmpty(childHardpoint))
        {
            EngineHost.Engine.Hardpoints.Connect(RequiredHardpoints.GetInstance(hardpointIndex), PartName.FromName(RequiredHardpoints.GetName(hardpointIndex)),
                MountedInstances[hardpointIndex], PartName.FromName(childHardpoint));
        }
        else
        {
            JointInfo joint = new JointInfo { Type = JointType.Fixed };
            HardpointInfo hardpointInfo = RequiredHardpoints.GetInfo(hardpointIndex);
            joint.ChildPoint = hardpointInfo.Point;
            joint.RelativeOrientation = hardpointInfo.Orientation;
            RequiredHardpoints.GetInstance(hardpointIndex)?.Attach(MountedInstances[hardpointIndex], joint);
        }
    }

    public void Unmount(int hardpointIndex)
    {
        if (MountedInstances[hardpointIndex] != null)
        {
            MountedInstances[hardpointIndex]?.Destroy();
            MountedInstances[hardpointIndex] = null;
        }
    }

    public void Attach(EquipmentItemList list)
    {
        foreach (EquipmentItem item in list.Equip)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype == null || item.IsInternal())
            {
                continue;
            }

            int hardpointIndex = RequiredHardpoints.FindName(item.GetHardpoint());
            if (hardpointIndex != -1)
            {
                Mount(hardpointIndex, archetype);
            }
        }
    }

    public void AttachLights(EquipmentItemList list)
    {
        foreach (EquipmentItem item in list.Equip)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype == null || item.IsInternal())
            {
                continue;
            }

            int hardpointIndex = RequiredHardpoints.FindName(item.GetHardpoint());
            if (hardpointIndex == -1)
            {
                continue;
            }

            if (archetype.GetClassType() == Archetype.ClassType.Light && ((Archetype.Light)archetype).AlwaysOn)
            {
                Lights.Add(archetype.RequireClientObject<ArchetypeClient.Light>(), hardpointIndex);
            }
        }
    }

    public void DrawLights(IRenderCamera camera) => Lights.Draw(camera);

    public void UpdateLights(float deltaTime) => Lights.Update(Hardpoints, deltaTime);
}
