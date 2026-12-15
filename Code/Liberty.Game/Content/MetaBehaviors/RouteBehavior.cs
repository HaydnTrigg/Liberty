using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public abstract class RouteBehavior : MetaBehavior
{
    public RouteBehavior(MetaBehaviorParameters parameters) : base(parameters)
    {
        parameters.GetRoute(ref Home, ref Destination, ref HomeBase, ref DestinationBase);
    }

    public override void Reset()
    {
    }

    public virtual int GetWaypointsLeft()
    {
        return 0;
    }

    protected RouteBehavior(RouteBehavior other) : base(other)
    {
        Home = other.Home;
        Destination = other.Destination;
        HomeBase = other.HomeBase;
        DestinationBase = other.DestinationBase;
    }

    public ObjectId Home;
    public ObjectId Destination;
    public BaseInfo? HomeBase;
    public BaseInfo? DestinationBase;

    public virtual void ReverseRoute()
    {
        (Home, Destination) = (Destination, Home);
        (HomeBase, DestinationBase) = (DestinationBase, HomeBase);
    }

    public override void GetRoute(ref ObjectId home, ref ObjectId destination, ref BaseInfo? homeBase, ref BaseInfo? destinationBase)
    {
        home = this.Home;
        destination = this.Destination;
        homeBase = this.HomeBase;
        destinationBase = this.DestinationBase;
    }

    public virtual void Dock()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Dock, out NpcDockDirective directive, ShipAi.DirectivePriority.MayFight);
        directive.SetTarget(Destination, ObjectId.None);
        RequiredOwner.CancelDirectives();
        RequiredOwner.AddDirective(directive);
        RequiredOwner.RestartDirectives();
    }

    public virtual void Launch()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Launch, out NpcLaunchDirective directive, ShipAi.DirectivePriority.MayFight);
        RequiredOwner.CancelDirectives();
        RequiredOwner.AddDirective(directive);
        RequiredOwner.RestartDirectives();
    }

    public virtual void Wait()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective directive, ShipAi.DirectivePriority.MayFight);
        uint seconds = (uint)GameRandom.Next(20, 31);
        directive.SetDelay((float)seconds);
        RequiredOwner.CancelDirectives();
        RequiredOwner.AddDirective(directive);
        RequiredOwner.RestartDirectives();
    }

    public override bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        if (Home == ObjectId.None || Destination == ObjectId.None)
        {
            return false;
        }

        Vector homePosition = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(Home, ref homePosition, ref orientation);
        float homeDistance = (RequiredOwner.GetPosition() - homePosition).MagnitudeSquared();

        Vector destinationPosition = default;
        SpaceObjects.GetLocation(Destination, ref destinationPosition, ref orientation);
        float destinationDistance = (RequiredOwner.GetPosition() - destinationPosition).MagnitudeSquared();

        DirectiveList directives = new();
        const float Range = 2500.0f;
        if (homeDistance < destinationDistance)
        {
            RoutePlanning.PlanRoute(RequiredOwner.RequiredSystem, RequiredOwner.GetPosition(), homePosition, directives, Range);
            ReverseRoute();
        }
        else
        {
            RoutePlanning.PlanRoute(RequiredOwner.RequiredSystem, RequiredOwner.GetPosition(), destinationPosition, directives, Range);
        }

        if (directives.Count == 0)
        {
            return false;
        }

        NpcDirective first = directives[0];
        switch (first.GetDirectiveType())
        {
            case NpcDirectiveType.Dock when first is NpcDockDirective dock:
                kind = FleeDestinationType.Dock;
                objectId = dock.Operation.Target;
                return true;

            case NpcDirectiveType.GotoPosition:
                kind = FleeDestinationType.Position;
                position = ((NpcGotoDirective)first).Operation.Position;
                radius = 2000.0f;
                return true;
        }
        return false;
    }

    public const float MaxTradeDistance = 10000.0f;
    public const float MaxTradeDistanceSquared = 100000000.0f;
    public const float ApproachMargin = 3000.0f;
}
