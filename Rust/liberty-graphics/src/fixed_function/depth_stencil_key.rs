use crate::{CompareFunction, StencilOperation};

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub(crate) struct DepthStencilKey {
    pub depth_enable: bool,
    pub depth_write: bool,
    pub depth_function: CompareFunction,
    pub stencil_enable: bool,
    pub fail: StencilOperation,
    pub depth_fail: StencilOperation,
    pub pass: StencilOperation,
    pub function: CompareFunction,
    pub read_mask: u8,
    pub write_mask: u8,
}
