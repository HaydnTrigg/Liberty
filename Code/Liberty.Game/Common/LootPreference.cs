namespace Liberty.Game.Common;

[global::System.Flags]
public enum LootPreference
{
    None = 0,
    Commodities = 1,
    Equipment = 2,
    Potions = 4,
    All = Commodities | Equipment | Potions,
}
