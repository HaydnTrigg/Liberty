namespace Liberty.Game.Common;

public class DynamicAsteroid : GameObject
{
    public class CreateParameters
    {
        public SystemId System;
    }

    public static DynamicAsteroid? Cast(GameObject? @object)
    {
        return @object as DynamicAsteroid;
    }

    public static DynamicAsteroid? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public DynamicAsteroid() : base(GameObject.Class.DynamicAsteroid)
    {
    }

    protected override void Destruct()
    {
        PhysicsSystem.SetCollisionState(this, false);
        base.Destruct();
    }

    public override int Update(float delta, UpdateLevel level)
    {
        return base.Update(delta, level);
    }

    public void Initialize(DynamicAsteroid.CreateParameters parameters)
    {
        InitializePhysics(parameters.System);
    }

    protected virtual void InitializePhysics(SystemId system)
    {
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = PhysicsSystem.DynamicAsteroidGroup;
        parameters.Unmovable = false;
        parameters.Mass = 1.0f;
        parameters.LinearDamping = 0.00001f;
        parameters.AngularDamping = default;
        parameters.System = system;
        PhysicsSystem.MakePhysical(this, parameters);
    }
}
