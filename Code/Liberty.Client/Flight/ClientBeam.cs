using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientBeam : ClientMunition
{
    public ClientBeam() : base(ObjectKind.Beam) => HitEffect = null;

    public override ObjectType GetObjectType() => ObjectType.Bullet;

    public Beam CommonBeam() => Beam.Cast(this) ?? throw new InvalidOperationException("The client object is linked to no beam.");

    public readonly EffectInstance Trail = new();

    public BeamEffect? HitEffect;

    protected override void Destruct()
    {
        Trail.Release();
        if (HitEffect != null)
        {
            HitEffect.Release();
            HitEffect = null;
        }

        Trail.Delete();
        base.Destruct();
    }

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Beam, archetype);
        ((Beam)RequiredCommonObject).Open(archetype);
    }

    public override bool FindCommonObject(ObjectId id) => false;

    public void Start(in Vector velocity, bool isPlayerShot)
    {
        if ((ArchetypeClient.Munition?)((Projectile)RequiredCommonObject).GetArchetype().ClientObject is { } clientMunition)
        {
            Matrix3 orientation;
            if (isPlayerShot)
            {
                Matrix3 look = OrientationMatrices.Look(velocity);
                orientation = ((Beam)RequiredCommonObject).GetOrientation().Transpose() * look;
            }
            else
            {
                orientation = Matrix3.Identity;
            }
            Transform transform = new Transform(orientation, new Vector(0.0f, 0.0f, 0.0f));

            if ((clientMunition.ConstantEffect.IsEmpty() ? null : EffectArchetype.Find(clientMunition.ConstantEffect.Id)) is { } effectArchetype)
            {
                if (effectArchetype.BeamEffect != null && effectArchetype.BeamEffect.Nickname.Value.Length != 0)
                {
                    HitEffect = new BeamEffect(EffectType.None);
                    HitEffect.PlayerShot = isPlayerShot;
                    Trail.Effect = HitEffect;
                    Trail.Effect.AddReference();
                }
                Trail.Attach(this, GetInstance(), transform);
                if (Trail.Effect != null)
                {
                    if (Trail.Effect.StartEffect(effectArchetype))
                    {
                        Require(HitEffect).SetSpeed(((Beam)RequiredCommonObject).GetVelocity().Magnitude());
                    }
                    else
                    {
                        Trail.Effect.Release();
                        Trail.Effect = null;
                    }
                }
                Effects.Add(Trail);
            }
        }
        base.OnCreated();
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);
        ((Projectile)RequiredCommonObject).Update(deltaTime, UpdateLevel.Full);
        if (!IsFused() && !((Projectile)RequiredCommonObject).IsAlive())
        {
            SetVanished(true);
        }
    }

    public override void Collide(CollisionContact collision, ClientGameObject other, ushort otherSubObject)
    {
        if (IsFused())
        {
            return;
        }

        RaiseCollided(other, otherSubObject);
        other.HitByMunition(collision, otherSubObject, this);
        HitObject(other, otherSubObject);
        ((Beam)RequiredCommonObject).SetVelocity(new Vector(0.0f, 0.0f, 0.0f));
        if (HitEffect != null)
        {
            HitEffect.Hit = true;
            HitEffect.Release();
            HitEffect = null;
        }
        Effects.Remove(Trail);
        base.Explode(collision.Position);
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject? munition)
    {
    }

    public override void HitObject(ClientGameObject other, ushort otherSubObject)
    {
        Projectile projectile = (Projectile)RequiredCommonObject;
        if (GameMode.IsSinglePlayer() || projectile.Owner == Player.ShipId)
        {
            ReportHit(projectile, other, otherSubObject);
        }
    }
}
