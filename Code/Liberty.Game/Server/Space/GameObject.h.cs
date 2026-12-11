
namespace Liberty.Game.Server;

public partial struct DamageHit
{
    public uint attackerID;
    public ushort subObj;
    public float damage;
}

public partial class MunitionImpact
{
    public MunitionImpact()
    {
        attackerID = 0;
        munition = null;
        subObj = SUBOBJ_ID_NONE;
    }

    public uint attackerID;
    public Archetype.Munition? munition;
    public ushort subObj;
}

public partial class ExplosionDamageEvent
{
    public ExplosionDamageEvent()
    {
        projectileID = 0;
        attackerID = 0;
        cause = DC_EXPLOSION;
        explosion = null;
        collisionGroup = null;
    }

    public uint projectileID;
    public uint attackerID;
    public DamageCause cause;
    public Vector position;
    public Archetype.Explosion? explosion;
    public string? collisionGroup;
}

public partial class ObjCollision
{
    public GameObject? other;
    public ushort otherSubObj;
}

public partial struct Invulnerability
{
    public uint id;
    public bool invulnerable;
    public bool playerProof;
    public float maxHitPtsLoss;
}

public abstract partial class GameObject : IObjInspectImpl
{
    public abstract void instantiate_cobject(Archetype.Root? archetype);

    public abstract void set_cobject(uint id);

    public virtual bool in_damage_callback()
    {
        return damageCallback;
    }

    public virtual bool is_player_proof()
    {
        return playerProof;
    }

    public virtual bool is_invulnerable()
    {
        return invulnerable;
    }

    public virtual float get_max_hit_pts_loss()
    {
        return maxHitPtsLoss;
    }

    public CSimple? csimple()
    {
        return CObjectCast<CSimple>(CBase_state.cobj);
    }

    public StarSystem? get_system()
    {
        return starSystem;
    }

    public global::System.Collections.Generic.List<uint> flaggedFor = new();
    public double lastDamageTime;
    public StarSystem? starSystem;
    public global::System.Collections.Generic.List<Invulnerability> invulnerabilities = new();
    public bool invulnerable;
    public bool playerProof;
    public float maxHitPtsLoss;
    public bool dead;
    public bool damageCallback;
    public DamageList pendingDamage = new();
}
