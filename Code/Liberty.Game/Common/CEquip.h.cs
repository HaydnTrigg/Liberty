
namespace Liberty.Game.Common;

[global::System.Flags]
public enum LauncherStatus : uint
{
    NONE = 0,
    REFIRE_READY = 0x2,
    NO_AMMO = 0x4,
    POWERED = 0x8,
}

[global::System.Flags]
public enum EquipType : uint
{
    NONE = 0,
    LIGHT = 0x00000001,
    ATTACHED_FX = 0x00000002,
    MINE_DROPPER = 0x00000020,
    COUNTERMEASURE_DROPPER = 0x00000040,
    GUN = 0x00000080,
    SHIELD = 0x00000100,
    SHIELD_GENERATOR = 0x00000200,
    THRUSTER = 0x00000400,
    CARGO_POD = 0x00000800,
    CLOAKING_DEVICE = 0x00001000,
    CARGO = 0x00010000,
    ENGINE = 0x00020000,
    POWER = 0x00040000,
    SCANNER = 0x00080000,
    TRACTOR = 0x00100000,
    REPAIR_DROID = 0x00200000,
    INTERNAL_FX = 0x00400000,
    TRADE_LANE_EQUIP = 0x00800000,
    ARMOR = 0x01000000,
    LAUNCHERS = 0x000000E0,
    ATTACHED = 0x00001FE0,
    EXTERNAL = 0x00001FE3,
    INTERNAL = 0x01FF0000,
    PASSIVE = 0x00C10003,
    ALL = 0xFFFFFFFF,
}

public partial class EquipStatus
{
    public bool active;
    public bool destroyed;
    public bool disabled;
    public LauncherStatus flags;
}

public partial class CEquip
{

    public ushort GetID()
    {
        return id;
    }

    public virtual bool IsActive()
    {
        return active;
    }

    public virtual bool IsDestroyed()
    {
        return destroyed;
    }

    public virtual bool IsFunctioning()
    {
        return IsActive() && !IsDisabled() && !IsDestroyed();
    }

    public virtual bool IsTemporary()
    {
        return temporary;
    }

    public Archetype.Equipment? EquipArch()
    {
        return archetype;
    }

    public CEqObj? GetOwner()
    {
        return owner;
    }

    public new EquipType GetType()
    {
        return type;
    }

    protected CEqObj? owner;
    protected ushort id;
    protected Archetype.Equipment? archetype;
    protected bool active;
    protected bool destroyed;
    protected bool temporary;
    protected EquipType type;
    protected INotify? server_equip;
    protected INotify? client_equip;

    protected CEquip()
    {
        owner = null;
        id = SUBOBJ_ID_NONE;
        archetype = null;
        active = false;
        temporary = false;
        type = 0;
        server_equip = null;
        client_equip = null;
    }
}
