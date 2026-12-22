use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PositionNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    relative_x: Cell<bool>,
    relative_y: Cell<bool>,
    y: Cell<f32>,
    x: Cell<f32>,
}

impl PositionNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            relative_x: Cell::new(Default::default()),
            relative_y: Cell::new(Default::default()),
            y: Cell::new(Default::default()),
            x: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_position_x(&self) -> f32 {
        self.x.get()
    }
    pub fn get_position_y(&self) -> f32 {
        self.y.get()
    }
    pub fn set_position_x(&self, x: f32) {
        self.x.set(x);
    }
    pub fn set_position_y(&self, y: f32) {
        self.y.set(y);
    }
    pub fn set_position(&self, x: f32, y: f32) {
        self.x.set(x);
        self.y.set(y);
    }
    pub fn is_relative_x(&self) -> bool {
        self.relative_x.get()
    }
    pub fn is_relative_y(&self) -> bool {
        self.relative_y.get()
    }
    pub fn set_relative_x(&self, relative: bool) {
        self.relative_x.set(relative);
    }
    pub fn set_relative_y(&self, relative: bool) {
        self.relative_y.set(relative);
    }
}

impl RdlNode for PositionNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, _render: bool) {
        let mut x = self.x.get();
        if self.relative_x.get() {
            x += context.get_position_x() as f32;
        }
        let mut y = self.y.get();
        if self.relative_y.get() {
            y += context.get_position_y() as f32;
        }
        context.set_position(
            FloatConversion::float_to_int(x),
            FloatConversion::float_to_int(y),
        );
    }
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, _context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        size.width.set(if self.relative_x.get() {
            FloatConversion::float_to_int(self.x.get())
        } else {
            0
        });
        size.height.set(if self.relative_y.get() {
            FloatConversion::float_to_int(self.y.get())
        } else {
            0
        });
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
        let node = PositionNode::new();
        node.set_relative_x(self.relative_x.get());
        node.set_relative_y(self.relative_y.get());
        node.set_position(self.x.get(), self.y.get());
        Some(node)
    }
    fn to_position_node(&self) -> Option<Rc<PositionNode>> {
        Some(self.rc())
    }
}
