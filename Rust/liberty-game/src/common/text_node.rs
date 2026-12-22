use crate::common::RdlNode;
use crate::common::RdlNodeBase;
use crate::common::TextRenderContext;
use crate::common::VisualSize;
use crate::common::rdl_node::utf16_length;
use crate::common::rdl_node::utf16_prefix;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TextNode {
    pub this: Weak<Self>,
    pub base: RdlNodeBase,
    pub text: RefCell<String>,
}

impl TextNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlNodeBase::new(),
            text: RefCell::new("".to_string()),
        })
    }
    pub fn new_new_text_length(new_text: &str, length: i32) -> Rc<Self> {
        let node = TextNode::new();
        node.set_text(new_text, length);
        node
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_text(&self, new_text: &str, length: i32) {
        let mut count = utf16_length(new_text);
        if length >= 0 && length < count {
            count = length;
        }
        *self.text.borrow_mut() = utf16_prefix(new_text, count as usize);
    }
    pub fn append_text(&self, more_text: &str, length: i32) {
        let mut count = utf16_length(more_text);
        if (length as u32) < (count as u32) {
            count = length;
        }
        let more = utf16_prefix(more_text, count as usize);
        self.text.borrow_mut().push_str(&more);
    }
}

impl RdlNode for TextNode {
    fn rdl_node_base(&self) -> &RdlNodeBase {
        &self.base
    }
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode> {
        self.rc()
    }
    fn destruct(&self) {}
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        let text = self.text.borrow().clone();
        context.execute_text(Some(&text), render, utf16_length(&text));
    }
    fn update(&self, _delta: f32) {}
    fn get_visual_size(&self, context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>) {
        let text = self.text.borrow().clone();
        context.get_text_visual_size(Some(&text), size, utf16_length(&text));
    }
    fn get_element_size(&self, size: &mut i32) {
        *size = utf16_length(&self.text.borrow());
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
            utf16_length(&text),
            context,
            size,
            split_anywhere,
            first,
            second,
        )
    }
    fn clone(&self) -> Option<Rc<dyn RdlNode>> {
        let text = self.text.borrow().clone();
        Some(TextNode::new_new_text_length(&text, utf16_length(&text)))
    }
    fn to_text_node(&self) -> Option<Rc<TextNode>> {
        Some(self.rc())
    }
}
