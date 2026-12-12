namespace Liberty.Game.Network;

public enum PlayerTradeEvent : byte
{
    Initiate = 0x01,
    Terminate = 0x02,
    SetMoney = 0x04,
    AddEquipment = 0x08,
    RemoveEquipment = 0x10,
    Request = 0x20,
    Accept = 0x40,
    StopRequest = 0x80,
}
