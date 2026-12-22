use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::RenderDisplayList;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use liberty_platform::FloatConversion;
use std::rc::Rc;
use std::rc::Weak;

pub struct RdlReferenceNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    list: Rc<dyn RenderDisplayList>,
}

impl RdlReferenceNode {
    pub fn new(display_list: Rc<dyn RenderDisplayList>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            list: display_list,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_list(&self) -> Rc<dyn RenderDisplayList> {
        self.list.clone()
    }
}

impl RdlNode for RdlReferenceNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        self.list.execute(context, render);
    }
    fn update(&self, delta: f32) {
        self.list.update(delta);
    }
    fn get_visual_size(&self, _context: &Rc<dyn TextRenderContext>, _size: &Rc<VisualSize>) {}
    fn get_element_size(&self, size: &mut i32) {
        *size = self.list.get_element_count();
    }
    fn get_element_position(
        &self,
        element: i32,
        context: &Rc<dyn TextRenderContext>,
        position: &mut i32,
    ) {
        let mut x = 0.0;
        let mut y = 0.0;
        let mut height = 0.0;
        if self
            .list
            .get_element_position(context, element, &mut x, &mut y, &mut height)
        {
            *position = FloatConversion::float_to_int(x);
        } else {
            *position = 0;
        }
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
        Some(RdlReferenceNode::new(self.list.clone()))
    }
    fn to_rdl_reference_node(&self) -> Option<Rc<RdlReferenceNode>> {
        Some(self.rc())
    }
}
