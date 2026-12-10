global using static Liberty.Client.DestroyType;

namespace Liberty.Client;

public enum DestroyType
{
    VANISH = 0,
    FUSE = 1,
    TRACTORED = 2,
}

public partial class ObjectSound
{
    public uint attacker;
    public Sound.Source? source;
}

public partial class ObjectLod : IClone<ObjectLod>
{
    public ObjectLod()
    {
    }

    public ObjectLod(ushort visibility, short level)
    {
        this.visibility = visibility;
        this.level = level;
    }

    public ushort visibility;
    public short level;

    public ObjectLod Clone()
    {
        ObjectLod copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectLod other)
    {
        visibility = other.visibility;
        level = other.level;
    }
}

public partial class CollisionInfo
{
    public Vector position;
    public Vector normal;
    public Vector impulse;
}

public abstract partial class GameObject : IObjInspectImpl
{
    public Archetype_Client.CliRoot? cliarch()
    {
        if (CBase_state.cobj == null || CBase_state.cobj.get_archetype() == null)
        {
            return null;
        }
        return (Archetype_Client.CliRoot?)CBase_state.cobj.get_archetype()!.cliObj;
    }

    public uint owner_player()
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        return simple != null ? simple.GetOwnerPlayer() : Space_GetClientID();
    }

    public override uint get_id()
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        return simple != null ? simple.get_id() : 0;
    }

    public virtual bool is_fused()
    {
        return fused;
    }

    public virtual bool is_vanished()
    {
        return vanished_;
    }

    public virtual bool unknown160()
    {
        return unknown44_1;
    }

    public abstract bool find_cobject(uint id);

    public virtual INebula? get_zone(ref float immersion)
    {
        immersion = zoneImmersion;
        return zone;
    }

    public virtual void reset_zone()
    {
        zone = null;
        zoneImmersion = 0.0f;
        zoneTimer = 10.0f;
    }

    public GameObject? next;
    public GameObject? prev;
    public int kind;
    public ActionDB actions = new();
    public EffectList effects = new();
    public float zoneTimer;
    public INebula? zone;
    public float zoneImmersion;
    public Archetype.Explosion? explosion;
    private byte bitfield0;
    public bool vanished_ { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool unknown44_1 { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
    public bool fused { get => ((bitfield0 >> 2) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | ((value ? 1 : 0) << 2)); }
    public bool textLaidOut { get => ((bitfield0 >> 3) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 3)) | ((value ? 1 : 0) << 3)); }
    public TextBlock text = new();
    public int textScreenWidth;
    public StdVector<ObjectSound> sounds = new(() => new ObjectSound());
    public Effect?[] hitEffects = new Effect?[3];
    public uint attitude;
    public int attitudeCalls;
    public bool scanned;
}

public abstract partial class Simple : GameObject
{
    public abstract override void make_cobject(Archetype.Root? arch);

    public bool listed;
}
