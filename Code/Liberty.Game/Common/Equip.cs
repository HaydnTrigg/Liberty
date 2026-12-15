using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class Equip
{
    public ushort GetId()
    {
        return Id;
    }

    public virtual bool IsActive()
    {
        return Active;
    }

    public virtual bool IsDestroyed()
    {
        return Destroyed;
    }

    public virtual bool IsFunctioning()
    {
        return IsActive() && !IsDisabled() && !IsDestroyed();
    }

    public virtual bool IsTemporary()
    {
        return Temporary;
    }

    public Archetype.Equipment GetArchetype()
    {
        return archetype;
    }

    public EquippedObject GetOwner()
    {
        return Owner;
    }

    public new EquipType GetType()
    {
        return Type;
    }

    protected EquippedObject Owner;
    protected ushort Id;
    protected Archetype.Equipment archetype;
    protected bool Active;
    protected bool Destroyed;
    protected bool Temporary;
    protected EquipType Type;
    protected INotify? ServerEquip;
    protected INotify? ClientEquip;

    public Equip(EquipType type, EquippedObject owner, ushort id, Archetype.Equipment archetype, bool temporary)
    {
        this.Owner = owner;
        this.Id = id;
        this.archetype = archetype;
        Active = false;
        Destroyed = false;
        this.Temporary = temporary;
        this.Type = type;
        ServerEquip = null;
        ClientEquip = null;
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
        if (Owner is Solar)
        {
            return false;
        }
        return IsDestroyed();
    }

    public virtual void NotifyCollisionGroupDestroyed(ushort group)
    {
    }

    public virtual bool IsLootable()
    {
        if (archetype.Lootable)
        {
            return GoodList.GetGoodId(archetype.GetId()) != GoodId.None;
        }
        return false;
    }

    public virtual bool Update(float delta, UpdateLevel level)
    {
        return !IsDestroyed();
    }

    public virtual bool GetEquipmentItem(EquipmentItem item)
    {
        if (IsDestroyed())
        {
            return false;
        }
        item.SetId(Id);
        item.SetStatus(GetRelativeHealth());
        item.SetArchetypeId(archetype.GetId());
        item.SetCount(1);
        item.SetEquipped(true);
        item.SetTemporary(Temporary);
        return true;
    }

    public virtual void GetStatus(EquipStatus status)
    {
        status.Destroyed = IsDestroyed();
        status.Active = IsActive();
        status.Disabled = IsDisabled();
    }

    public virtual bool Activate(bool activate)
    {
        if (activate)
        {
            if (!Active)
            {
                Notify(new EquipActivatedNotification());
            }
            Active = true;
        }
        else
        {
            if (Active)
            {
                Notify(new EquipDeactivatedNotification());
            }
            Active = false;
        }
        return IsActive();
    }

    public virtual void Destroy()
    {
        Destroyed = true;
        Notify(new EquipDisconnectingNotification());
    }

    public virtual float GetMaxHitPoints()
    {
        return archetype.HitPoints;
    }

    public virtual float GetHitPoints()
    {
        return GetMaxHitPoints();
    }

    public virtual void SetHitPoints(float hitPoints)
    {
    }

    public virtual float GetRelativeHealth()
    {
        float maxHitPoints = GetMaxHitPoints();
        if (maxHitPoints != 0.0f)
        {
            return GetHitPoints() / maxHitPoints;
        }
        return 0.0f;
    }

    public virtual void GetConnectionPosition(ref Vector position, ref Matrix3 orientation)
    {
    }

    public void GetConnectionPosition(ref Vector position)
    {
        Matrix3 orientation = default;
        GetConnectionPosition(ref position, ref orientation);
    }

    public virtual void EnableController()
    {
    }

    public virtual void DisableController()
    {
    }

    public virtual bool IsControllerEnabled()
    {
        return false;
    }

    public void ConnectServerEquip(INotify? notify)
    {
        ServerEquip = notify;
    }

    public void ConnectClientEquip(INotify? notify)
    {
        ClientEquip = notify;
    }

    public void NotifyDisconnecting(INotify? notify)
    {
        if (ServerEquip == notify)
        {
            ServerEquip = null;
        }
        else if (ClientEquip == notify)
        {
            ClientEquip = null;
        }
    }

    public void Notify(Notification notification)
    {
        if (ServerEquip != null)
        {
            ServerEquip.Notify(notification);
        }
        if (ClientEquip != null)
        {
            ClientEquip.Notify(notification);
        }
    }

    public string IdentifyEquipment()
    {
        return $"ID(0x{Owner.GetId():X}) EQ_ID(0x{GetId():X}) EQ_ARCH({archetype.Nickname.GetString()})";
    }
}
