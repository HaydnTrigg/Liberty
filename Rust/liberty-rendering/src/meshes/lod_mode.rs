#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum LodMode {
    #[default]
    MostDetailed,
    Relative,
    Current,
}
