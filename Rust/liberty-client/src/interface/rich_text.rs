use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::text::TextLibrary;
use liberty_game::common::JustifyNode;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReader;
use liberty_game::common::RdlxReader;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextLayout;
use liberty_game::common::StringId;
use liberty_game::common::StyleCollection;
use liberty_game::common::TextAttributesNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderAttributes;
use liberty_game::common::TextRenderContextFontDescription;
use liberty_game::common::TextSpanNode;
use liberty_game::common::TextStyle;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

pub struct RichText;

impl RichText {
    pub const PARAGRAPH: &str = "<RDL><TEXT><PARA/></TEXT></RDL>";
    pub fn add_text_module(path: &str) {
        TextLibrary::add_module(path);
    }
    pub fn try_find_string(ids: StringId) -> Option<String> {
        TextLibrary::try_find_string(ids.0)
    }
    pub fn try_find_infocard(ids: StringId) -> Option<String> {
        TextLibrary::try_find_infocard(ids.0)
    }
    pub fn read_infocard(ids: StringId, list: &Rc<dyn RenderDisplayList>) -> bool {
        let text = match Self::try_find_infocard(ids) {
            Some(text) => match text.strip_prefix('\u{FEFF}') {
                Some(rest) => rest.to_string(),
                None => text,
            },
            None => match Self::try_find_string(ids) {
                Some(text) => text,
                None => return false,
            },
        };

        let length = text.encode_utf16().count() as u32;
        Self::read(&text, length, list, true);
        true
    }
    pub fn read_text(
        text: &str,
        length: u32,
        list: &Rc<dyn RenderDisplayList>,
        pointers: bool,
    ) -> bool {
        const CARRIAGE_RETURN: u16 = 0x0D;
        const LINE_FEED: u16 = 0x0A;
        const VERTICAL_TAB: u16 = 0x0B;
        let units: Vec<u16> = text.encode_utf16().collect();
        let mut start = 0usize;
        let mut position = 0usize;
        let end = length as usize;
        while position < end {
            let character = units[position];
            if character != CARRIAGE_RETURN && character != LINE_FEED && character != VERTICAL_TAB {
                position += 1;
                continue;
            }

            if start != position {
                Self::add_line_units(list, &units, start, position, pointers);
            } else if character != CARRIAGE_RETURN {
                let space = TextNode::new_new_text_length(" ", -1) as Rc<dyn RdlNode>;
                list.render_display_list_base()
                    .nodes
                    .borrow_mut()
                    .push(RdlEntry::new(&space));
            }
            let paragraph = ParagraphNode::new() as Rc<dyn RdlNode>;
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&paragraph));
            position += 1;
            if (character == CARRIAGE_RETURN && position < end && units[position] == LINE_FEED)
                || (character == LINE_FEED && position < end && units[position] == CARRIAGE_RETURN)
            {
                position += 1;
            }
            start = position;
        }
        if start < position {
            Self::add_line_units(list, &units, start, position, pointers);
        }
        true
    }
    pub fn read(text: &str, length: u32, list: &Rc<dyn RenderDisplayList>, pointers: bool) {
        let reader = RdlxReader::new();
        let bytes: Vec<u8> = text
            .encode_utf16()
            .take(length as usize)
            .flat_map(|unit| unit.to_le_bytes())
            .collect();
        if reader.read_buffer(list, &bytes, length.wrapping_mul(2)) {
            return;
        }
        Self::read_text(text, length, list, pointers);
    }
    pub fn load_fonts(name: Option<&str>) {
        let path = DataFolder::path(name.unwrap_or(""));
        let mut reader = IniReader::new();
        if !reader.open(&path) {
            return;
        }

        while reader.read_header() {
            if reader.is_header("TrueType") {
                while reader.read_value() {
                    if reader.is_value("font") {
                        let index = reader.get_int(0) as u32;
                        let face = reader.get_string(1);
                        let font_description = TextRenderContextFontDescription::new();
                        *font_description.name.borrow_mut() = Some(face);
                        font_description.height.set(reader.get_int(2));
                        font_description.bold.set(false);
                        font_description.italic.set(false);
                        font_description.underline.set(false);
                        if index < 32 {
                            RichTextLayout::set_standard_font(index as i32, &font_description);
                        }
                    }
                }
            } else if reader.is_header("Style") {
                let attributes = TextRenderAttributes::new_new_flags_new_color(0, 0xFFFFFF);
                let mut mask: u32 = 0;
                let list = RenderDisplayListBase::new_rc() as Rc<dyn RenderDisplayList>;
                let mut id = TextStyle::None;
                while reader.read_value() {
                    if reader.is_value("name") {
                        id = Self::style_id(&reader.value());
                    } else if reader.is_value("font") {
                        attributes.set_face(reader.get_int(0) as u8);
                        mask |= 0xF8;
                    } else if reader.is_value("bold") {
                        attributes.set_bold_bool(reader.get_bool(0));
                        mask |= 1;
                    } else if reader.is_value("italic") {
                        attributes.set_italic_bool(reader.get_bool(0));
                        mask |= 2;
                    } else if reader.is_value("underline") {
                        attributes.set_underline_bool(reader.get_bool(0));
                        mask |= 4;
                    } else if reader.is_value("color") {
                        attributes.set_r(reader.get_int(0) as u8);
                        attributes.set_g(reader.get_int(1) as u8);
                        attributes.set_b(reader.get_int(2) as u8);
                        mask |= 0xFFFFFF00;
                    } else if reader.is_value("justify") {
                        let value = reader.value();
                        let justify = if eq_ignore_case(&value, "left") {
                            Some(TextJustify::Left)
                        } else if eq_ignore_case(&value, "center") {
                            Some(TextJustify::Center)
                        } else if eq_ignore_case(&value, "right") {
                            Some(TextJustify::Right)
                        } else {
                            None
                        };
                        if let Some(justify) = justify {
                            let node = JustifyNode::new(justify) as Rc<dyn RdlNode>;
                            list.render_display_list_base()
                                .nodes
                                .borrow_mut()
                                .push(RdlEntry::new(&node));
                        }
                    }
                }
                let node = TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                    &attributes,
                    mask,
                    0,
                ) as Rc<dyn RdlNode>;
                list.render_display_list_base()
                    .nodes
                    .borrow_mut()
                    .push(RdlEntry::new(&node));
                StyleCollection::set_style(id, &list);
                list.delete();
            }
        }
    }
    pub fn remove_last_paragraph(list: &Rc<dyn RenderDisplayList>) {
        let nodes = list.render_display_list_base().nodes.borrow().clone();
        let index = nodes
            .iter()
            .rposition(|entry| entry.required_node().to_paragraph_node().is_some());
        if let Some(index) = index {
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .remove(index);
        }
    }
    pub fn add_line(
        list: &Rc<dyn RenderDisplayList>,
        text: &str,
        start: i32,
        end: i32,
        pointers: bool,
    ) {
        let units: Vec<u16> = text.encode_utf16().collect();
        Self::add_line_units(list, &units, start as usize, end as usize, pointers);
    }
    fn add_line_units(
        list: &Rc<dyn RenderDisplayList>,
        units: &[u16],
        start: usize,
        end: usize,
        pointers: bool,
    ) {
        let length = (end - start) as i32;
        let line = String::from_utf16_lossy(&units[start..end]);
        let node = if pointers {
            TextSpanNode::new(&line, length) as Rc<dyn RdlNode>
        } else {
            TextNode::new_new_text_length(&line, length) as Rc<dyn RdlNode>
        };
        list.render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&node));
    }
    pub fn style_id(name: &str) -> TextStyle {
        let mut crc: u16 = 0xFFFF;
        for character in name.encode_utf16() {
            if character == 0 {
                break;
            }
            crc = (((crc >> 8) as u8 as u32) | ((crc as u32) << 8)) as u16;
            crc ^= character as u8 as u16;
            crc ^= ((crc & 0xFF) as u8 >> 4) as u16;
            crc ^= (((crc as u32) << 8) << 4) as u16;
            crc ^= ((((crc as u32) & 0xFF) << 4) << 1) as u16;
        }
        TextStyle(crc)
    }
}
