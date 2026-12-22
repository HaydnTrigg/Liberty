#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ObjectKind {
    #[default]
    Any = 0,
    Ship = 1,
    Solar = 2,
    Beam = 3,
    Guided = 4,
    Mine = 5,
    Countermeasure = 6,
    Loot = 7,
    Asteroid = 8,
    DynamicAsteroid = 9,
    Object = 10,
}
