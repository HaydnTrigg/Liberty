#[repr(u8)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Callback {
    Filter = 0,
    ObjectEvent = 1,
    Collision = 2,
    PhantomEvent = 3,
    PartPresent = 4,
    ControllerStep = 5,
    RemotePredict = 6,
    Count = 7,
}

impl Callback {
    pub const COUNT: usize = Callback::Count as usize;

    pub const NAMES: [&'static str; Callback::COUNT] = [
        "Filter",
        "ObjectEvent",
        "Collision",
        "PhantomEvent",
        "PartPresent",
        "ControllerStep",
        "RemotePredict",
    ];

    pub fn name(self) -> &'static str {
        Callback::NAMES[self as usize]
    }
}
