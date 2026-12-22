use crate::common::JustifyNode;
use crate::common::ParagraphNode;
use crate::common::PositionNode;
use crate::common::RdlReferenceNode;
use crate::common::StyleNode;
use crate::common::TextAttributesNode;
use crate::common::TextNode;
use crate::common::TextRenderContext;
use crate::common::TextSpanNode;
use crate::common::VisualSize;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct RdlNodeBase;

impl RdlNodeBase {
    pub fn new() -> Self {
        Self
    }
    pub fn split_text(
        text: &str,
        length: i32,
        context: &Rc<dyn TextRenderContext>,
        width: i32,
        split_anywhere: bool,
        first: &mut Option<Rc<dyn RdlNode>>,
        second: &mut Option<Rc<dyn RdlNode>>,
    ) -> bool {
        let mut fit = 0;
        context.get_text_fit(Some(text), width, &mut fit, length);
        if fit < length {
            let units = utf16_units(text);
            if !split_anywhere {
                while fit > 0 && !is_white_space(units[(fit - 1) as usize]) {
                    fit -= 1;
                }
            }
            if fit != 0 {
                *first = Some(TextNode::new_new_text_length(text, fit));
                *second = Some(TextNode::new_new_text_length(
                    &utf16_substring(&units, fit as usize, units.len()),
                    length - fit,
                ));
                return true;
            }
        }
        *second = None;
        *first = None;
        false
    }
}

pub trait RdlNode: Any {
    fn rdl_node_base(&self) -> &RdlNodeBase;
    fn rdl_node_rc(&self) -> Rc<dyn RdlNode>;
    fn destruct(&self) {
        rdl_node_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool);
    fn update(&self, delta: f32);
    fn get_visual_size(&self, context: &Rc<dyn TextRenderContext>, size: &Rc<VisualSize>);
    fn get_element_size(&self, size: &mut i32);
    fn get_element_position(
        &self,
        element: i32,
        context: &Rc<dyn TextRenderContext>,
        position: &mut i32,
    );
    fn split_at_size(
        &self,
        context: &Rc<dyn TextRenderContext>,
        size: i32,
        split_anywhere: bool,
        first: &mut Option<Rc<dyn RdlNode>>,
        second: &mut Option<Rc<dyn RdlNode>>,
    ) -> bool;
    fn clone(&self) -> Option<Rc<dyn RdlNode>>;
    fn to_text_node(&self) -> Option<Rc<TextNode>> {
        rdl_node_to_text_node(self)
    }
    fn to_text_attributes_node(&self) -> Option<Rc<TextAttributesNode>> {
        rdl_node_to_text_attributes_node(self)
    }
    fn to_position_node(&self) -> Option<Rc<PositionNode>> {
        rdl_node_to_position_node(self)
    }
    fn to_paragraph_node(&self) -> Option<Rc<ParagraphNode>> {
        rdl_node_to_paragraph_node(self)
    }
    fn to_justify_node(&self) -> Option<Rc<JustifyNode>> {
        rdl_node_to_justify_node(self)
    }
    fn to_style_node(&self) -> Option<Rc<StyleNode>> {
        rdl_node_to_style_node(self)
    }
    fn to_rdl_reference_node(&self) -> Option<Rc<RdlReferenceNode>> {
        rdl_node_to_rdl_reference_node(self)
    }
    fn to_text_span_node(&self) -> Option<Rc<TextSpanNode>> {
        rdl_node_to_text_span_node(self)
    }
}

pub fn rdl_node_destruct<This: RdlNode + ?Sized>(_this: &This) {}

pub fn rdl_node_to_text_node<This: RdlNode + ?Sized>(_this: &This) -> Option<Rc<TextNode>> {
    None
}

pub fn rdl_node_to_text_attributes_node<This: RdlNode + ?Sized>(
    _this: &This,
) -> Option<Rc<TextAttributesNode>> {
    None
}

pub fn rdl_node_to_position_node<This: RdlNode + ?Sized>(_this: &This) -> Option<Rc<PositionNode>> {
    None
}

pub fn rdl_node_to_paragraph_node<This: RdlNode + ?Sized>(
    _this: &This,
) -> Option<Rc<ParagraphNode>> {
    None
}

pub fn rdl_node_to_justify_node<This: RdlNode + ?Sized>(_this: &This) -> Option<Rc<JustifyNode>> {
    None
}

pub fn rdl_node_to_style_node<This: RdlNode + ?Sized>(_this: &This) -> Option<Rc<StyleNode>> {
    None
}

pub fn rdl_node_to_rdl_reference_node<This: RdlNode + ?Sized>(
    _this: &This,
) -> Option<Rc<RdlReferenceNode>> {
    None
}

pub fn rdl_node_to_text_span_node<This: RdlNode + ?Sized>(
    _this: &This,
) -> Option<Rc<TextSpanNode>> {
    None
}

pub(crate) fn utf16_units(text: &str) -> Vec<u16> {
    text.encode_utf16().collect()
}

pub(crate) fn utf16_length(text: &str) -> i32 {
    text.encode_utf16().count() as i32
}

pub(crate) fn utf16_substring(units: &[u16], start: usize, end: usize) -> String {
    String::from_utf16_lossy(&units[start..end])
}

pub(crate) fn utf16_prefix(text: &str, count: usize) -> String {
    let units: Vec<u16> = text.encode_utf16().take(count).collect();
    String::from_utf16_lossy(&units)
}

pub(crate) fn is_white_space(unit: u16) -> bool {
    char::from_u32(unit as u32).is_some_and(char::is_whitespace)
}
