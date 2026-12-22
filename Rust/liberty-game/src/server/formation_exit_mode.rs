#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FormationExitMode {
    #[default]
    BreakAwayFromCenter = 0,
    BreakAwayFromCenterAfterburner = 1,
    BrakeReverse = 2,
    Outrun = 3,
    Nothing = 4,
}
