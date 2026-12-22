use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderAttributes;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TextAttributesNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    pub attributes: Rc<TextRenderAttributes>,
    pub mask: Cell<u32>,
    pub default_mask: Cell<u32>,
}

impl TextAttributesNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            attributes: TextRenderAttributes::duplicate(&TextRenderAttributes::initial()),
            mask: Cell::new(0),
            default_mask: Cell::new(0),
        })
    }
    pub fn new_new_attributes_new_mask_new_default_mask(
        new_attributes: &Rc<TextRenderAttributes>,
        new_mask: u32,
        new_default_mask: u32,
    ) -> Rc<Self> {
        let node = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            attributes: TextRenderAttributes::new(),
            mask: Cell::new(0),
            default_mask: Cell::new(0),
        });
        node.set_attributes(new_attributes, new_mask);
        node.default_mask.set(new_default_mask);
        node
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_attributes(&self, new_attributes: &Rc<TextRenderAttributes>, new_mask: u32) {
        self.mask.set(new_mask);
        self.attributes
            .value
            .set(new_attributes.value.get() & new_mask);
    }
}

impl RdlNode for TextAttributesNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn destruct(&self) {}
    fn execute(&self, context: &Rc<dyn TextRenderContext>, _render: bool) {
        let current =
            TextRenderAttributes::duplicate(&context.text_render_context_base().current_attributes);
        let defaults = context.get_default_attributes();
        let result = TextRenderAttributes::new();
        let default_mask = self.default_mask.get();
        let mask = self.mask.get();
        result.value.set(
            (((self.attributes.value.get() & !default_mask)
                | (defaults.value.get() & default_mask))
                & mask)
                | (current.value.get() & !mask),
        );
        context.set_current_attributes(&result);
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
        Some(
            TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                &self.attributes,
                self.mask.get(),
                self.default_mask.get(),
            ),
        )
    }
    fn to_text_attributes_node(&self) -> Option<Rc<TextAttributesNode>> {
        Some(self.rc())
    }
}
