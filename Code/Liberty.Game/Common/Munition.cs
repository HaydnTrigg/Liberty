namespace Liberty.Game.Common;

public abstract class Munition : Projectile
{
    public Munition(GameObject.Class objectClass) : base(objectClass)
    {
    }

    public Archetype.Munition? MunitionArchetype()
    {
        return (Archetype.Munition?)archetype;
    }

    public new static Munition? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.MunitionMask) == GameObject.Class.MunitionMask ? (Munition)@object : null;
    }

    public new static Munition? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }
}
