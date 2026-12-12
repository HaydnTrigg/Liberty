namespace Liberty.Game.Content;

[global::System.Flags]
public enum PlayerFlags : uint
{
    None = 0,

    NoHostileFormations = 1,

    NoOtherFormations = 2,

    ClampAttitudes = 4,

    NoTradeLaneAttacks = 8,
}
