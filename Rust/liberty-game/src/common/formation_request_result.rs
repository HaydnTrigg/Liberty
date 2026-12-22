liberty_platform::open_enum! {
    pub struct FormationRequestResult(i32) {
        Joined = 0,
        AlreadyMember = 1,
        ShipNotFound = 2,
        LeaderNotFound = 3,
        NoFreePosition = 4,
        Refused = 5,
        LeaderDocking = 6,
    }
}
