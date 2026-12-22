#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NebulaView {
    #[default]
    None = 0,
    Near = 1,
    Inside = 2,
}
