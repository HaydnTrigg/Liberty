#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MinDistanceEventHint {
    #[default]
    Now = 0,
    SmallDelay = 1,
    BigDelay = 2,
}
