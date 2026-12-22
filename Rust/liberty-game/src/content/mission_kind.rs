liberty_platform::open_enum! {
    pub struct MissionKind(u8) {
        KillShips = 0,
        DestroyInstallation = 1,
        Assassinate = 2,
        DestroyContraband = 3,
        CapturePrisoner = 4,
        TractorLoot = 5,
        Story = 7,
    }
}
