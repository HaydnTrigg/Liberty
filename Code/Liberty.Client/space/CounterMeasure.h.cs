
namespace Liberty.Client;

public partial class CounterMeasure : Projectile
{
    public CounterMeasure() : base((uint)OBJDB_COUNTERMEASURE)
    {
    }

    public override void hit_by_munition(CollisionInfo info, ushort subObj, GameObject? munition)
    {
    }
}
