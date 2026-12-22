use crate::common::RenderDisplayList;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct RdlReaderBase;

impl RdlReaderBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait RdlReader: Any {
    fn rdl_reader_base(&self) -> &RdlReaderBase;
    fn rdl_reader_rc(&self) -> Rc<dyn RdlReader>;
    fn read_buffer(&self, list: &Rc<dyn RenderDisplayList>, buffer: &[u8], size: u32) -> bool;
    fn extract_text_from_buffer(
        &self,
        text: &mut String,
        max_length: u32,
        buffer: &[u8],
        size: u32,
    );
}
