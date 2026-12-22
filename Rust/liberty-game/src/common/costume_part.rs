#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CostumePart {
    #[default]
    Body = 0,
    Head = 1,
    LeftHand = 2,
    RightHand = 3,
}
