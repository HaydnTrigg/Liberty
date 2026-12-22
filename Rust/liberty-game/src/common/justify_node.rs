use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextJustify;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JustifyNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    justify: Cell<TextJustify>,
}

impl JustifyNode {
    pub fn new(new_justify: TextJustify) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            justify: Cell::new(new_justify),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_justify(&self) -> TextJustify {
        self.justify.get()
    }
    pub fn set_justify(&self, new_justify: TextJustify) {
        self.justify.set(new_justify);
    }
}

impl RdlNode for JustifyNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, _context: &Rc<dyn TextRenderContext>, _render: bool) {}
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, _context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        size.width.set(0);
        size.height.set(0);
        size.ascent.set(0);
        size.descent.set(0);
    }
    fn get_element_size(&self, size: &mut i32) {
        *size = 0;
    }
    fn get_element_position(
        &self,
        _element: i32,
        _context: &Rc<dyn TextRenderContext>,
        position: &mut i32,
    ) {
        *position = 0;
    }
    fn split_at_size(
        &self,
        _context: &Rc<dyn TextRenderContext>,
        _size: i32,
        _split_anywhere: bool,
        first: &mut Option<Rc<dyn RdlNode>>,
        second: &mut Option<Rc<dyn RdlNode>>,
    ) -> bool {
        *second = None;
        *first = None;
        false
    }
    fn clone(&self) -> Option<Rc<dyn RdlNode>> {
        Some(JustifyNode::new(self.justify.get()))
    }
    fn to_justify_node(&self) -> Option<Rc<JustifyNode>> {
        Some(self.rc())
    }
}
