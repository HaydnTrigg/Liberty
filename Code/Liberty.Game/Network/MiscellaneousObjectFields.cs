namespace Liberty.Game.Network;

[global::System.Flags]
public enum MiscellaneousObjectFields : ushort
{
    Group = 0x0001,
    Mission = 0x0002,
    Player = 0x0004,
    Ship = 0x0008,
    Motd = 0x0010,
    Affiliation = 0x0020,
    Rank = 0x0040,
    System = 0x0080,
    Formation = 0x0100,
}
