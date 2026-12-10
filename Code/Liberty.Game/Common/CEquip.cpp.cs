
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEquip_cpp;

public partial class CEquip
{
    public CEquip(uint type, CEqObj? owner, ushort id, Archetype.Equipment? archetype, bool temporary)
    {
        this.owner = owner;
        this.id = id;
        this.archetype = archetype;
        active = false;
        destroyed = false;
        this.temporary = temporary;
        this.type = type;
        server_equip = null;
        client_equip = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual bool IsDisabled()
    {
        return false;
    }

    public virtual bool CanDelete()
    {
        if (owner != null && (owner.objectClass & CObject.Class.CSOLAR_OBJECT) == CObject.Class.CSOLAR_OBJECT)
        {
            return false;
        }
        return IsDestroyed();
    }

    public virtual void NotifyArchGroupDestroyed(ushort arg0)
    {
    }

    public virtual bool IsLootable()
    {
        if (archetype!.lootable)
        {
            return Arch2Good(archetype.archID.id) != 0;
        }
        return false;
    }

    public virtual bool Update(float arg0, uint arg1)
    {
        return !IsDestroyed();
    }

    public virtual bool GetEquipDesc(EquipDesc desc)
    {
        if (IsDestroyed())
        {
            return false;
        }
        desc.set_id(id);
        desc.set_status(GetRelativeHealth());
        desc.set_arch_id(archetype!.archID.id);
        desc.set_count(1);
        desc.set_equipped(true);
        desc.set_temporary(temporary);
        return true;
    }

    public virtual void GetStatus(EquipStatus status)
    {
        status.destroyed = IsDestroyed();
        status.active = IsActive();
        status.disabled = IsDisabled();
    }

    public virtual bool Activate(bool on)
    {
        if (on)
        {
            if (!active)
            {
                Notify(INotify.Event.EQUIP_ACTIVATED, null);
            }
            active = true;
        }
        else
        {
            if (active)
            {
                Notify(INotify.Event.EQUIP_DEACTIVATED, null);
            }
            active = false;
        }
        return IsActive();
    }

    public virtual void Destroy()
    {
        destroyed = true;
        Notify(INotify.Event.EQUIP_DISCONNECTING, (long)GetID());
    }

    public virtual float GetMaxHitPoints()
    {
        return archetype!.hitPoints;
    }

    public virtual float GetHitPoints()
    {
        return GetMaxHitPoints();
    }

    public virtual void SetHitPoints(float arg0)
    {
    }

    public virtual float GetRelativeHealth()
    {
        float max_hit_points = GetMaxHitPoints();
        if (max_hit_points != 0.0f)
        {
            return GetHitPoints() / max_hit_points;
        }
        return 0.0f;
    }

    public virtual bool GetConnectionPosition(ref Vector arg0, ref Matrix3 arg1)
    {
        return false;
    }

    public virtual bool EnableController()
    {
        return false;
    }

    public virtual bool DisableController()
    {
        return false;
    }

    public virtual bool IsControllerEnabled()
    {
        return false;
    }

    public void ConnectServerEquip(INotify? notify)
    {
        server_equip = notify;
    }

    public void ConnectClientEquip(INotify? notify)
    {
        client_equip = notify;
    }

    public void NotifyDisconnecting(INotify? notify)
    {
        if (server_equip == notify)
        {
            server_equip = null;
        }
        else if (client_equip == notify)
        {
            client_equip = null;
        }
    }

    public void Notify(INotify.Event @event, object? data)
    {
        if (server_equip != null)
        {
            server_equip.notify(@event, data);
        }
        if (client_equip != null)
        {
            client_equip.notify(@event, data);
        }
    }

    private static string IdentifyEquipment_buffer = "";

    public string? IdentifyEquipment()
    {
        IdentifyEquipment_buffer = Text.Fit(CFormat.Sprintf("ID(0x%X) EQ_ID(0x%X) EQ_ARCH(%s)", owner!.get_id(), (int)GetID(), archetype!.archID.get_string()), 64 - 1);
        return IdentifyEquipment_buffer;
    }
}

public partial interface CPhysControllerEquip
{
    bool ControlObject(CObject? @object)
    {
        return ControlObject(this, @object);
    }

    static bool ControlObject(CPhysControllerEquip self, CObject? @object)
    {
        if (!self.enabled)
        {
            self.enabled = true;
            PhySys.Controller.Register(self, @object);
            self.wakeup();
        }
        return self.enabled;
    }

    bool DisableController()
    {
        return DisableController(this);
    }

    static bool DisableController(CPhysControllerEquip self)
    {
        if (self.enabled)
        {
            self.enabled = false;
            PhySys.Controller.UnRegister(self);
        }
        return self.enabled;
    }
}

internal static partial class CEquip_cpp
{
}
