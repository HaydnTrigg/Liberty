namespace Liberty.Game.Server;

public readonly record struct DialogButtons
{
    public bool Yes { get; init; }

    public bool No { get; init; }

    public bool Later { get; init; }

    public bool Close { get; init; }
}
