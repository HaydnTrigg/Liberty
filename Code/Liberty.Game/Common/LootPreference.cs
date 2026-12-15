namespace Liberty.Game.Common;

public readonly record struct LootPreference(bool Commodities, bool Equipment, bool Potions)
{
    public static LootPreference All => new(true, true, true);

    public static LootPreference None => default;
}
