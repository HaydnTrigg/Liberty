
namespace Liberty.Client;

public abstract partial class Projectile : Simple
{
    public override void hit_by_object(CollisionInfo info, ushort subObj, GameObject? other, ushort otherSubObj)
    {
    }

    public void start_const_effect(Archetype_Client.CliProj? cli)
    {
        Transform transform = get_const_effect_transform();
        int index = get_index();
        if (!cli!.constEffect.IsEmpty())
        {
            basicEffectFactory.create(EffectArch_Find(cli.constEffect.id), this, index, transform, constEffect);
        }
    }

    public float constEffectDelay;
    public EffectInstance constEffect = new();
}
