#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NavMapView {
    #[default]
    Universe = 0,
    System = 1,
    Zoomed = 2,
}
