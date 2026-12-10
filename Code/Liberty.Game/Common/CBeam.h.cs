
namespace Liberty.Game.Common;

public partial class CBeam : CMunition
{
    public new static CBeam? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CBEAM_OBJECT) == CObject.Class.CBEAM_OBJECT ? (CBeam)@object : null;
    }

    public new static CBeam? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public ref readonly Vector get_last_pos()
    {
        if (moved)
        {
            return ref lastPosition;
        }

        return ref get_position();
    }

    public new Archetype.Munition? munitionarch()
    {
        return (Archetype.Munition?)archetype;
    }

    public void set_velocity(in Vector v)
    {
        velocity = v;
    }

    public string? get_collision_group()
    {
        return collisionGroup;
    }

    public string collisionGroup { get; set => field = Text.Fit(value, 7); } = "";
    public Vector velocity;
    public Vector startPosition;
    public Vector lastPosition;
    public bool moved;
}
