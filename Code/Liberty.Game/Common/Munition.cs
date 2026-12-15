namespace Liberty.Game.Common;

public abstract class Munition : Projectile
{
    public Munition(GameObject.Class objectClass) : base(objectClass)
    {
    }

    public Archetype.Munition MunitionArchetype()
    {
        return (Archetype.Munition)GetArchetype();
    }

    public new static Munition? Cast(GameObject? @object)
    {
        return @object as Munition;
    }

    public new static Munition? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }
}
