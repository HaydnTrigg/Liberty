#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum SystemLifetime {
    #[default]
    Persistent,
    UnloadWhenEmpty,
}
