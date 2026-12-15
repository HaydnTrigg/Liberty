using System;
using System.Collections.Immutable;

namespace Liberty.Game.Content.MissionScripts;

public sealed class ConditionType
{
    public required string Name { get; init; }

    public required global::System.Func<MissionBase, TriggerCondition> Create { get; init; }

    public ImmutableArray<Type> Events { get; init; }
}
