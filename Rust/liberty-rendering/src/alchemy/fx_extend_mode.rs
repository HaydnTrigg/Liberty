liberty_platform::open_enum! {
    pub(crate) struct FxExtendMode(i32) {
        Constant = 0,
        Repeat = 1,
        Offset = 2,
        Oscillate = 3,
        Linear = 4,
    }
}
