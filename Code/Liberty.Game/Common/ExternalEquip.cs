using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class ExternalEquip : Equip
{
    public virtual CacheString GetParentHardpointName()
    {
        return ParentHardpointName;
    }

    protected CacheString ParentHardpointName = new();
    protected EngineInstance? ParentConnector;

    public ExternalEquip(EquipType type, EquippedObject owner, ushort id, Archetype.Equipment archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public static ExternalEquip? Cast(Equip? equip)
    {
        if (equip != null && (equip.GetType() & EquipType.External) != 0)
        {
            return (ExternalEquip)equip;
        }
        return null;
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        return base.Update(delta, level);
    }

    public override bool GetEquipmentItem(EquipmentItem item)
    {
        bool result = base.GetEquipmentItem(item);
        item.SetHardpoint(ParentHardpointName);
        return result;
    }

    public override bool IsDestroyed()
    {
        if (IsConnected())
        {
            return base.IsDestroyed();
        }
        return true;
    }

    public virtual bool IsConnected()
    {
        return GetParentConnector(false) != null;
    }

    public virtual bool Connect(string hardpoint)
    {
        ParentHardpointName.Value = StringCache.Allocate(hardpoint, false);
        ParentConnector = GetParentConnector(true);
        if (ParentConnector == null)
        {
            Disconnect();
            return false;
        }
        return true;
    }

    protected virtual void Disconnect()
    {
        ParentConnector = null;
    }

    public override void Destroy()
    {
        base.Destroy();
        Disconnect();
    }

    public override void GetConnectionPosition(ref Vector position, ref Matrix3 orientation)
    {
        if (!IsConnected())
        {
            return;
        }
        HardpointInfo hardpointInfo = default;
        if (!GetHardpointInfo(ref hardpointInfo))
        {
            return;
        }
        Transform parent = ParentConnector?.Transform ?? Transform.Identity;
        position = parent * hardpointInfo.Point;
        orientation = parent.Orientation * hardpointInfo.Orientation;
    }

    public virtual EngineInstance? GetParentConnector(bool find)
    {
        if (find)
        {
            EngineInstance? connector = null;
            if (!Hierarchy.FindHardpoint(Owner.Instance, ParentHardpointName.GetString(), ref connector))
            {
                Log.Warning($"ExternalEquip: Object ({Owner.EquippedArchetype().Nickname.GetString()}) missing hardpoint ({ParentHardpointName.GetString()}) for item ({archetype.Nickname.GetString()})");
            }
            return connector;
        }
        return ParentConnector;
    }

    public virtual bool GetHardpointInfo(ref HardpointInfo hardpointInfo)
    {
        EngineInstance? parent = GetParentConnector(false);
        if (parent == null)
        {
            return false;
        }
        HardpointInfo retrieved;
        bool result = parent.Archetype.TryGetHardpoint(PartName.FromName(ParentHardpointName.Value), out retrieved);
        if (result)
        {
            hardpointInfo = retrieved;
        }
        return result;
    }

    public virtual bool GetVelocity(ref Vector velocity)
    {
        velocity = default;
        if (IsConnected())
        {
            velocity = Owner.GetVelocity();
        }
        return false;
    }

    public virtual bool GetCenterOfMass(ref Vector center)
    {
        center = default;
        if (IsConnected())
        {
            center = GetParentConnector(false)?.Position ?? default;
        }
        return false;
    }

    internal static bool IsUnderCollisionGroup(ExternalEquip equipment, EquippedObject owner, EngineInstance? connector, ushort group)
    {
        if (!equipment.IsConnected())
        {
            return false;
        }
        EngineInstance? instance = owner.SubObjectIdToInstance(group);
        return instance != null && Hierarchy.IsDescendant(instance, connector);
    }
}
