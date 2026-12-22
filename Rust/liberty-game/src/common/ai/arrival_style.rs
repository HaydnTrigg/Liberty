#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ArrivalStyle {
    #[default]
    Brake = 0,
    Coast = 1,
    KeepMoving = 2,
}
