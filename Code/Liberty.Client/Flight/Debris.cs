namespace Liberty.Client.Flight;

public class Debris : ClientGameObject
{
    public Debris() : base(ObjectKind.Object)
    {
        DebrisExplosion = null;
        LifetimeLeft = 0.0f;
        Visible = true;
    }

    protected override void Destruct()
    {
        if (DebrisExplosion != null)
        {
            ExplosionResources.Release(DebrisExplosion);
        }
        base.Destruct();
    }

    public override ObjectResult QueryObjectType(ref ObjectType type)
    {
        type = ObjectType.Debris;
        return ObjectResult.Ok;
    }

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Object, archetype);
        RequiredCommonObject.Open(archetype);
    }

    public override bool FindCommonObject(ObjectId id)
    {
        return false;
    }

    public override ObjectLod GetLod(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod? forced)
    {
        ObjectLod lod = base.GetLod(camera, forced);
        if (lod.Visibility < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.Level >= LodLevel.BeyondLodRange)
        {
            Visible = false;
        }
        return lod;
    }

    public override void Explode(Vector? position)
    {
        if (DebrisExplosion != null)
        {
            Vector point = position ?? GetPosition();
            Actions.Add(ExplosionAction.Create(DebrisExplosion, this, point));
        }
        else
        {
            base.Explode(position);
        }
    }

    public DebrisDeath DeathMethod;
    public float LifetimeMin;
    public float LifetimeMax;
    public Archetype.Explosion? DebrisExplosion;
    public float LifetimeLeft;
    public bool Visible;

    public static ClientGameObject Create(GameObject? part, DebrisType type)
    {
        Debris debris = new Debris();
        ((ICommonObjectLink)debris).SetCommonObject(part);
        debris.Initialize(type);
        ObjectDatabase.Add(debris, false);
        return debris;
    }

    public static ClientGameObject Create(Archetype.Root archetype, DebrisType type, in Vector position)
    {
        Debris debris = new Debris();
        archetype.Load();
        archetype.RequiredClientObject.Load();
        debris.MakeCommonObject(archetype);
        archetype.Release();

        GameObject commonObject = debris.RequiredCommonObject;
        commonObject.SetPosition(position);

        PhysicsSystem.CreateParameters parameters = new PhysicsSystem.CreateParameters();
        parameters.Mass = 1.0f;
        parameters.System = CurrentSystem.GetId();
        PhysicsSystem.MakePhysical(commonObject, parameters);

        debris.Initialize(type);
        ObjectDatabase.Add(debris, false);
        return debris;
    }

    public void Initialize(DebrisType type)
    {
        base.OnCreated();

        DeathMethod = type.DeathMethod;
        LifetimeMin = type.LifetimeMin;
        LifetimeMax = type.LifetimeMax;

        DebrisExplosion = null;
        if (!type.Explosion.IsEmpty())
        {
            DebrisExplosion = Archetype.GetExplosion(type.Explosion);
            if (DebrisExplosion != null)
            {
                ExplosionResources.AddReference(DebrisExplosion);
            }
        }

        LifetimeLeft = SpaceRandom.Range(LifetimeMin, LifetimeMax);

        if (!type.Trail.IsEmpty())
        {
            Vector center = RequiredCommonObject.Physical != null ? RequiredCommonObject.GetCenterOfMass() : GetPosition();
            Transform transform = new Transform(OrientationMatrices.Look(GetVelocity()), center);
            transform = GetTransform().Inverse() * transform;
            CreateEffectFactory.Basic.Create(type.Trail, this, GetIndex(), transform, null);
        }

        if (RequiredCommonObject.Physical != null)
        {
            float linear = type.LinearDrag / RequiredCommonObject.GetMass();
            Vector inertia = RequiredCommonObject.GetMomentOfInertia();
            PhysicsSystem.SetDamping(RequiredCommonObject, linear, new Vector(type.AngularDrag.X / inertia.X, type.AngularDrag.Y / inertia.Y,
                type.AngularDrag.Z / inertia.Z));
        }

        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public override void Update(float deltaTime)
    {
        RequiredCommonObject.Update(deltaTime, UpdateLevel.Full);
        base.Update(deltaTime);

        if (LifetimeLeft > 0.0f)
        {
            LifetimeLeft -= deltaTime;
            if (DeathMethod == DebrisDeath.Vanishing && !Visible && LifetimeMax - LifetimeLeft > LifetimeMin)
            {
                LifetimeLeft = 0.0f;
            }
            if (LifetimeLeft <= 0.0f)
            {
                if (DeathMethod == DebrisDeath.Exploding)
                {
                    Explode(null);
                }
                else if (DeathMethod == DebrisDeath.Vanishing)
                {
                    SetVanished(true);
                }
            }
        }
    }
}
