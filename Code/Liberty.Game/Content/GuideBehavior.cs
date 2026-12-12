using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content;

public abstract class GuideBehavior : MetaBehavior
{
    public GuideBehavior(MetaBehaviorDefinition? definition) : base(definition)
    {
        Line = definition!.Line;
    }

    protected GuideBehavior(GuideBehavior other) : base(other)
    {
        Line = other.Line;
    }

    public string Line { get; set => field = NameLimits.Cut(value, NameLimits.Line); } = "";
}
