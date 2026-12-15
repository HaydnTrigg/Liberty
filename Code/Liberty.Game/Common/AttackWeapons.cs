namespace Liberty.Game.Common;

public readonly record struct AttackWeapons(bool Guns, bool Guided, bool Unguided, bool Torpedo)
{
    public static AttackWeapons All => new(true, true, true, true);
}
