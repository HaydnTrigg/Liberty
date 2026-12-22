use crate::common::RenderDisplayList;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct RdlWriterBase;

impl RdlWriterBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait RdlWriter: Any {
    fn rdl_writer_base(&self) -> &RdlWriterBase;
    fn rdl_writer_rc(&self) -> Rc<dyn RdlWriter>;
    fn write_buffer(
        &self,
        list: &Rc<dyn RenderDisplayList>,
        buffer: &mut [u8],
        size: u32,
        written: &mut u32,
    ) -> bool;
}
