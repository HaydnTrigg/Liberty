using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content.Encounters;

internal static class EncounterCommReceiverNames
{
    internal static readonly ImmutableArray<Archetype.NameValue<EncounterCommReceiver>> s_all =
    [
        new() { Name = "NONE", Value = EncounterCommReceiver.None },
        new() { Name = "BASE", Value = EncounterCommReceiver.Base },
        new() { Name = "BIG_SOLAR", Value = EncounterCommReceiver.BigSolar },
        new() { Name = "BIG_SHIP", Value = EncounterCommReceiver.BigShip },
        new() { Name = "DEFENSIVE_SHIP", Value = EncounterCommReceiver.DefensiveShip },
        new() { Name = "FRIENDLY_SHIP", Value = EncounterCommReceiver.FriendlyShip },
        new() { Name = "PLAYER", Value = EncounterCommReceiver.Player },
        new() { Name = "ALL_PLAYERS", Value = EncounterCommReceiver.AllPlayers },
        new() { Name = "PLAYERS_IN_RANGE", Value = EncounterCommReceiver.PlayersInRange },
        new() { Name = "PLAYERS_OUT_OF_RANGE", Value = EncounterCommReceiver.PlayersOutOfRange },
        new() { Name = "PLAYERS_IN_SYSTEM", Value = EncounterCommReceiver.PlayersInSystem },
        new() { Name = "PLAYERS_OUT_OF_SYSTEM", Value = EncounterCommReceiver.PlayersOutOfSystem },
    ];
}
