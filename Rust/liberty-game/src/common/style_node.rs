use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::StyleCollection;
use crate::common::TextRenderContext;
use crate::common::TextStyle;
use crate::common::VisualSize;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StyleNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    style_id: Cell<TextStyle>,
}

impl StyleNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            style_id: Cell::new(Default::default()),
        })
    }
    pub fn new_new_style_id(new_style_id: TextStyle) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            style_id: Cell::new(new_style_id),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_style_id(&self) -> TextStyle {
        self.style_id.get()
    }
    pub fn set_style_id(&self, new_style_id: TextStyle) {
        self.style_id.set(new_style_id);
    }
}

impl RdlNode for StyleNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        StyleCollection::get_style(self.style_id.get()).execute(context, render);
    }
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
        Some(StyleNode::new_new_style_id(self.style_id.get()))
    }
    fn to_style_node(&self) -> Option<Rc<StyleNode>> {
        Some(self.rc())
    }
}
