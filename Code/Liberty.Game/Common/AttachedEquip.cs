using System;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;
using Liberty.Platform;

namespace Liberty.Game.Common;

public class AttachedEquip : ExternalEquip
{
    protected EquipmentAttachment? Attachment;

    protected EquipmentAttachment RequiredAttachment => Attachment ?? throw new InvalidOperationException("The equipment is not connected.");
    protected GameObject? DebrisObject;
    protected float HitPoints;
    protected DamageEntry.SubObjectFate Fate;
    protected bool SphereCached;
    protected float SphereRadius;
    protected Vector SphereCenter;

    public AttachedEquip(EquipType type, EquippedObject owner, ushort id, Archetype.Equipment archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        Fate = DamageEntry.SubObjectFate.Destroyed;
        this.archetype.Load();
        HitPoints = base.GetMaxHitPoints();
    }

    protected override void Destruct()
    {
        if (DebrisObject != null)
        {
            Log.Warning("Deleting equipment with un-retrieved debris object!");
            DebrisObject.Release();
            DebrisObject = null;
        }
        Attachment?.Delete();
        archetype.Release();
        base.Destruct();
    }

    public new static AttachedEquip? Cast(Equip? equip)
    {
        if (equip != null && (equip.GetType() & EquipType.Attached) != 0)
        {
            return (AttachedEquip)equip;
        }
        return null;
    }

    public Archetype.AttachedEquipment AttachedEquipmentArchetype()
    {
        return (Archetype.AttachedEquipment)archetype;
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (IsDestroyed() && DebrisObject != null)
        {
            return true;
        }
        return base.Update(delta, level);
    }

    public override float GetHitPoints()
    {
        return HitPoints;
    }

    public override void SetHitPoints(float hitPoints)
    {
        HitPoints = hitPoints;
        base.SetHitPoints(hitPoints);
    }

    public virtual void SetFate(DamageEntry.SubObjectFate fate)
    {
        Fate = fate;
    }

    public override bool IsConnected()
    {
        if (base.IsConnected() && Attachment != null)
        {
            return Attachment.GetRootInstance() != null;
        }
        return false;
    }

    public override bool Connect(string hardpoint)
    {
        bool result = base.Connect(hardpoint);
        if (result)
        {
            uint crc = DacomCrc.Compute(hardpoint);
            GameObject parent = Hierarchy.RequireObject(ParentConnector);
            PhysicsArchetype.Part? part = parent.SurfaceExtents;
            if (part != null && part.Hardpoints.Contains(crc))
            {
                Attachment = new NonPhysicalAttachment();
            }
            else
            {
                Attachment = new PhysicalAttachment();
            }
            result = Attachment.Connect(this);
        }
        return result;
    }

    protected override void Disconnect()
    {
        if (IsConnected())
        {
            if (Fate == DamageEntry.SubObjectFate.Debris)
            {
                Vector parentImpulse = default;
                Vector childImpulse = default;
                Vector point = default;
                ExplosiveImpulses.Compute(GetRootInstance(), ref parentImpulse, ref childImpulse, ref point);
                parentImpulse *= AttachedEquipmentArchetype().ParentImpulse;
                childImpulse *= AttachedEquipmentArchetype().ChildImpulse;
                DebrisObject = RequiredAttachment.Disconnect(this, true);
                if (DebrisObject != null)
                {
                    DebrisObject.AddImpulse(childImpulse, point);
                    Owner.Notify(new EquipDebrisNotification(this));
                }
                Owner.AddImpulse(parentImpulse, point);
            }
            else if (Fate != DamageEntry.SubObjectFate.Destroyed)
            {
                Owner.Notify(new EquipDetachedNotification(this));
                RequiredAttachment.Disconnect(this, false);
                if (Fate != DamageEntry.SubObjectFate.Disappear && Fate != DamageEntry.SubObjectFate.Loot)
                {
                    Log.Warning("Disconnecting equipment with an unknown fate, using Disappear");
                }
            }
            RequiredAttachment.Delete();
            Attachment = null;
        }
        base.Disconnect();
    }

    public override bool GetVelocity(ref Vector velocity)
    {
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        if (IsConnected())
        {
            GameObject? @object = RequiredAttachment.GetPhysicsOwner();
            if (@object != null)
            {
                velocity = @object.GetVelocity();
                return true;
            }
        }
        return false;
    }

    public override bool GetCenterOfMass(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);
        if (!IsConnected())
        {
            return false;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            ComputeBoundingSphere(ref SphereRadius, ref SphereCenter);
        }
        center = (RequiredAttachment.GetRootInstance()?.Transform ?? Transform.Identity) * SphereCenter;
        return true;
    }

    public virtual void GetRadius(ref float radius)
    {
        if (!IsConnected())
        {
            return;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            ComputeBoundingSphere(ref SphereRadius, ref SphereCenter);
        }
        radius = SphereRadius;
    }

    public virtual bool IsInstanceOnEquipment(EngineInstance? instance)
    {
        if (instance == null)
        {
            return false;
        }
        return instance == GetRootInstance() || Hierarchy.IsDescendant(GetRootInstance(), instance);
    }

    public virtual EngineInstance? GetRootInstance()
    {
        if (IsConnected())
        {
            return RequiredAttachment.GetRootInstance();
        }
        return null;
    }

    public GameObject? GetPhysicsOwner()
    {
        if (IsConnected())
        {
            return RequiredAttachment.GetPhysicsOwner();
        }
        return null;
    }

    public GameObject? RetrieveDebrisObject()
    {
        GameObject? @object = DebrisObject;
        DebrisObject = null;
        return @object;
    }

    protected virtual void ComputeBoundingSphere(ref float radius, ref Vector center)
    {
        EngineInstance? root = GetRootInstance();
        if (root == null)
        {
            radius = -1.0f;
            center = default;
            return;
        }
        root.GetBoundingSphere(out radius, out center);
    }

    internal static JointInfo? ConnectHardpoints(EngineInstance? parent, string? parentHardpoint, EngineInstance? child, string? childHardpoint)
    {
        JointInfo? joint = null;
        HardpointInfo parentInfo;
        if (parent != null &&
            parent.Archetype.TryGetHardpoint(PartName.FromName(parentHardpoint), out parentInfo))
        {
            HardpointInfo childInfo;
            if (child != null &&
                child.Archetype.TryGetHardpoint(PartName.FromName(childHardpoint), out childInfo))
            {
                if (childInfo.Type == JointType.Revolute && parentInfo.Type == JointType.Revolute)
                {
                    JointInfo revoluteJoint = new JointInfo { Type = JointType.Revolute };
                    revoluteJoint.ParentPoint = parentInfo.Point;
                    revoluteJoint.ChildPoint = childInfo.Point;
                    revoluteJoint.RelativeOrientation = parentInfo.Orientation * childInfo.Orientation;
                    revoluteJoint.Axis = revoluteJoint.RelativeOrientation * childInfo.Axis;

                    float parentRange = parentInfo.Max - parentInfo.Min;
                    if (parentRange >= 2 * MathConstants.Pi)
                    {
                        parentInfo.Min = -MathConstants.Pi;
                        parentInfo.Max = MathConstants.Pi;
                    }
                    else
                    {
                        while (parentRange < 0.0)
                        {
                            parentRange = (float)(parentRange + 2.0 * MathConstants.Pi);
                        }
                    }

                    float childRange = childInfo.Max - childInfo.Min;
                    if (childRange >= 2 * MathConstants.Pi)
                    {
                        childInfo.Min = -MathConstants.Pi;
                        childInfo.Max = MathConstants.Pi;
                    }
                    else
                    {
                        while (childRange < 0.0)
                        {
                            childRange = (float)(childRange + 2.0 * MathConstants.Pi);
                        }
                    }

                    if (parentRange < childRange)
                    {
                        revoluteJoint.Min0 = parentInfo.Min;
                        revoluteJoint.Max0 = parentInfo.Max;
                    }
                    else
                    {
                        revoluteJoint.Min0 = childInfo.Min;
                        revoluteJoint.Max0 = childInfo.Max;
                    }
                    parent?.Attach(child, revoluteJoint);
                }
                else
                {
                    EngineHost.Engine.Hardpoints.Connect(parent, PartName.FromName(parentHardpoint), child, PartName.FromName(childHardpoint));
                }
                joint = child.JointInfo;
            }
        }
        return joint;
    }

    internal static void ReportConnectFailure(AttachedEquip equipment)
    {
        Log.Error($"AttachedEquip: Failed to connect {equipment.AttachedEquipmentArchetype().ChildHardpoint.Value} on {equipment.GetArchetype().ArchetypeFile.GetString()} to {equipment.GetParentHardpointName().Value} (Ignorable)");
    }

    internal static void ReportPhysicsFailure(AttachedEquip equipment)
    {
        Log.Error($"AttachedEquip: Failed to create physics for [{equipment.GetArchetype().Nickname.GetString()}]: {equipment.GetArchetype().ArchetypeFile.GetString()} (Ignorable)");
    }
}
