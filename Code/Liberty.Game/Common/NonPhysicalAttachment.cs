namespace Liberty.Game.Common;

public class NonPhysicalAttachment : EquipmentAttachment
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public int Instance;
    public uint PartId;
    public bool InOwnerPartList;
    public bool PartShield;

    public NonPhysicalAttachment()
    {
        Instance = -1;
        PartId = 0;
        InOwnerPartList = false;
    }

    public override int GetRootIndex()
    {
        return Instance;
    }

    public override GameObject? GetPhysicsOwner()
    {
        if (Instance != -1)
        {
            return (GameObject?)EngineHost.Engine.GetUserObject(Instance);
        }
        return null;
    }

    public override void EnableCollisions(bool enable)
    {
        if (enable == InOwnerPartList || Instance == -1)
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

    public override bool Connect(AttachedEquip? equipment)
    {
        Instance = equipment!.GetArchetype()!.CreateInstance(null);
        EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        if (Instance == -1)
        {
            return false;
        }
        if (AttachedEquip.ConnectHardpoints(equipment.GetParentConnector(false), equipment.GetParentHardpointName().GetString(), Instance,
            equipment.AttachedEquipmentArchetype()!.ChildHardpoint.GetString()) == null)
        {
            AttachedEquip.ReportConnectFailure(equipment);
            return false;
        }

        PartId = global::Liberty.Engine.Components.DacomCrc.Compute(equipment.GetParentHardpointName().GetString());
        GameObject? owner = (GameObject?)EngineHost.Engine.GetUserObject(equipment.GetParentConnector(false));
        EngineHost.Engine.SetUserObject(Instance, owner);
        owner!.Parts.Add(new GameObject.PartInstance { Part = PartId, Instance = Instance, Shield = false });
        for (int child = EngineHost.Engine.GetInstanceChildNext(Instance, global::Liberty.Engine.Scene.EngineFlags.None, -1); child != -1;
            child = EngineHost.Engine.GetInstanceChildNext(Instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            EngineHost.Engine.SetUserObject(child, owner);
        }
        InOwnerPartList = true;
        return true;
    }

    public override GameObject? Disconnect(AttachedEquip? equipment, bool explode)
    {
        GameObject? @object = null;
        GameObject? owner = (GameObject?)EngineHost.Engine.GetUserObject(Instance);
        if (owner == null)
        {
            EngineHost.Engine.DestroyInstance(Instance);
        }
        else if (explode)
        {
            int found = owner.Parts.FindIndex(entry => entry.Part == PartId);
            if (found >= 0)
            {
                owner.Parts.RemoveAt(found);
            }
            EngineHost.Engine.DestroyJoint(EngineHost.Engine.GetInstanceParent(Instance), Instance);
            @object = GameObject.Alloc(GameObject.Class.EquipmentObject);
            @object!.Open(equipment!.GetArchetype());
            EngineHost.Engine.SetInstanceHandler(Instance, @object);

            PhysicsSystem.CreateParameters parameters = new();
            parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(equipment.GetOwner()!.Id);
            parameters.Unmovable = false;
            parameters.AnimTechnique = GameObject.AnimAttached;
            parameters.System = owner.System;
            parameters.Mass = equipment.GetArchetype()!.Mass;
            if (equipment.GetArchetype()!.HasRotationInertia)
            {
                parameters.HasInertia = true;
                parameters.MomentOfInertia = equipment.GetArchetype()!.RotationInertia;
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
            PhysicsSystem.DestroyPart(GetRootIndex());
        }
        Instance = -1;
        PartId = 0;
        InOwnerPartList = false;
        return @object;
    }
}
