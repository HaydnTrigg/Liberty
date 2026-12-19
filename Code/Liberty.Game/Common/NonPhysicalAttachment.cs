using Liberty.Engine.Scene;
using Liberty.Platform;

namespace Liberty.Game.Common;

public class NonPhysicalAttachment : EquipmentAttachment
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public EngineInstance? Instance;
    public uint PartId;
    public bool InOwnerPartList;
    public bool PartShield;

    public override EngineInstance? GetRootInstance()
    {
        return Instance;
    }

    public override GameObject? GetPhysicsOwner()
    {
        return Instance?.Owner;
    }

    public override void EnableCollisions(bool enable)
    {
        if (enable == InOwnerPartList || Instance == null)
        {
            return;
        }
        GameObject? owner = GetPhysicsOwner();
        if (owner == null)
        {
            return;
        }
        if (enable)
        {
            owner.Parts.Add(new GameObject.PartInstance { Part = PartId, Instance = Instance, Shield = PartShield });
            InOwnerPartList = true;
        }
        else
        {
            int found = owner.Parts.FindIndex(entry => entry.Instance == Instance);
            if (found >= 0)
            {
                PartShield = owner.Parts[found].Shield;
                owner.Parts.RemoveAt(found);
            }
            InOwnerPartList = false;
        }
    }

    public override bool Connect(AttachedEquip equipment)
    {
        Instance = equipment.GetArchetype().CreateInstance(null);
        Instance?.UpdateJoints();
        if (Instance == null)
        {
            return false;
        }
        if (AttachedEquip.ConnectHardpoints(equipment.GetParentConnector(false), equipment.GetParentHardpointName().GetString(), Instance,
            equipment.AttachedEquipmentArchetype().ChildHardpoint.GetString()) == null)
        {
            AttachedEquip.ReportConnectFailure(equipment);
            return false;
        }

        PartId = DacomCrc.Compute(equipment.GetParentHardpointName().GetString());
        GameObject owner = Hierarchy.RequireObject(equipment.GetParentConnector(false));
        Instance.Owner = owner;
        owner.Parts.Add(new GameObject.PartInstance { Part = PartId, Instance = Instance, Shield = false });
        foreach (EngineInstance child in Instance.Descendants)
        {
            child.Owner = owner;
        }
        InOwnerPartList = true;
        return true;
    }

    public override GameObject? Disconnect(AttachedEquip equipment, bool explode)
    {
        GameObject? @object = null;
        EngineInstance? instance = Instance;
        GameObject? owner = instance?.Owner;
        if (instance == null || owner == null)
        {
            instance?.Destroy();
        }
        else if (explode)
        {
            int found = owner.Parts.FindIndex(entry => entry.Part == PartId);
            if (found >= 0)
            {
                owner.Parts.RemoveAt(found);
            }
            instance?.Detach();
            @object = GameObject.Alloc(GameObject.Class.EquipmentObject);
            @object.Open(equipment.GetArchetype());
            instance?.Handler = @object;

            PhysicsSystem.CreateParameters parameters = new();
            parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(equipment.GetOwner().Id);
            parameters.Unmovable = false;
            parameters.AnimTechnique = GameObject.AnimAttached;
            parameters.System = owner.System;
            parameters.Mass = equipment.GetArchetype().Mass;
            if (equipment.GetArchetype().HasRotationInertia)
            {
                parameters.HasInertia = true;
                parameters.MomentOfInertia = equipment.GetArchetype().RotationInertia;
            }
            parameters.LinearDamping = 0.0f;
            parameters.AngularDamping = new Vector(0.0f, 0.0f, 0.0f);
            parameters.CollisionState = true;
            PhysicsSystem.MakePhysical(@object, parameters);
            if (@object.Physical != null)
            {
                PhysicsSystem.AddToVelocity(@object, PhysicsSystem.GetVelocity(owner));
            }
            else
            {
                AttachedEquip.ReportPhysicsFailure(equipment);
                @object.Release();
                @object = null;
            }
        }
        else
        {
            PhysicsSystem.DestroyPart(instance);
        }
        Instance = null;
        PartId = 0;
        InOwnerPartList = false;
        return @object;
    }
}
