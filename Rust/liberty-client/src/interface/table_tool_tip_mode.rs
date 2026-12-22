#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TableToolTipMode {
    #[default]
    Table = 0,
    Row = 1,
    Cell = 2,
}
