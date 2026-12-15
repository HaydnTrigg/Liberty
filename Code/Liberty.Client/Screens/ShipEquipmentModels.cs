using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Bases;
using Liberty.Client.Common;

namespace Liberty.Client.Screens;

public class ShipEquipmentModels
{
    public HardpointSummary? Hardpoints;
    public int HardpointCount;
    public int[] MountedInstances = [];
    public List<ModelLibraries?> MaterialLibraries = [];
    public HardpointLights Lights = new();

    internal HardpointSummary RequiredHardpoints => Hardpoints ?? throw new InvalidOperationException("No ship's hardpoints are loaded.");

    public ShipEquipmentModels()
    {
        Initialize();
    }

    protected virtual void Destruct()
    {
        Release();
        Lights.Delete();
    }

    public void Delete() => Destruct();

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
            if (MountedInstances[hardpointIndex] != -1)
            {
                EngineHost.Engine.DestroyInstance(MountedInstances[hardpointIndex]);
                MountedInstances[hardpointIndex] = -1;
            }
        }

        Lights.Clear();
        if (Hardpoints != null)
        {
            Hardpoints.Delete();
        }
        Initialize();
    }

    public int GetInstance(int hardpointIndex)
    {
        return MountedInstances[hardpointIndex];
    }

    public void Load(int shipInstance)
    {
        Hardpoints = new HardpointSummary();
        Hardpoints.AnalyzeInstance(shipInstance);
        HardpointCount = Hardpoints.GetCount();
        MountedInstances = new int[HardpointCount];
        Array.Fill(MountedInstances, -1);
    }

    public void Mount(int hardpointIndex, Archetype.Equipment archetype)
    {
        if (MountedInstances[hardpointIndex] != -1)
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
            EngineHost.Hardpoint.Connect(RequiredHardpoints.GetInstance(hardpointIndex), global::Liberty.Engine.Scene.PartName.FromName(RequiredHardpoints.GetName(hardpointIndex)),
                MountedInstances[hardpointIndex], global::Liberty.Engine.Scene.PartName.FromName(childHardpoint));
        }
        else
        {
            global::Liberty.Engine.Scene.JointInfo joint = new global::Liberty.Engine.Scene.JointInfo { Type = global::Liberty.Engine.Scene.JointType.Fixed };
            global::Liberty.Engine.Scene.HardpointInfo hardpointInfo = RequiredHardpoints.GetInfo(hardpointIndex);
            joint.ChildPoint = hardpointInfo.Point;
            joint.RelativeOrientation = hardpointInfo.Orientation;
            EngineHost.Engine.CreateJoint(RequiredHardpoints.GetInstance(hardpointIndex), MountedInstances[hardpointIndex], joint);
        }
    }

    public void Unmount(int hardpointIndex)
    {
        if (MountedInstances[hardpointIndex] != -1)
        {
            EngineHost.Engine.DestroyInstance(MountedInstances[hardpointIndex]);
            MountedInstances[hardpointIndex] = -1;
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

    public void DrawLights(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        Lights.Draw(camera);
    }

    public void UpdateLights(float deltaTime)
    {
        Lights.Update(Hardpoints, deltaTime);
    }
}
