use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use crate::common::rdl_node::utf16_length;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TextSpanNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    text: RefCell<String>,
    length: Cell<i32>,
}

impl TextSpanNode {
    pub fn new(new_text: &str, new_length: i32) -> Rc<Self> {
        let node = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            text: RefCell::new(String::new()),
            length: Cell::new(0),
        });
        node.set_text(new_text.to_string(), new_length);
        node
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_text(&self) -> Option<String> {
        Some(self.text.borrow().clone())
    }
    pub fn get_text_length(&self) -> i32 {
        self.length.get()
    }
    pub fn set_text(&self, new_text: String, new_length: i32) {
        let mut new_length = new_length;
        if new_length < 0 {
            new_length = utf16_length(&new_text);
        }
        *self.text.borrow_mut() = new_text;
        self.length.set(new_length);
    }
}

impl RdlNode for TextSpanNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        let text = self.text.borrow().clone();
        context.execute_text(Some(&text), render, self.length.get());
    }
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        let text = self.text.borrow().clone();
        context.get_text_visual_size(Some(&text), size, self.length.get());
    }
    fn get_element_size(&self, size: &mut i32) {
        *size = self.length.get();
    }
    fn get_element_position(
        &self,
        element: i32,
        context: &Rc<dyn TextRenderContext>,
        position: &mut i32,
    ) {
        let mut size = 0;
        self.get_element_size(&mut size);
        if element >= 0 && element < size {
            let visual = VisualSize::new();
            let text = self.text.borrow().clone();
            context.get_text_visual_size(Some(&text), &visual, element);
            *position = visual.width.get();
        } else {
            *position = 0;
        }
    }
    fn split_at_size(
        &self,
        context: &Rc<dyn TextRenderContext>,
        size: i32,
        split_anywhere: bool,
        first: &mut Option<Rc<dyn RdlNode>>,
        second: &mut Option<Rc<dyn RdlNode>>,
    ) -> bool {
        let text = self.text.borrow().clone();
        RdlNodeBase::split_text(
            &text,
            self.length.get(),
            context,
            size,
            split_anywhere,
            first,
            second,
        )
    }
    fn clone(&self) -> Option<Rc<dyn RdlNode>> {
        let text = self.text.borrow().clone();
        Some(TextSpanNode::new(&text, self.length.get()))
    }
    fn to_text_span_node(&self) -> Option<Rc<TextSpanNode>> {
        Some(self.rc())
    }
}
