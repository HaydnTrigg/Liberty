use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AttributeStackNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    operation: AttributeStackNodeOperation,
}

impl AttributeStackNode {
    pub const PUSH_DEFAULTS: AttributeStackNodeOperation = AttributeStackNodeOperation::Push;
    pub const POP_DEFAULTS: AttributeStackNodeOperation = AttributeStackNodeOperation::Pop;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            operation: AttributeStackNodeOperation::None,
        })
    }
    pub fn new_operation(operation: AttributeStackNodeOperation) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            operation,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RdlNode for AttributeStackNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, _render: bool) {
        match self.operation {
            AttributeStackNodeOperation::Push => context.push_default_attributes(),
            AttributeStackNodeOperation::Pop => context.pop_default_attributes(),
            AttributeStackNodeOperation::Clear => context.clear_default_attributes(),
            AttributeStackNodeOperation::None => {}
        }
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
        Some(AttributeStackNode::new_operation(self.operation))
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AttributeStackNodeOperation {
    #[default]
    Push = 0,
    Pop = 1,
    Clear = 2,
    None = 3,
}
