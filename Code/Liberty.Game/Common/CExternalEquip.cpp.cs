
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CExternalEquip_cpp;

public partial class CExternalEquip
{
    public CExternalEquip(uint type, CEqObj? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        parent_connector = -1;
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public static CExternalEquip? cast(CEquip? equip)
    {
        if (equip != null && (equip.GetType() & EXTERNAL_TYPES) != 0)
        {
            return (CExternalEquip)equip;
        }
        return null;
    }

    public override bool Update(float delta, uint flags)
    {
        return base.Update(delta, flags);
    }

    public override bool GetEquipDesc(EquipDesc desc)
    {
        bool result = base.GetEquipDesc(desc);
        desc.set_hardpoint(parent_hp_name);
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
        parent_hp_name.value = StringAlloc(hardpoint, false);
        parent_connector = GetParentConnector(true);
        if (parent_connector == -1)
        {
            Disconnect();
            return false;
        }
        return true;
    }

    protected virtual void Disconnect()
    {
        parent_connector = -1;
    }

    public override void Destroy()
    {
        base.Destroy();
        Disconnect();
    }

    public override bool GetConnectionPosition(ref Vector position, ref Matrix3 orientation)
    {
        if (!IsConnected())
        {
            return false;
        }
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        if (!GetHardPointInfo(ref info))
        {
            return false;
        }
        Transform parent = DALib.Engine.GetTransform(parent_connector);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref position))
        {
            position = parent * info.Point;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref orientation))
        {
            orientation = parent.Orientation * info.Orientation;
        }
        return true;
    }

    public virtual int GetParentConnector(bool find)
    {
        if (find)
        {
            int connector = -1;
            if (!FindHardpoint(owner!.get_index(), parent_hp_name.get_string(), ref connector))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: CExternalEquip: Object (%s) missing hardpoint (%s) for item (%s)\n",
                    "Common/CExternalEquip.cpp", 135, owner.eqobjarch()!.archID.get_string(), parent_hp_name.get_string(), archetype!.archID.get_string());
            }
            return connector;
        }
        return parent_connector;
    }

    public virtual bool GetHardPointInfo(ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        if (GetParentConnector(false) == -1)
        {
            return false;
        }
        int parent = DALib.Engine.GetInstanceArchetype(GetParentConnector(false));
        global::Liberty.Engine.Scene.HardpointInfo retrieved;
        bool result = DALib.Hardpoint.RetrieveHardpointInfo(parent, global::Liberty.Engine.Scene.PartName.Of(parent_hp_name.value), out retrieved);
        if (result)
        {
            info = retrieved;
        }
        DALib.Engine.ReleaseArchetype(parent);
        return result;
    }

    public virtual bool GetVelocity(ref Vector velocity)
    {
        velocity = default;
        if (IsConnected())
        {
            velocity = owner!.get_velocity();
        }
        return false;
    }

    public virtual bool GetCenterOfMass(ref Vector center)
    {
        center = default;
        if (IsConnected())
        {
            center = DALib.Engine.GetPosition(GetParentConnector(false));
        }
        return false;
    }
}

public partial class CEAttachedFX
{
    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.AttachedFXEquip? FXArch()
    {
        return (Archetype.AttachedFXEquip?)archetype;
    }

    public override void NotifyArchGroupDestroyed(ushort group)
    {
        if (is_under_group(this, owner, parent_connector, group))
        {
            Disconnect();
            Notify(INotify.Event.EQUIP_DISCONNECTING, (long)id);
        }
    }

    public new static CEAttachedFX? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == ATTACHED_FX_TYPE)
        {
            return (CEAttachedFX)equip;
        }
        return null;
    }
}

public partial class CELightEquip
{
    public CELightEquip(CEqObj? owner, ushort id, Archetype.Light? archetype, bool temporary) : base(LIGHT_TYPE, owner, id, archetype, temporary)
    {
        if (archetype!.alwaysOn)
        {
            base.Activate(true);
        }
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.Light? LightArch()
    {
        return (Archetype.Light?)archetype;
    }

    public override void NotifyArchGroupDestroyed(ushort group)
    {
        if (is_under_group(this, owner, parent_connector, group))
        {
            Disconnect();
            Notify(INotify.Event.EQUIP_DISCONNECTING, (long)id);
        }
    }

    public new static CELightEquip? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == LIGHT_TYPE)
        {
            return (CELightEquip)equip;
        }
        return null;
    }
}

internal static partial class CExternalEquip_cpp
{
    internal static bool is_under_group(CExternalEquip? equipment, CEqObj? owner, int connector, ushort group)
    {
        if (!equipment!.IsConnected())
        {
            return false;
        }
        int instance = owner!.sub_obj_id_to_inst(group);
        return instance != -1 && IsDescendant(instance, connector);
    }
}
