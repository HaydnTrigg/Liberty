namespace Liberty.Game.Common;

[global::System.Flags]
public enum AttackWeapons : uint
{
    None = 0,
    Guns = 1,
    Guided = 2,
    Unguided = 4,
    Torpedo = 8,
    All = Guns | Guided | Unguided | Torpedo,
}
