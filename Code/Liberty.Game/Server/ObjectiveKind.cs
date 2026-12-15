namespace Liberty.Game.Server;

public enum ObjectiveKind : uint
{
    Active = 1,

    Failed = 2,

    Done = 3,

    Inactive = 4,

    Listed = 8,

    Hidden = 9,

    Step = 10,
}
