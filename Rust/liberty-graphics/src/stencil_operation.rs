liberty_platform::open_enum! {
    pub struct StencilOperation(u32) {
        Keep = 1,
        Zero = 2,
        Replace = 3,
        IncrementSaturate = 4,
        DecrementSaturate = 5,
        Invert = 6,
        Increment = 7,
        Decrement = 8,
    }
}
