using System;

namespace Liberty.Game.Common;

public class PhysicalAttachment : EquipmentAttachment
{
    public GameObject? Object;

    private GameObject RequiredObject => Object ?? throw new InvalidOperationException("The piece is not attached.");

    public PhysicalAttachment()
    {
        Object = null;
    }

    protected override void Destruct()
    {
        if (Object != null)
        {
            Object.Release();
        }
        base.Destruct();
    }

    public override int GetRootIndex()
    {
        if (Object != null)
        {
            return Object.GetIndex();
        }
        return -1;
    }

    public override GameObject? GetPhysicsOwner()
    {
        return Object;
    }

    public override void EnableCollisions(bool enable)
    {
        if (Object != null && PhysicsSystem.GetCollisionState(Object) != enable)
        {
            PhysicsSystem.SetCollisionState(Object, enable);
        }
    }

    public override bool Connect(AttachedEquip equipment)
    {
        EquippedObject? owner = equipment.GetOwner();
        Object = GameObject.Alloc(GameObject.Class.EquipmentObject);
        Object.Open(equipment.GetArchetype());
        equipment.GetArchetype().CreateInstance(Object);
        EngineHost.Engine.UpdateInstance(Object.GetIndex(), 0.0f);

        bool connected = false;
        if (AttachedEquip.ConnectHardpoints(equipment.GetParentConnector(false), equipment.GetParentHardpointName().GetString(), Object.GetIndex(),
            equipment.AttachedEquipmentArchetype().ChildHardpoint.GetString()) != null)
        {
            PhysicsSystem.CreateParameters parameters = new();
            parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(owner.Id);
            parameters.Unmovable = false;
            parameters.AnimTechnique = GameObject.AnimAttached;
            parameters.System = owner.System;
            parameters.CollisionState = false;
            PhysicsSystem.MakePhysical(Object, parameters);
            if (Object.Physical != null)
            {
                PhysicsSystem.Attach(owner, Object);
                Object.EnableCollisions(true);
                connected = true;
            }
            else
            {
                AttachedEquip.ReportPhysicsFailure(equipment);
            }
        }
        else
        {
            AttachedEquip.ReportConnectFailure(equipment);
        }

        if (connected)
        {
            Object.AddReference();
        }
        else
        {
            Object.Release();
            Object = null;
        }
        return connected;
    }

    public override GameObject? Disconnect(AttachedEquip equipment, bool explode)
    {
        GameObject? debris = null;
        if (explode)
        {
            PhysicsSystem.DetachParameters parameters = new();
            parameters.Mass = equipment.GetArchetype().Mass;
            if (equipment.GetArchetype().HasRotationInertia)
            {
                parameters.HasInertia = true;
                parameters.Inertia = equipment.GetArchetype().RotationInertia;
            }
            debris = PhysicsSystem.DetachPart(GetRootIndex(), parameters);
        }
        else
        {
            PhysicsSystem.DestroyPart(GetRootIndex());
        }
        RequiredObject.Release();
        Object = null;
        return debris;
    }
}
