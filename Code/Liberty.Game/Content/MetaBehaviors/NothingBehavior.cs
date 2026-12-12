using Liberty.Game.Content.Directives;

namespace Liberty.Game.Content.MetaBehaviors;

public class NothingBehavior : RouteBehavior
{
    public override void DirectiveEvent()
    {
        Apply();
    }

    public NpcDirective? Directive;

    protected NothingBehavior(NothingBehavior other) : base(other)
    {
        Directive = other.Directive;
    }

    public new NothingBehavior Clone()
    {
        return new NothingBehavior(this);
    }

    public NothingBehavior(MetaBehaviorParameters? parameters) : base(parameters)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective delay, 1);
        delay.SetDelay(10000.0f);
        Directive = delay;
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Apply()
    {
        Owner.CancelDirectives();
        Owner.AddDirective(Directive);
        Owner.RestartDirectives();
    }
}
