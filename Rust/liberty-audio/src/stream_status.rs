#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub enum StreamStatus {
    #[default]
    Invalid,
    Playing,
    Stopped,
    Completed,
}
