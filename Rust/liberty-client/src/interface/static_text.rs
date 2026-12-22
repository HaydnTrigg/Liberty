use crate::interface::TextWindow;
use crate::interface::TextWindowBase;
use std::rc::Rc;

pub struct StaticTextBase {
    pub base: TextWindowBase,
}

impl StaticTextBase {
    pub fn new() -> Self {
        Self {
            base: TextWindowBase::new(),
        }
    }
}

impl Default for StaticTextBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait StaticText: TextWindow {
    fn static_text_base(&self) -> &StaticTextBase;
    fn static_text_rc(&self) -> Rc<dyn StaticText>;
}
