using System;

namespace Liberty.Game.Content.MissionScripts;

public sealed class ActionType
{
    public required string Name { get; init; }

    public required Func<MissionBase, TriggerAction> Create { get; init; }
}
