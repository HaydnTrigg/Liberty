namespace Liberty.Game.Common;

public class DynamicAsteroid : GameObject
{
    public class CreateParameters
    {
        public uint System;
    }

    public new static DynamicAsteroid? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.DynamicAsteroid) == GameObject.Class.DynamicAsteroid ? (DynamicAsteroid)@object : null;
    }

    public new static DynamicAsteroid? Cast(ICommonObjectLink? @base)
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

    public override int Update(float delta, UpdateFlags flags)
    {
        return base.Update(delta, flags);
    }

    public void Initialize(DynamicAsteroid.CreateParameters parameters)
    {
        InitializePhysics(parameters.System);
    }

    protected virtual void InitializePhysics(uint system)
    {
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = "DynAst";
        parameters.Unmovable = false;
        parameters.Mass = 1.0f;
        parameters.LinearDamping = 0.00001f;
        parameters.AngularDamping = default;
        parameters.System = system;
        PhysicsSystem.MakePhysical(this, parameters);
    }
}
