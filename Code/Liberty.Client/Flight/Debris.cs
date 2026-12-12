namespace Liberty.Client.Flight;

public class Debris : ClientGameObject
{
    public Debris() : base((uint)ObjectKind.Object)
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

    public override int QueryObjectType(ref ObjectType type)
    {
        type = ObjectType.Debris;
        return 0;
    }

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.ObjectMask, archetype);
        Link.CommonObject.Open(archetype);
    }

    public override bool FindCommonObject(uint id)
    {
        return false;
    }

    public override ObjectLod GetLod(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod? forced)
    {
        ObjectLod lod = base.GetLod(camera, forced);
        if (lod.Visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.Level >= 2)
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

    public int DeathMethod;
    public float LifetimeMin;
    public float LifetimeMax;
    public Archetype.Explosion? DebrisExplosion;
    public float LifetimeLeft;
    public bool Visible;

    public static ClientGameObject? Create(GameObject? part, DebrisType? type)
    {
        Debris debris = new Debris();
        ((ICommonObjectLink)debris).SetCommonObject(part);
        debris.Initialize(type);
        ObjectDatabase.Add(debris, false);
        return debris;
    }

    public static ClientGameObject? Create(Archetype.Root? archetype, DebrisType? type, in Vector position)
    {
        Debris debris = new Debris();
        archetype.Load();
        archetype.ClientObject.Load();
        debris.MakeCommonObject(archetype);
        archetype.Release();

        GameObject? commonObject = GameObject.Cast(debris);
        commonObject.SetPosition(position);

        PhysicsSystem.CreateParameters parameters = new PhysicsSystem.CreateParameters();
        parameters.Mass = 1.0f;
        parameters.System = CurrentSystem.GetId();
        PhysicsSystem.MakePhysical(commonObject, parameters);

        debris.Initialize(type);
        ObjectDatabase.Add(debris, false);
        return debris;
    }

    public void Initialize(DebrisType? type)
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
            Vector center = Link.CommonObject.Physical != null ? Link.CommonObject.GetCenterOfMass() : GetPosition();
            Transform transform = new Transform(OrientationMatrices.Look(GetVelocity()), center);
            transform = GetTransform().Inverse() * transform;
            CreateEffectFactory.Basic.Create(type.Trail, this, GetIndex(), transform, null);
        }

        if (Link.CommonObject.Physical != null)
        {
            float linear = type.LinearDrag / Link.CommonObject.GetMass();
            Vector inertia = Link.CommonObject.GetMomentOfInertia();
            PhysicsSystem.SetDamping(Link.CommonObject, linear, new Vector(type.AngularDrag.X / inertia.X, type.AngularDrag.Y / inertia.Y,
                type.AngularDrag.Z / inertia.Z));
        }

        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public override void Update(float deltaTime)
    {
        Link.CommonObject.Update(deltaTime, UpdateFlags.Default);
        base.Update(deltaTime);

        if (LifetimeLeft > 0.0f)
        {
            LifetimeLeft -= deltaTime;
            if (DeathMethod == DebrisType.Vanishing && !Visible && LifetimeMax - LifetimeLeft > LifetimeMin)
            {
                LifetimeLeft = 0.0f;
            }
            if (LifetimeLeft <= 0.0f)
            {
                if (DeathMethod == DebrisType.Exploding)
                {
                    Explode(null);
                }
                else if (DeathMethod == DebrisType.Vanishing)
                {
                    SetVanished(true);
                }
            }
        }
    }
}
