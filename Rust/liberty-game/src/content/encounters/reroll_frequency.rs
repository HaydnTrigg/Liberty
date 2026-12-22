#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum RerollFrequency {
    #[default]
    Once = 0,
    Synch = 1,
    Every = 2,
}
