
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CAsteroid_cpp;

public partial class CAsteroid
{
    public CAsteroid() : base(CObject.Class.CASTEROID_OBJECT)
    {
        asteroidID = 0;
        cubeID = 0;
        asteroidSystem = 0;
        ownerField = null;
    }

    protected override void Destruct()
    {
        PhySys.SetCollisionState(this, false);
        base.Destruct();
    }

    public Archetype.Asteroid? asteroidarch()
    {
        return (Archetype.Asteroid?)archetype;
    }

    public override Vector get_velocity()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override int update(float delta, uint flags)
    {
        return base.update(delta, flags);
    }

    public void init(CAsteroid.CreateParms parms)
    {
        base.init(parms);
        asteroidID = parms.asteroidID;
        cubeID = parms.cubeID;
        mine = parms.mine;
        instantKill = parms.instantKill;
        ownerField = parms.ownerField;
    }

    public override void init_physics(in Vector arg0, in Vector arg1)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = "Asteroid";
        parms.unmoveable = true;
        parms.mass = 1000.0f;
        parms.linearDamping = 1000000.0f;
        parms.angularDamping = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
        parms.system = asteroidSystem;
        PhySys.BuildIVP_Real(this, parms);
    }
}

public partial class CDynamicAsteroid
{
    public CDynamicAsteroid() : base(CObject.Class.CDYNAMICASTEROID_OBJECT)
    {
    }

    protected override void Destruct()
    {
        PhySys.SetCollisionState(this, false);
        base.Destruct();
    }

    public Archetype.DynamicAsteroid? dynamicAsteroidArch()
    {
        return (Archetype.DynamicAsteroid?)archetype;
    }

    public override int update(float delta, uint flags)
    {
        return base.update(delta, flags);
    }

    public void init(CDynamicAsteroid.CreateParms parms)
    {
        init_physics(parms.velocity, parms.angularVelocity, parms.system);
    }

    protected virtual void init_physics(in Vector arg0, in Vector arg1, uint system)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = "DynAst";
        parms.unmoveable = false;
        parms.mass = 1.0f;
        parms.linearDamping = 0.00001f;
        parms.angularDamping = default;
        parms.system = system;
        PhySys.BuildIVP_Real(this, parms);
    }
}

internal static partial class CAsteroid_cpp
{
}
