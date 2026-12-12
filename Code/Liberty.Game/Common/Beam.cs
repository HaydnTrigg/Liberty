namespace Liberty.Game.Common;

public class Beam : Munition
{
    public new static Beam? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.Beam) == GameObject.Class.Beam ? (Beam)@object : null;
    }

    public new static Beam? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public ref readonly Vector GetLastPosition()
    {
        if (Moved)
        {
            return ref LastPosition;
        }

        return ref GetPosition();
    }

    public void SetVelocity(in Vector velocity)
    {
        Velocity = velocity;
    }

    public string CollisionGroup = "";
    public Vector Velocity;
    public Vector LastPosition;
    public bool Moved;

    public Beam(GameObject.Class objectClass = GameObject.Class.Beam) : base(objectClass)
    {
        Moved = false;
    }

    public void Move(float delta)
    {
        if (IsAlive())
        {
            if (!Moved)
            {
                Moved = true;
            }
            LastPosition = GetPosition();
            Transform.Translation += Velocity * delta;
        }
    }

    public override Vector GetVelocity()
    {
        return Velocity;
    }

    public override float GetMass()
    {
        return 0.0f;
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        EngineHost.Engine.SetUserObject(Index, this);
        CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        this.Velocity = velocity;
    }

    public override void ExpireSafeTime()
    {
        CollisionGroup = "";
    }
}
