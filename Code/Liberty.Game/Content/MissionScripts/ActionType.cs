namespace Liberty.Game.Content.MissionScripts;

public sealed class ActionType
{
    public required string Name { get; init; }

    public required global::System.Func<MissionBase, TriggerAction> Create { get; init; }
}
