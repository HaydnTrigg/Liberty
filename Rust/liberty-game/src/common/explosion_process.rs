#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ExplosionProcess {
    #[default]
    Shatter = 0,
    Disappear = 1,
    None = 2,
}
