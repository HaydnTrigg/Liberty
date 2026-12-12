using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class Launch : ObjectAction, PhysicsSystem.IController, ShipAi.IDirectiveCallback
{
    protected override void Destruct()
    {
        if (Ship.Get() != null)
        {
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(Ship.Get());
            if (behavior != null)
            {
                behavior.RemoveDirectiveCallback(this);
            }
        }
        Ship.Delete();
        ControllerState.Delete();
        base.Destruct();
    }

    public override string? GetId()
    {
        return "Launch";
    }

    public Watcher<SpaceObject> Ship = new();
    public EquippedObject? Base;
    public ObjectType BaseType;
    public int DockIndex;
    public float ElapsedTime;
    public Vector Position;
    public Vector Direction;
    public bool Instant;
    public bool Done;
    public Matrix3 Orientation;
    public float CoastDistance;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    internal const ObjectType LaunchDirectiveTypes = ObjectType.Station | ObjectType.Capital;

    internal const ControlExclusion LaunchExclusionRing = ControlExclusion.All;

    internal const ControlExclusion LaunchExclusionDirective = ControlExclusion.Reserved | ControlExclusion.Player;

    internal const int LaunchBehaviorId = 8;

    public Launch(SpaceObject? @object, EquippedObject? from, int index)
    {
        Ship.Set(@object);
        Base = from;
        BaseType = 0;
        DockIndex = index;
        ElapsedTime = 0.0f;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        Instant = false;
        Done = false;
        CoastDistance = 0.0f;
        Orientation = Matrix3.Identity;
        BaseType = Base.GetObjectType();
        if ((BaseType & ObjectType.DockingRing) != 0)
        {
            DockIndex = 1;
        }
    }

    public void Start()
    {
        GameObject? @object = Liberty.Game.Common.Ship.ObjectOf(Ship.Get());
        if ((BaseType & ObjectType.DockingRing) != 0)
        {
            @object.EnableCollisions(false);
            EquippedObject.Cast(@object).SetControlExclusion(LaunchExclusionRing);
            Ship.Get().SetThrottle(0.0f);
            Base.GetLaunchPoint(ref Position, ref Orientation, DockIndex);
            Position += -Orientation.GetK() * LaunchTimes.LaunchOffset;
            Vector mount = default;
            Hierarchy.HardpointPosition(@object.GetIndex(), "hpmount", ref mount);
            Position += @object.GetPosition() - mount;
            Direction = Orientation.GetK();
            CoastDistance = LaunchTimes.LaunchSpeed * LaunchTimes.LaunchCoastTime;
            PhysicsSystem.IController.Register(this, @object);
            Instant = !Base.EquippedArchetype().DockingCamera;
        }
        else if ((BaseType & LaunchDirectiveTypes) != 0)
        {
            ShipAi.LaunchDirective directive = new ShipAi.LaunchDirective();
            directive.Target = Base.GetId();
            directive.Index = DockIndex;
            directive.Terminal = 1;
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(Ship.Get());
            if (behavior != null)
            {
                behavior.SetDirectiveCallback(this);
                EquippedObject.Cast(@object).SetControlExclusion(LaunchExclusionDirective);
                DirectiveInfo directiveInfo = new DirectiveInfo();
                directiveInfo.Kind = 1;
                directiveInfo.FireWeapons = directive.FireWeapons;
                directiveInfo.Behavior = LaunchBehaviorId;
                behavior.SetCurrentDirective(directiveInfo, directive);
            }
        }
    }

    public virtual void DirectiveEvent()
    {
        if (Ship.Get() != null)
        {
            EquippedObject.Cast(Liberty.Game.Common.Ship.ObjectOf(Ship.Get())).SetControlExclusion(ControlExclusion.None);
            Ship.Get().ReportLaunchComplete(Base.GetId());
            Done = true;
        }
    }

    public override bool Update(float delta)
    {
        if (Ship.Get() == null)
        {
            Done = true;
        }
        else if ((BaseType & ObjectType.DockingRing) != 0)
        {
            if (!Instant)
            {
                Done = LaunchTimes.LaunchDecelerationTime + LaunchTimes.LaunchCoastTime <= ElapsedTime;
                if (Done)
                {
                    Ship.Get().SetThrottle(1.0f);
                    GameObject? @object = Liberty.Game.Common.Ship.ObjectOf(Ship.Get());
                    PhysicsSystem.AddToVelocity(@object, @object.GetOrientation().GetK() * -LaunchTimes.LaunchSpeed);
                }
            }
            if (Done)
            {
                GameObject? @object = Liberty.Game.Common.Ship.ObjectOf(Ship.Get());
                if (!GameMode.IsSinglePlayer() && Ship.Get().IsPlayer())
                {
                    Matrix3 turned = Ship.Get().GetOrientation();
                    turned.YRotateRight(GameRandom.NextSingle(-MathConstants.Pi / 8.0f, MathConstants.Pi / 8.0f));
                    turned.XRotateRight(GameRandom.NextSingle(-MathConstants.Pi / 8.0f, MathConstants.Pi / 8.0f));
                    @object.BeamObject(Ship.Get().GetCenterOfMass(), turned, false);
                }
                @object.EnableCollisions(true);
                EquippedObject.Cast(@object).SetControlExclusion(ControlExclusion.None);
                Ship.Get().ReportLaunchComplete(Base.GetId());
                Ship.Get().SetThrottle(1.0f);
                BehaviorManager? behavior = BehaviorManager.GetOrCreate(Ship.Get());
                if (behavior != null)
                {
                    behavior.UpdateCurrentBehaviorThrottle(1.0f);
                }
            }
            else
            {
                ((PhysicsSystem.IController)this).Wakeup();
            }
        }
        return !Done;
    }

    public virtual void Simulate(float delta)
    {
        if ((BaseType & ObjectType.DockingRing) != 0)
        {
            ElapsedTime += delta;
        }
        if (Ship.Get() == null)
        {
            return;
        }
        GameObject? @object = Liberty.Game.Common.Ship.ObjectOf(Ship.Get());
        if (Instant)
        {
            @object.BeamObject(Position, Orientation, false);
            Done = true;
            return;
        }
        float distance;
        if (ElapsedTime < LaunchTimes.LaunchDecelerationTime)
        {
            float left = LaunchTimes.LaunchDecelerationTime - ElapsedTime;
            float fraction = left / LaunchTimes.LaunchDecelerationTime;
            distance = LaunchTimes.LaunchDeceleration * fraction * fraction + LaunchTimes.LaunchSpeed * left + CoastDistance;
        }
        else
        {
            distance = (LaunchTimes.LaunchCoastTime + LaunchTimes.LaunchDecelerationTime - ElapsedTime) /
                LaunchTimes.LaunchCoastTime * CoastDistance;
        }
        @object.BeamObject(Position + Direction * distance, Orientation, false);
    }
}
