using System.Collections.Immutable;

namespace Liberty.Game.Content.MissionScripts;

public sealed class ConditionType
{
    public string? Name { get; init; }

    public global::System.Func<MissionBase?, TriggerCondition?>? Create { get; init; }

    public ImmutableArray<int> Events { get; init; }
}
