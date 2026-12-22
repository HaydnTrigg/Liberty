#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(crate) enum FxBatchQueue {
    Basic,
    Rect,
    Perp,
    Beam,
}
