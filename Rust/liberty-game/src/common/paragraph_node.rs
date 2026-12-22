use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ParagraphNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
}

impl ParagraphNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RdlNode for ParagraphNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, _context: &Rc<dyn TextRenderContext>, _render: bool) {}
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        size.width.set(0);
        size.height.set(context.get_cell_height());
        let mut ascent = size.ascent.get();
        let mut descent = size.descent.get();
        context.get_font_metrics(&mut ascent, &mut descent);
        size.ascent.set(ascent);
        size.descent.set(descent);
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
        Some(ParagraphNode::new())
    }
    fn to_paragraph_node(&self) -> Option<Rc<ParagraphNode>> {
        Some(self.rc())
    }
}
