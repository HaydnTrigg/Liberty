
namespace Liberty.Game.Common;

public abstract partial class CSimple : CObject, Watchable
{
    public partial class CreateParms
    {
        public CreateParms()
        {
            id = 0;
            objectDB = null;
            ownerPlayer = 0;
            hitPts = -1.0f;
            position = new Vector(0.0f, 0.0f, 0.0f);
            velocity = new Vector(0.0f, 0.0f, 0.0f);
            angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            flaggedFor = 0;
            orientation = Matrix3.Identity;
        }

        public uint id;
        public IObjDB? objectDB;
        public uint ownerPlayer;
        public float hitPts;
        public Vector position;
        public Matrix3 orientation;
        public Vector velocity;
        public Vector angularVelocity;
        public uint flaggedFor;
    }

    public ref readonly uint get_id()
    {
        return ref id;
    }

    public uint get_type()
    {
        return type;
    }

    public uint GetOwnerPlayer()
    {
        return ownerPlayer;
    }

    public virtual bool is_targetable()
    {
        return targetable;
    }

    public IObjDB? get_object_database()
    {
        return objectDB;
    }

    public abstract void init_physics(in Vector velocity, in Vector angular_velocity);

    public new static CSimple? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CSIMPLE_MASK) == CObject.Class.CSIMPLE_MASK ? (CSimple)@object : null;
    }

    public new static CSimple? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    private byte bitfield0;
    public bool targetable { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public Universe.IZone? currentDamageZone;
    public float zoneDamageScale;
    public IObjDB? objectDB;
    public uint id;
    public uint ownerPlayer;
    public float hitPoints;
    public StdSet<string?> damagedObjs = new();
    public Vector physicalCenter;
    public float physicalRadius;
    public uint type;

    public Watchable_State Watchable_state { get; } = new();
}
