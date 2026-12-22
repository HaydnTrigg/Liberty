use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::RichTextLayout;
use crate::common::TextRenderContext;
use crate::common::TextRenderContextImage;
use crate::common::VisualSize;
use liberty_platform::FloatConversion;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ImageNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    image: RefCell<Option<Rc<dyn TextRenderContextImage>>>,
}

impl ImageNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            image: RefCell::new(Default::default()),
        })
    }
    pub fn new_new_image(new_image: Option<Rc<dyn TextRenderContextImage>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            image: RefCell::new(new_image),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn image(&self) -> Rc<dyn TextRenderContextImage> {
        self.image
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The node has no image."))
    }
}

impl RdlNode for ImageNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn destruct(&self) {
        *self.image.borrow_mut() = None;
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        context.execute_image(&self.image(), render);
    }
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, _context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        let image = self.image.borrow().clone();
        if let Some(image) = image {
            let base = image.text_render_context_image_base();
            size.width.set(FloatConversion::float_to_int(
                RichTextLayout::image_scale() * base.width.get(),
            ));
            size.height.set(FloatConversion::float_to_int(
                RichTextLayout::image_scale() * base.height.get(),
            ));
            size.ascent.set(size.height.get());
            size.descent.set(0);
        } else {
            size.width.set(0);
            size.height.set(0);
            size.ascent.set(0);
            size.descent.set(0);
        }
    }
    fn get_element_size(&self, size: &mut i32) {
        *size = if self.image.borrow().is_some() { 1 } else { 0 };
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
        Some(ImageNode::new_new_image(self.image.borrow().clone()))
    }
}
