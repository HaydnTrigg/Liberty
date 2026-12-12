using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public abstract class ClientProjectile : ClientSimple
{
    public override void HitByObject(CollisionContact collision, ushort subObject, ClientGameObject? other)
    {
    }

    public void StartConstantEffect(ArchetypeClient.Projectile? clientProjectile)
    {
        Transform transform = GetConstantEffectTransform();
        int index = GetIndex();
        if (!clientProjectile!.ConstantEffect.IsEmpty())
        {
            CreateEffectFactory.Basic.Create(EffectArchetype.Find(clientProjectile.ConstantEffect.Id), this, index, transform, ConstantEffect);
        }
    }

    public float ConstantEffectDelay;

    public EffectInstance ConstantEffect = new();

    public ClientProjectile(uint kind) : base(kind)
    {
        ConstantEffectDelay = -1.0f;
    }

    protected override void Destruct()
    {
        ConstantEffect.Release();

        ConstantEffect.Delete();
        base.Destruct();
    }

    public override void OnCreated()
    {
        base.OnCreated();

        ArchetypeClient.Projectile? clientProjectile = (ArchetypeClient.Projectile?)Projectile.Cast(((ICommonObjectLink)this).GetCommonObject())!.archetype!.ClientObject;
        if (!clientProjectile!.ConstantEffect.IsEmpty())
        {
            if (clientProjectile.ConstantEffectDelay == 0.0f)
            {
                StartConstantEffect(clientProjectile);
            }
            else
            {
                ConstantEffectDelay = clientProjectile.ConstantEffectDelay;
            }
        }
    }

    public override void Update(float deltaTime)
    {
        if (IsVanished())
        {
            return;
        }

        base.Update(deltaTime);
        if (ConstantEffectDelay >= 0.0f)
        {
            ConstantEffectDelay -= deltaTime;
            if (ConstantEffectDelay <= 0.0f)
            {
                ConstantEffectDelay = -1.0f;
                StartConstantEffect((ArchetypeClient.Projectile?)Projectile.Cast(((ICommonObjectLink)this).GetCommonObject())!.archetype!.ClientObject);
            }
        }
    }

    public override void Explode(Vector? position)
    {
        Effects.Remove(ConstantEffect);
        base.Explode(position);
    }

    public virtual Transform GetConstantEffectTransform()
    {
        return Transform.Identity;
    }

    public void UpdateCommonObject(float deltaTime)
    {
        if (OwnerPlayer() == Space.GetClientId())
        {
            ((ICommonObjectLink)this).GetCommonObject()!.Update(deltaTime, UpdateFlags.Default);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            ((ICommonObjectLink)this).GetCommonObject()!.Update(deltaTime, UpdateFlags.Dumb);
        }
    }

    public void FindZoneOnce()
    {
        if (ZoneTimer == 0.0f)
        {
            Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
            ZoneTimer = 1.0f;
        }
    }
}
