#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum CollisionGroupType {
    #[default]
    None = 0,
    Component = 1,
    Fin = 2,
    TopFin = 4,
    PortFin = 8,
    StarboardFin = 16,
    PortWing = 32,
    StarboardWing = 64,
    MiddleWing = 128,
    Engine = 256,
    PortEngine = 512,
    MiddleEngine = 1024,
    StarboardEngine = 2048,
    TopEngine = 4096,
    BottomEngine = 8192,
    Spoiler = 16384,
    Tail = 32768,
    PortSidePanel = 65536,
    StarboardSidePanel = 131072,
    PortArm = 262144,
    StarboardArm = 524288,
}
