#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub(crate) struct OutputMode {
    pub width: u32,
    pub height: u32,
    pub refresh_rate: u32,
}
