
namespace Liberty.Client;

public abstract partial class Munition : Projectile
{
    public Munition(uint kind) : base(kind)
    {
    }
}

public partial class Beam : Munition
{
    public Beam() : base((uint)OBJDB_BEAM)
    {
        hitEffect = null;
    }

    public override ObjectType get_object_type()
    {
        return OBJ_BULLET;
    }

    public CBeam? cbeam()
    {
        return CBeam.cast(this);
    }

    public EffectInstance trail = new();
    public BeamEffect? hitEffect;
}

public partial class Guided : Munition
{
    public Guided() : base((uint)OBJDB_GUIDED)
    {
    }

    public override ObjectType get_object_type()
    {
        return OBJ_GUIDED;
    }

    public new Archetype_Client.CliMunition? cliarch()
    {
        return (Archetype_Client.CliMunition?)CProjectile.cast(((CBase)this).cobject())!.archetype!.cliObj;
    }

    public int engine_index()
    {
        return ((CBase)this).cobject()!.get_archetype()!.engineIndex;
    }
}
