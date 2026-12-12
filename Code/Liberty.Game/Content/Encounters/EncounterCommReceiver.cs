using System.Collections.Immutable;

namespace Liberty.Game.Content.Encounters;

public static class EncounterCommReceiver
{
    public const int Base = 1;
    public const int BigSolar = 2;
    public const int BigShip = 3;
    public const int DefensiveShip = 4;
    public const int FriendlyShip = 5;
    public const int Player = 6;
    public const int AllPlayers = 7;
    public const int PlayersInRange = 8;
    public const int PlayersOutOfRange = 9;
    public const int PlayersInSystem = 10;
    public const int PlayersOutOfSystem = 11;

    public static readonly ImmutableArray<NamedValue> Names =
    [
        new NamedValue { Name = "NONE", Value = 0 },
        new NamedValue { Name = "BASE", Value = EncounterCommReceiver.Base },
        new NamedValue { Name = "BIG_SOLAR", Value = EncounterCommReceiver.BigSolar },
        new NamedValue { Name = "BIG_SHIP", Value = EncounterCommReceiver.BigShip },
        new NamedValue { Name = "DEFENSIVE_SHIP", Value = EncounterCommReceiver.DefensiveShip },
        new NamedValue { Name = "FRIENDLY_SHIP", Value = EncounterCommReceiver.FriendlyShip },
        new NamedValue { Name = "PLAYER", Value = EncounterCommReceiver.Player },
        new NamedValue { Name = "ALL_PLAYERS", Value = EncounterCommReceiver.AllPlayers },
        new NamedValue { Name = "PLAYERS_IN_RANGE", Value = EncounterCommReceiver.PlayersInRange },
        new NamedValue { Name = "PLAYERS_OUT_OF_RANGE", Value = EncounterCommReceiver.PlayersOutOfRange },
        new NamedValue { Name = "PLAYERS_IN_SYSTEM", Value = EncounterCommReceiver.PlayersInSystem },
        new NamedValue { Name = "PLAYERS_OUT_OF_SYSTEM", Value = EncounterCommReceiver.PlayersOutOfSystem },
    ];
}
