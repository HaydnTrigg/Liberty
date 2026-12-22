liberty_platform::open_enum! {
    pub struct WaitResult(i32) {
        None = 0,
        Received = 1,
        Cancelled = 2,
        SessionFull = 3,
        ConnectFailed = 4,
        InvalidPassword = 5,
        NameTaken = 3,
    }
}
