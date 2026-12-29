#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum Death {
    #[default]
    RespawnAtBase,
    ReloadCheckpoint,
}
