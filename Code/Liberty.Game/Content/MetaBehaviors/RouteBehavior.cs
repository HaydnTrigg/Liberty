using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public abstract class RouteBehavior : MetaBehavior
{
    public RouteBehavior(MetaBehaviorParameters? parameters) : base(parameters)
    {
        parameters!.GetRoute(ref Home, ref Destination, ref HomeBase, ref DestinationBase);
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

    public uint Home;
    public uint Destination;
    public BaseInfo? HomeBase;
    public BaseInfo? DestinationBase;

    public virtual void ReverseRoute()
    {
        (Home, Destination) = (Destination, Home);
        (HomeBase, DestinationBase) = (DestinationBase, HomeBase);
    }

    public override void GetRoute(ref uint home, ref uint destination, ref BaseInfo? homeBase, ref BaseInfo? destinationBase)
    {
        home = this.Home;
        destination = this.Destination;
        homeBase = this.HomeBase;
        destinationBase = this.DestinationBase;
    }

    public virtual void Dock()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Dock, out NpcDockDirective directive, 1);
        directive.SetTarget(Destination, ObjectIds.All);
        Owner.CancelDirectives();
        Owner.AddDirective(directive);
        Owner.RestartDirectives();
    }

    public virtual void Launch()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Launch, out NpcLaunchDirective directive, 1);
        Owner.CancelDirectives();
        Owner.AddDirective(directive);
        Owner.RestartDirectives();
    }

    public virtual void Wait()
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective directive, 1);
        uint seconds = (uint)GameRandom.Next(20, 31);
        directive.SetDelay((float)seconds);
        Owner.CancelDirectives();
        Owner.AddDirective(directive);
        Owner.RestartDirectives();
    }

    public override bool GetDestination(ref int kind, ref Vector position, ref uint objectId, ref float radius)
    {
        if (Home == 0 || Destination == 0)
        {
            return false;
        }

        Vector homePosition = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(Home, ref homePosition, ref orientation);
        float homeDistance = (Owner.GetPosition() - homePosition).MagnitudeSquared();

        Vector destinationPosition = default;
        SpaceObjects.GetLocation(Destination, ref destinationPosition, ref orientation);
        float destinationDistance = (Owner.GetPosition() - destinationPosition).MagnitudeSquared();

        DirectiveList directives = new();
        const float Range = 2500.0f;
        if (homeDistance < destinationDistance)
        {
            RoutePlanning.PlanRoute(Owner.GetSystem(), Owner.GetPosition(), homePosition, directives, Range);
            ReverseRoute();
        }
        else
        {
            RoutePlanning.PlanRoute(Owner.GetSystem(), Owner.GetPosition(), destinationPosition, directives, Range);
        }

        if (directives.Count == 0)
        {
            return false;
        }

        NpcDirective? first = directives[0];
        switch (first.GetDirectiveType())
        {
            case NpcDirectiveType.Dock when first is NpcDockDirective dock:
                kind = 2;
                objectId = dock.Operation.Target;
                return true;

            case NpcDirectiveType.GotoPosition:
                kind = 3;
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
