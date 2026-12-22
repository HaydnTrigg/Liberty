#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MinDistanceFunction {
    #[default]
    Collision = 0,
    Phantom = 1,
}
