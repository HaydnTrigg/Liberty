
namespace Liberty.Game.Common;

public partial class EquipStatus
{
    public EquipStatus()
    {
        active = false;
        destroyed = false;
        disabled = false;
        flags = 0;
    }

    private byte bitfield0;
    public bool active { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool destroyed { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
    public bool disabled { get => ((bitfield0 >> 2) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | ((value ? 1 : 0) << 2)); }
    private uint bitfield1;
    public uint flags { get => (uint)((bitfield1 >> 0) & 0x1FFFFFFFu); set => bitfield1 = (uint)((bitfield1 & ~(0x1FFFFFFFu << 0)) | (((uint)value & 0x1FFFFFFFu) << 0)); }
}

public partial class CEquip
{
    public const uint LIGHT_TYPE = 0x00000001;
    public const uint ATTACHED_FX_TYPE = 0x00000002;
    public const uint MINE_DROPPER_TYPE = 0x00000020;
    public const uint COUNTERMEASURE_DROPPER_TYPE = 0x00000040;
    public const uint GUN_TYPE = 0x00000080;
    public const uint SHIELD_TYPE = 0x00000100;
    public const uint SHIELD_GENERATOR_TYPE = 0x00000200;
    public const uint THRUSTER_TYPE = 0x00000400;
    public const uint CARGO_POD_TYPE = 0x00000800;
    public const uint CLOAKING_DEVICE_TYPE = 0x00001000;
    public const uint CARGO_TYPE = 0x00010000;
    public const uint ENGINE_TYPE = 0x00020000;
    public const uint POWER_TYPE = 0x00040000;
    public const uint SCANNER_TYPE = 0x00080000;
    public const uint TRACTOR_TYPE = 0x00100000;
    public const uint REPAIR_DROID_TYPE = 0x00200000;
    public const uint INTERNAL_FX_TYPE = 0x00400000;
    public const uint TRADE_LANE_EQUIP_TYPE = 0x00800000;
    public const uint ARMOR_TYPE = 0x01000000;
    public const uint LAUNCHER_TYPES = 0x000000E0;
    public const uint ATTACHED_TYPES = 0x00001FE0;
    public const uint EXTERNAL_TYPES = 0x00001FE3;
    public const uint INTERNAL_TYPES = 0x01FF0000;
    public const uint PASSIVE_TYPES = 0x00C10003;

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

    public new uint GetType()
    {
        return type;
    }

    protected CEqObj? owner;
    protected ushort id;
    protected Archetype.Equipment? archetype;
    protected bool active;
    protected bool destroyed;
    protected bool temporary;
    protected uint type;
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
