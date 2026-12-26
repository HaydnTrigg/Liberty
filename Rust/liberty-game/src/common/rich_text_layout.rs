use crate::common::PositionNode;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RenderDisplayList;
use crate::common::RichTextContext;
use crate::common::StyleCollection;
use crate::common::TextAttributesNode;
use crate::common::TextJustify;
use crate::common::TextNode;
use crate::common::TextRenderAttributes;
use crate::common::TextRenderContext;
use crate::common::TextRenderContextFontDescription;
use crate::common::VisualSize;
use crate::common::rdl_node::utf16_units;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RICH_TEXT_LAYOUT_STANDARD_FONTS: RefCell<Vec<Rc<RichTextLayoutStandardFont>>> = RefCell::new(RichTextLayout::initial_standard_fonts());
    static RICH_TEXT_LAYOUT_INITIALIZED: Cell<bool> = const { Cell::new(false) };
    static RICH_TEXT_LAYOUT_TEXT_SCALE: Cell<f32> = const { Cell::new(1.0) };
    static RICH_TEXT_LAYOUT_IMAGE_SCALE: Cell<f32> = const { Cell::new(1.0) };
}

#[derive(Clone, Copy)]
pub struct RichTextArea {
    pub x: i32,
    pub y: i32,
    pub width: i32,
}

pub struct RichTextLayout;

impl RichTextLayout {
    pub fn with_standard_fonts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<RichTextLayoutStandardFont>>>) -> R,
    ) -> R {
        RICH_TEXT_LAYOUT_STANDARD_FONTS.with(f)
    }
    pub const UNICODE_FACE: &str = "Arial Unicode MS";
    pub const DISPLAY_FACE: &str = "Vibrocentric";
    pub const STANDARD_FONT_COUNT: i32 = 32;
    pub fn initialized() -> bool {
        RICH_TEXT_LAYOUT_INITIALIZED.with(Cell::get)
    }
    pub fn set_initialized(value: bool) {
        RICH_TEXT_LAYOUT_INITIALIZED.with(|cell| cell.set(value));
    }
    pub fn text_scale() -> f32 {
        RICH_TEXT_LAYOUT_TEXT_SCALE.with(Cell::get)
    }
    pub fn set_text_scale(value: f32) {
        RICH_TEXT_LAYOUT_TEXT_SCALE.with(|cell| cell.set(value));
    }
    pub fn image_scale() -> f32 {
        RICH_TEXT_LAYOUT_IMAGE_SCALE.with(Cell::get)
    }
    pub fn set_image_scale(value: f32) {
        RICH_TEXT_LAYOUT_IMAGE_SCALE.with(|cell| cell.set(value));
    }
    pub const TEXT_SCREEN_HEIGHT: f32 = 768.0;
    pub const IMAGE_SCREEN_HEIGHT: f32 = 600.0;
    pub const ELLIPSIS_FONT: u8 = 16;
    fn initial_standard_fonts() -> Vec<Rc<RichTextLayoutStandardFont>> {
        (0..RichTextLayout::STANDARD_FONT_COUNT)
            .map(|index| match index % 4 {
                0 => RichTextLayoutStandardFont::new(RichTextLayout::UNICODE_FACE.to_string(), 22),
                1 => RichTextLayoutStandardFont::new(RichTextLayout::UNICODE_FACE.to_string(), 26),
                2 => RichTextLayoutStandardFont::new(RichTextLayout::DISPLAY_FACE.to_string(), 16),
                _ => RichTextLayoutStandardFont::new(RichTextLayout::DISPLAY_FACE.to_string(), 18),
            })
            .collect()
    }
    pub fn initialize(height: i32) {
        if RichTextLayout::initialized() {
            RichTextLayout::shutdown();
        }
        RichTextLayout::set_text_scale(height as f32 / RichTextLayout::TEXT_SCREEN_HEIGHT);
        RichTextLayout::set_image_scale(height as f32 / RichTextLayout::IMAGE_SCREEN_HEIGHT);
        let shadow = FloatConversion::float_to_int(
            RichTextLayout::text_scale() + RichTextLayout::text_scale(),
        );
        RichTextContext::set_drop_shadow_offset(shadow, shadow);
        RichTextLayout::set_initialized(true);
    }
    pub fn reinitialize_fonts() {
        for font_index in 0..RichTextLayout::STANDARD_FONT_COUNT {
            RichTextContext::release_font(font_index);
            let description = RichTextLayout::with_standard_fonts(|fonts| {
                fonts.borrow()[font_index as usize].description.clone()
            });
            RichTextContext::set_font(font_index, &description, RichTextLayout::text_scale());
        }
    }
    pub fn set_standard_font(index: i32, description: &Rc<TextRenderContextFontDescription>) {
        let font =
            RichTextLayout::with_standard_fonts(|fonts| fonts.borrow()[index as usize].clone());
        *font.name.borrow_mut() = description.name.borrow().clone();
        *font.description.name.borrow_mut() = font.name.borrow().clone();
        font.description.bold.set(description.bold.get());
        font.description.italic.set(description.italic.get());
        font.description.underline.set(description.underline.get());
        font.description.height.set(description.height.get());
    }
    pub fn shutdown() {
        for font_index in 0..RichTextLayout::STANDARD_FONT_COUNT {
            RichTextContext::release_font(font_index);
        }
        RichTextLayout::set_initialized(false);
    }
    pub fn layout(
        context: &Rc<dyn TextRenderContext>,
        source: &Rc<dyn RenderDisplayList>,
        destination: &Rc<dyn RenderDisplayList>,
        area: RichTextArea,
        single_line: bool,
        wrap: bool,
    ) -> i32 {
        let RichTextArea { x, y, mut width } = area;
        let mut split_halves: Vec<Rc<dyn RdlNode>> = Vec::new();
        context.push_state();

        let max_width = width;
        let ellipsis: Rc<dyn RdlNode> = TextNode::new_new_text_length("...", -1);
        let ellipsis_font = TextRenderAttributes::new();
        ellipsis_font.value.set(0);
        ellipsis_font.set_flags(RichTextLayout::ELLIPSIS_FONT);
        let ellipsis_attributes: Rc<dyn RdlNode> =
            TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                &ellipsis_font,
                0xFF,
                0,
            );

        context.push_state();
        ellipsis_attributes.execute(context, false);
        let ellipsis_size = VisualSize::new();
        ellipsis.get_visual_size(context, &ellipsis_size);
        context.pop_state();

        if single_line && ellipsis_size.width.get() < width {
            width -= ellipsis_size.width.get();
        }

        let mut node: Option<Rc<dyn RdlNode>> = None;
        let mut justify = TextJustify::Left;
        let mut line: Vec<Rc<RichTextLayoutLineItem>> = Vec::new();
        let mut remaining = width;
        let mut line_y = y;
        let mut ranges: Vec<Rc<RichTextLayoutNodeRange>> = Vec::new();
        ranges.push(RichTextLayoutNodeRange::new(source));

        while !ranges.is_empty() || node.is_some() || !line.is_empty() {
            let mut line_full = false;

            if node.is_none() && !ranges.is_empty() {
                let range = ranges.last().expect("Stack empty.").clone();
                if range.next_index.get() as usize == range.nodes.len() {
                    ranges.pop();
                    continue;
                }
                let next = range.next_index.get();
                range.next_index.set(next + 1);
                let current = range.nodes[next as usize].required_node();
                node = Some(current.clone());

                if let Some(reference) = current.to_rdl_reference_node() {
                    ranges.push(RichTextLayoutNodeRange::new(&reference.get_list()));
                    node = None;
                    continue;
                }
                if let Some(style) = current.to_style_node() {
                    ranges.push(RichTextLayoutNodeRange::new(&StyleCollection::get_style(
                        style.get_style_id(),
                    )));
                    node = None;
                    continue;
                }
            }

            if let Some(current) = node.clone() {
                let paragraph = current.to_paragraph_node();
                let justify_node = current.to_justify_node();
                if paragraph.is_some() {
                    current.execute(context, false);
                    let size = VisualSize::new();
                    current.get_visual_size(context, &size);
                    line.push(RichTextLayoutLineItem::new_item(
                        size,
                        current.clone(),
                        true,
                    ));
                    node = None;
                } else if let Some(justify_node) = justify_node {
                    justify = justify_node.get_justify();
                    current.execute(context, false);
                    node = None;
                    continue;
                } else {
                    let size = VisualSize::new();
                    current.get_visual_size(context, &size);
                    if size.width.get() <= remaining {
                        current.execute(context, false);
                        line.push(RichTextLayoutLineItem::new_item(
                            size.clone(),
                            current.clone(),
                            false,
                        ));
                        remaining -= size.width.get();
                        node = None;
                        continue;
                    }

                    let mut first: Option<Rc<dyn RdlNode>> = None;
                    let mut second: Option<Rc<dyn RdlNode>> = None;
                    if !single_line
                        && wrap
                        && current.split_at_size(context, remaining, false, &mut first, &mut second)
                    {
                        let first = first.expect("The split produced no first half.");
                        let second = second.expect("The split produced no second half.");
                        split_halves.push(first.clone());
                        split_halves.push(second.clone());
                        first.get_visual_size(context, &size);
                        line.push(RichTextLayoutLineItem::new_item(size.clone(), first, false));
                        node = Some(second);
                    } else if !single_line && remaining != width && wrap {
                    } else if current.split_at_size(
                        context,
                        remaining,
                        true,
                        &mut first,
                        &mut second,
                    ) {
                        let first = first.expect("The split produced no first half.");
                        let second = second.expect("The split produced no second half.");
                        split_halves.push(first.clone());
                        split_halves.push(second.clone());
                        first.get_visual_size(context, &size);
                        line.push(RichTextLayoutLineItem::new_item(size.clone(), first, false));
                        node = Some(second);
                    } else {
                        if !single_line {
                            line.push(RichTextLayoutLineItem::new_item(
                                size.clone(),
                                current.clone(),
                                false,
                            ));
                        }
                        node = None;
                    }
                    line_full = true;
                }
            }

            if single_line && line_full {
                if ellipsis_size.width.get() >= max_width {
                    line.clear();
                }
                line.push(RichTextLayoutLineItem::new_item(
                    VisualSize::new(),
                    ellipsis_attributes.clone(),
                    false,
                ));
                line.push(RichTextLayoutLineItem::new_item(
                    ellipsis_size.clone(),
                    ellipsis.clone(),
                    false,
                ));
            }

            let mut above = 0;
            let mut below = 0;
            let mut line_width = 0;
            for item in &line {
                if item.size.height.get() - item.size.ascent.get() > below {
                    below = item.size.height.get() - item.size.ascent.get();
                }
                if item.size.ascent.get() > above {
                    above = item.size.ascent.get();
                }
                line_width += item.size.width.get();
            }

            let mut item_x = match justify {
                TextJustify::Left => x,
                TextJustify::Center => x + (max_width - line_width) / 2,
                TextJustify::Right => x + max_width - line_width,
            };

            for item in &line {
                if !item.paragraph {
                    if item.size.width.get() > 0 {
                        let position = PositionNode::new();
                        position.set_position_y((line_y + above - item.size.ascent.get()) as f32);
                        position.set_relative_y(false);
                        position.set_position_x(item_x as f32);
                        position.set_relative_x(false);
                        let position: Rc<dyn RdlNode> = position;
                        destination
                            .render_display_list_base()
                            .nodes
                            .borrow_mut()
                            .push(RdlEntry::new(&position));
                    }
                    destination
                        .render_display_list_base()
                        .nodes
                        .borrow_mut()
                        .push(RdlEntry::new(&item.node));
                }
                item_x += item.size.width.get();
            }

            line_y += above + below;
            line.clear();
            remaining = width;
            if single_line {
                break;
            }
        }

        for half in &split_halves {
            half.delete();
        }
        context.pop_state();

        line_y - y
    }
    pub fn compare_text(
        first: &Rc<dyn RenderDisplayList>,
        second: &Rc<dyn RenderDisplayList>,
        case_sensitive: bool,
    ) -> i32 {
        let first_nodes = first.render_display_list_base().nodes.borrow().clone();
        let second_nodes = second.render_display_list_base().nodes.borrow().clone();
        let mut first_index = 0;
        let mut second_index = 0;
        let mut text_first: Option<Vec<u16>> = None;
        let mut at_first = 0;
        let mut length_first = 0;
        let mut text_second: Option<Vec<u16>> = None;
        let mut at_second = 0;
        let mut length_second = 0;

        loop {
            while text_first.is_none() && first_index < first_nodes.len() {
                let node = first_nodes[first_index].required_node();
                let text_node = node.to_text_node();
                let text_span_node = node.to_text_span_node();
                if let Some(text_node) = text_node {
                    let text = utf16_units(&text_node.text.borrow());
                    length_first = text.len() as i32;
                    if length_first != 0 {
                        text_first = Some(text);
                        at_first = 0;
                    }
                } else if let Some(text_span_node) = text_span_node {
                    text_first = text_span_node.get_text().map(|text| utf16_units(&text));
                    at_first = 0;
                    length_first = text_span_node.get_text_length();
                }
                first_index += 1;
            }
            while text_second.is_none() && second_index < second_nodes.len() {
                let node = second_nodes[second_index].required_node();
                let text_node = node.to_text_node();
                let text_span_node = node.to_text_span_node();
                if let Some(text_node) = text_node {
                    let text = utf16_units(&text_node.text.borrow());
                    length_second = text.len() as i32;
                    if length_second != 0 {
                        text_second = Some(text);
                        at_second = 0;
                        break;
                    }
                } else if let Some(text_span_node) = text_span_node {
                    text_second = text_span_node.get_text().map(|text| utf16_units(&text));
                    at_second = 0;
                    length_second = text_span_node.get_text_length();
                    break;
                }
                second_index += 1;
            }

            let Some(second_text) = text_second.as_ref() else {
                return if text_first.is_some() { 1 } else { 0 };
            };
            let Some(first_text) = text_first.as_ref() else {
                return -1;
            };
            while length_first > 0 && length_second > 0 {
                let first_unit = first_text[at_first];
                let second_unit = second_text[at_second];
                let difference = if case_sensitive {
                    first_unit as i32 - second_unit as i32
                } else {
                    RichTextLayout::ascii_lower(first_unit)
                        - RichTextLayout::ascii_lower(second_unit)
                };
                if difference != 0 {
                    return difference;
                }
                at_first += 1;
                at_second += 1;
                length_first -= 1;
                length_second -= 1;
            }
            if length_first <= 0 {
                text_first = None;
                length_first = 0;
            }
            if length_second <= 0 {
                text_second = None;
                length_second = 0;
            }
        }
    }
    pub fn ascii_lower(character: u16) -> i32 {
        if (b'A' as u16..=b'Z' as u16).contains(&character) {
            character as i32 + 32
        } else {
            character as i32
        }
    }
}

pub struct RichTextLayoutStandardFont {
    pub this: Weak<Self>,
    pub description: Rc<TextRenderContextFontDescription>,
    pub name: RefCell<Option<String>>,
}

impl RichTextLayoutStandardFont {
    pub fn new(face: String, height: i32) -> Rc<Self> {
        let font = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            description: TextRenderContextFontDescription::new(),
            name: RefCell::new(Some("".to_string())),
        });
        *font.name.borrow_mut() = Some(face);
        *font.description.name.borrow_mut() = font.name.borrow().clone();
        font.description.height.set(height);
        font.description.bold.set(false);
        font.description.italic.set(false);
        font.description.underline.set(false);
        font
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct RichTextLayoutLineItem {
    pub this: Weak<Self>,
    pub size: Rc<VisualSize>,
    pub node: Rc<dyn RdlNode>,
    pub paragraph: bool,
}

impl RichTextLayoutLineItem {
    pub fn new() -> Rc<Self> {
        RichTextLayoutLineItem::new_item(VisualSize::new(), TextNode::new(), false)
    }
    fn new_item(size: Rc<VisualSize>, node: Rc<dyn RdlNode>, paragraph: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            size,
            node,
            paragraph,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct RichTextLayoutNodeRange {
    pub this: Weak<Self>,
    pub nodes: Vec<Rc<RdlEntry>>,
    pub next_index: Cell<i32>,
}

impl RichTextLayoutNodeRange {
    pub fn new(list: &Rc<dyn RenderDisplayList>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nodes: list.render_display_list_base().nodes.borrow().clone(),
            next_index: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
