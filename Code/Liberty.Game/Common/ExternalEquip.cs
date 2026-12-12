namespace Liberty.Game.Common;

public class ExternalEquip : Equip
{
    public virtual CacheString GetParentHardpointName()
    {
        return ParentHardpointName;
    }

    protected CacheString ParentHardpointName = new();
    protected int ParentConnector;

    public ExternalEquip(EquipType type, EquippedObject? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        ParentConnector = -1;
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

    public override bool Update(float delta, UpdateFlags flags)
    {
        return base.Update(delta, flags);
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
        return GetParentConnector(false) != -1;
    }

    public virtual bool Connect(string? hardpoint)
    {
        ParentHardpointName.Value = StringCache.Allocate(hardpoint, false);
        ParentConnector = GetParentConnector(true);
        if (ParentConnector == -1)
        {
            Disconnect();
            return false;
        }
        return true;
    }

    protected virtual void Disconnect()
    {
        ParentConnector = -1;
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
        global::Liberty.Engine.Scene.HardpointInfo hardpointInfo = default;
        if (!GetHardpointInfo(ref hardpointInfo))
        {
            return;
        }
        Transform parent = EngineHost.Engine.GetTransform(ParentConnector);
        position = parent * hardpointInfo.Point;
        orientation = parent.Orientation * hardpointInfo.Orientation;
    }

    public virtual int GetParentConnector(bool find)
    {
        if (find)
        {
            int connector = -1;
            if (!Hierarchy.FindHardpoint(Owner!.GetIndex(), ParentHardpointName.GetString(), ref connector))
            {
                GameLog.Warning($"ExternalEquip: Object ({Owner.EquippedArchetype()!.Nickname.GetString()}) missing hardpoint ({ParentHardpointName.GetString()}) for item ({archetype!.Nickname.GetString()})");
            }
            return connector;
        }
        return ParentConnector;
    }

    public virtual bool GetHardpointInfo(ref global::Liberty.Engine.Scene.HardpointInfo hardpointInfo)
    {
        if (GetParentConnector(false) == -1)
        {
            return false;
        }
        int parent = EngineHost.Engine.GetInstanceArchetype(GetParentConnector(false));
        global::Liberty.Engine.Scene.HardpointInfo retrieved;
        bool result = EngineHost.Hardpoint.RetrieveHardpointInfo(parent, global::Liberty.Engine.Scene.PartName.FromName(ParentHardpointName.Value), out retrieved);
        if (result)
        {
            hardpointInfo = retrieved;
        }
        EngineHost.Engine.ReleaseArchetype(parent);
        return result;
    }

    public virtual bool GetVelocity(ref Vector velocity)
    {
        velocity = default;
        if (IsConnected())
        {
            velocity = Owner!.GetVelocity();
        }
        return false;
    }

    public virtual bool GetCenterOfMass(ref Vector center)
    {
        center = default;
        if (IsConnected())
        {
            center = EngineHost.Engine.GetPosition(GetParentConnector(false));
        }
        return false;
    }

    internal static bool IsUnderCollisionGroup(ExternalEquip? equipment, EquippedObject? owner, int connector, ushort group)
    {
        if (!equipment!.IsConnected())
        {
            return false;
        }
        int instance = owner!.SubObjectIdToInstance(group);
        return instance != -1 && Hierarchy.IsDescendant(instance, connector);
    }
}
