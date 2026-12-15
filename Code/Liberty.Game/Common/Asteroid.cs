namespace Liberty.Game.Common;

public class Asteroid : SimpleObject
{
    public new class CreateParameters : SimpleObject.CreateParameters
    {
        public CreateParameters()
        {
            AsteroidId = 0;
            CubeId = 0;
            Mine = false;
            InstantKill = false;
        }

        public uint AsteroidId;
        public uint CubeId;
        public bool Mine;
        public bool InstantKill;
    }

    public uint GetAsteroidId()
    {
        return AsteroidId;
    }

    public bool IsMine()
    {
        return Mine;
    }

    public bool IsInstantKill()
    {
        return InstantKill;
    }

    public void SetSystem(SystemId system)
    {
        AsteroidSystem = system;
    }

    public uint AsteroidId;
    public bool Mine;
    public bool InstantKill;
    public SystemId AsteroidSystem;

    public Asteroid() : base(GameObject.Class.Asteroid)
    {
        AsteroidId = 0;
        AsteroidSystem = SystemId.None;
    }

    protected override void Destruct()
    {
        PhysicsSystem.SetCollisionState(this, false);
        base.Destruct();
    }

    public override Vector GetVelocity()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override int Update(float delta, UpdateLevel level)
    {
        return base.Update(delta, level);
    }

    public void Initialize(Asteroid.CreateParameters parameters)
    {
        base.Initialize(parameters);
        AsteroidId = parameters.AsteroidId;
        Mine = parameters.Mine;
        InstantKill = parameters.InstantKill;
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = "Asteroid";
        parameters.Unmovable = true;
        parameters.Mass = 1000.0f;
        parameters.LinearDamping = 1000000.0f;
        parameters.AngularDamping = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
        parameters.System = AsteroidSystem;
        PhysicsSystem.MakePhysical(this, parameters);
    }
}
