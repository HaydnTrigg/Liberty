namespace Liberty.Client.Flight;

[global::System.Flags]
public enum SceneParts : uint
{
    None = 0,
    Background = 0x0001,
    Ships = 0x0020,
    LargeObjects = 0x0040,
    Projectiles = 0x0080,
    Effects = 0x0100,
    Objects = 0x0400,
    Loot = 0x0800,
    All = 0xFFFF,
}
