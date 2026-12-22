use crate::{BlendFactor, BlendOperation};

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub(crate) struct BlendKey {
    pub enable: bool,
    pub source: BlendFactor,
    pub destination: BlendFactor,
    pub operation: BlendOperation,
    pub write_mask: u32,
}
