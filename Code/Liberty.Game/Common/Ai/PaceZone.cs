namespace Liberty.Game.Common.Ai;

public readonly record struct PaceZone(bool WithinClearance, bool Near, bool Far)
{
    public PaceZone Union(PaceZone other) => new(WithinClearance || other.WithinClearance, Near || other.Near, Far || other.Far);
}
