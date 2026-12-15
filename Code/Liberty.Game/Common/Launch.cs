using System;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class Launch : ObjectAction, PhysicsSystem.IController, ShipAi.IDirectiveCallback
{
    protected override void Destruct()
    {
        if (Ship.Get() != null)
        {
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(RequiredShip);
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

    private SpaceObject RequiredShip => Ship.Get() ?? throw new InvalidOperationException("The launching ship is gone.");
    public EquippedObject Base;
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

    internal static readonly ControlExclusion LaunchExclusionRing = ControlExclusion.All;

    internal static readonly ControlExclusion LaunchExclusionDirective = new() { Scripted = true, Player = true };

    public Launch(SpaceObject? @object, EquippedObject from, int index)
    {
        Ship.Set(@object);
        Base = from;
        BaseType = ObjectType.None;
        DockIndex = index;
        ElapsedTime = 0.0f;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        Instant = false;
        Done = false;
        CoastDistance = 0.0f;
        Orientation = Matrix3.Identity;
        BaseType = Base.GetObjectType();
        if (BaseType == ObjectType.DockingRing)
        {
            DockIndex = 1;
        }
    }

    public void Start()
    {
        GameObject @object = RequiredShip.RequiredCommonObject;
        if (BaseType == ObjectType.DockingRing)
        {
            @object.EnableCollisions(false);
            ((EquippedObject)@object).SetControlExclusion(LaunchExclusionRing);
            RequiredShip.SetThrottle(0.0f);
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
        else if (BaseType is ObjectType.Station or ObjectType.Capital)
        {
            ShipAi.LaunchDirective directive = new ShipAi.LaunchDirective();
            directive.Target = Base.GetId();
            directive.Index = DockIndex;
            directive.Terminal = TerminalType.Berth;
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(RequiredShip);
            if (behavior != null)
            {
                behavior.SetDirectiveCallback(this);
                ((EquippedObject)@object).SetControlExclusion(LaunchExclusionDirective);
                DirectiveInfo directiveInfo = new DirectiveInfo();
                directiveInfo.Kind = DirectiveInfoKind.Behavior;
                directiveInfo.FireWeapons = directive.FireWeapons;
                directiveInfo.Behavior = BehaviorType.Launch;
                behavior.SetCurrentDirective(directiveInfo, directive);
            }
        }
    }

    public virtual void DirectiveEvent()
    {
        if (Ship.Get() != null)
        {
            ((EquippedObject)RequiredShip.RequiredCommonObject).SetControlExclusion(ControlExclusion.None);
            RequiredShip.ReportLaunchComplete(Base.GetId());
            Done = true;
        }
    }

    public override bool Update(float delta)
    {
        if (Ship.Get() == null)
        {
            Done = true;
        }
        else if (BaseType == ObjectType.DockingRing)
        {
            if (!Instant)
            {
                Done = LaunchTimes.LaunchDecelerationTime + LaunchTimes.LaunchCoastTime <= ElapsedTime;
                if (Done)
                {
                    RequiredShip.SetThrottle(1.0f);
                    GameObject @object = RequiredShip.RequiredCommonObject;
                    PhysicsSystem.AddToVelocity(@object, @object.GetOrientation().GetK() * -LaunchTimes.LaunchSpeed);
                }
            }
            if (Done)
            {
                GameObject @object = RequiredShip.RequiredCommonObject;
                if (!GameMode.IsSinglePlayer() && RequiredShip.IsPlayer())
                {
                    Matrix3 turned = RequiredShip.GetOrientation();
                    turned.YRotateRight(GameRandom.NextSingle(-MathConstants.Pi / 8.0f, MathConstants.Pi / 8.0f));
                    turned.XRotateRight(GameRandom.NextSingle(-MathConstants.Pi / 8.0f, MathConstants.Pi / 8.0f));
                    @object.BeamObject(RequiredShip.GetCenterOfMass(), turned, false);
                }
                @object.EnableCollisions(true);
                ((EquippedObject)@object).SetControlExclusion(ControlExclusion.None);
                RequiredShip.ReportLaunchComplete(Base.GetId());
                RequiredShip.SetThrottle(1.0f);
                BehaviorManager? behavior = BehaviorManager.GetOrCreate(RequiredShip);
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
        if (BaseType == ObjectType.DockingRing)
        {
            ElapsedTime += delta;
        }
        if (Ship.Get() == null)
        {
            return;
        }
        GameObject @object = RequiredShip.RequiredCommonObject;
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
