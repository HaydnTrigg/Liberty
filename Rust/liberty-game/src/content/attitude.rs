liberty_platform::open_flags! {
    pub struct Attitude(i32) {
        None = 0,
        Friendly = 1,
        Neutral = 2,
        Hostile = 4,
    }
}
