#[derive(Clone, Copy, Default)]
pub struct WindowKey {
    pub released: bool,
    pub down: bool,
}

impl WindowKey {
    pub fn new() -> Self {
        Self {
            released: false,
            down: false,
        }
    }
}
