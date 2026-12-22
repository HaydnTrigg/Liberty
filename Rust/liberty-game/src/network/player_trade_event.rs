liberty_platform::open_enum! {
    pub struct PlayerTradeEvent(u8) {
        Initiate = 1,
        Terminate = 2,
        SetMoney = 4,
        AddEquipment = 8,
        RemoveEquipment = 16,
        Request = 32,
        Accept = 64,
        StopRequest = 128,
    }
}
