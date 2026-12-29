#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum Pause {
    #[default]
    Never,
    Solo,
}
