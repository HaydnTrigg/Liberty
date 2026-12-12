namespace Liberty.Game.Network;

[global::System.Flags]
internal enum EquipItemFlags : byte
{
    Equipped = 0x01,
    CountInt = 0x04,
    IdShort = 0x08,
    HardpointName = 0x10,
    Internal = 0x20,
    FullStatus = 0x40,
    One = 0x80,
}
