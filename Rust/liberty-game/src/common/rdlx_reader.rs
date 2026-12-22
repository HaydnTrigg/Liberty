use crate::common::AttributeStackNode;
use crate::common::JustifyNode;
use crate::common::ParagraphNode;
use crate::common::PositionNode;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RdlReader;
use crate::common::RdlReaderBase;
use crate::common::RenderDisplayList;
use crate::common::StyleNode;
use crate::common::TextAttributesNode;
use crate::common::TextJustify;
use crate::common::TextNode;
use crate::common::TextRenderAttributes;
use crate::common::TextStyle;
use crate::common::rdl_node::utf16_length;
use crate::common::rdl_node::utf16_units;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use quick_xml::events::Event;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RDLX_READER_NAMED_COLORS: RefCell<Vec<Rc<RdlxReaderNamedColor>>> = RefCell::new(RdlxReader::initial_named_colors());
}

#[derive(Default)]
pub struct RdlxReader {
    pub this: Weak<Self>,
    pub base: RdlReaderBase,
}

impl RdlxReader {
    pub fn with_named_colors<R>(f: impl FnOnce(&RefCell<Vec<Rc<RdlxReaderNamedColor>>>) -> R) -> R {
        RDLX_READER_NAMED_COLORS.with(f)
    }
    const PARSE_FAILED: i32 = -2147467259;
    const PARSE_SUCCEEDED: i32 = 0;
    fn initial_named_colors() -> Vec<Rc<RdlxReaderNamedColor>> {
        [
            ("gray", 0x808080),
            ("blue", 0xE04848),
            ("green", 0x1DBF3B),
            ("aqua", 0xE0C387),
            ("red", 0x1D1DBF),
            ("fuchsia", 0xC20088),
            ("yellow", 0x52EAF5),
            ("white", 0xFFFFFF),
        ]
        .into_iter()
        .map(|(name, color)| {
            Rc::new_cyclic(|this| RdlxReaderNamedColor {
                this: this.clone(),
                name: name.to_string(),
                color,
            })
        })
        .collect()
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlReaderBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn parse_color(value: &str, length: i32) -> u32 {
        if value.as_bytes().first().is_some_and(u8::is_ascii_digit) {
            return RdlxReader::parse_integer(value, length).wrapping_sub(1);
        }
        let named = RdlxReader::with_named_colors(|colors| colors.borrow().clone());
        for color in named {
            if RdlxReader::matches(Some(value), length, &color.name) {
                return color.color;
            }
        }
        Log::warning("Invalid color name in RDLX file. Assuming white.");
        0xFFFFFF
    }
    pub fn parse_hex_color(digits: &str, length: i32) -> u32 {
        if length != 6 {
            Log::warning("Invalid color name in RDLX file. Assuming white.");
            return 0xFFFFFF;
        }
        let units = utf16_units(digits);
        let r = (RdlxReader::hex_value(units[0]) + 16 * RdlxReader::hex_value(units[1])) & 0xFFFF;
        let g = (RdlxReader::hex_value(units[2]) + 16 * RdlxReader::hex_value(units[3])) & 0xFFFF;
        let b = (RdlxReader::hex_value(units[4]) + 16 * RdlxReader::hex_value(units[5])) & 0xFFFF;
        r.wrapping_add(g << 8).wrapping_add(b << 16)
    }
    pub fn parse_bool(value: Option<&str>, length: i32) -> bool {
        if RdlxReader::matches(value, length, "true") {
            return true;
        }
        if !RdlxReader::matches(value, length, "false") {
            Log::warning("Invalid boolean in RDLX file. Assuming false.");
        }
        false
    }
    pub fn parse_integer(value: &str, length: i32) -> u32 {
        let units = utf16_units(value);
        if length < 0 || length as usize > units.len() {
            panic!(
                "Index and length must refer to a location within the string. (Parameter 'length')"
            );
        }
        let text = String::from_utf16_lossy(&units[..length as usize]);
        if length > 2 && units[0] == b'0' as u16 && units[1] == b'x' as u16 {
            return Numbers::parse_clamped_hexadecimal(&text, false);
        }
        Numbers::parse_clamped_int(&text) as u32
    }
    pub fn hex_value(digit: u16) -> u32 {
        if (b'0' as u16..=b'9' as u16).contains(&digit) {
            return (digit - b'0' as u16) as u32;
        }
        if (b'A' as u16..=b'F' as u16).contains(&digit) {
            return (digit - b'A' as u16 + 10) as u32;
        }
        if (b'a' as u16..=b'f' as u16).contains(&digit) {
            return (digit - b'a' as u16 + 10) as u32;
        }
        0
    }
    pub fn matches(name: Option<&str>, length: i32, literal: &str) -> bool {
        let Some(name) = name else {
            return false;
        };
        let literal = utf16_units(literal);
        if literal.len() as i32 != length {
            return false;
        }
        let name = utf16_units(name);
        name.len() >= literal.len() && name[..literal.len()] == literal[..]
    }
}

impl RdlReader for RdlxReader {
    fn rdl_reader_base(&self) -> &RdlReaderBase {
        &self.base
    }
    fn rdl_reader_rc(&self) -> Rc<dyn RdlReader> {
        self.rc()
    }
    fn read_buffer(&self, list: &Rc<dyn RenderDisplayList>, buffer: &[u8], size: u32) -> bool {
        let parser = RdlxReaderRdlxParser::new(list.clone());
        let result = parser.create() && parser.parse(buffer, size);
        parser.delete();
        result
    }
    fn extract_text_from_buffer(
        &self,
        _text: &mut String,
        _max_length: u32,
        _buffer: &[u8],
        _size: u32,
    ) {
    }
}

pub struct RdlxReaderRdlxParser {
    pub this: Weak<Self>,
    settings: Cell<Option<()>>,
    reader: RefCell<Option<Vec<u8>>>,
    list: Rc<dyn RenderDisplayList>,
    in_text: Cell<bool>,
}

impl RdlxReaderRdlxParser {
    pub fn new(list: Rc<dyn RenderDisplayList>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            settings: Cell::new(Default::default()),
            reader: RefCell::new(Default::default()),
            list,
            in_text: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        if self.reader.borrow().is_some() {
            *self.reader.borrow_mut() = None;
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn create(&self) -> bool {
        self.settings.set(Some(()));
        true
    }
    pub fn parse(&self, buffer: &[u8], size: u32) -> bool {
        let count = (size / 2) as usize;
        let units: Vec<u16> = (0..count)
            .map(|unit_index| {
                u16::from_le_bytes([buffer[unit_index * 2], buffer[unit_index * 2 + 1]])
            })
            .collect();
        let input: String = char::decode_utf16(units.iter().copied())
            .map(|character| character.unwrap_or('\u{FFFE}'))
            .collect();
        let document = normalize_line_ends(&input).into_bytes();
        *self.reader.borrow_mut() = Some(document.clone());
        self.run(&document) == RdlxReader::PARSE_SUCCEEDED
    }
    fn run(&self, document: &[u8]) -> i32 {
        let mut open: Vec<Vec<String>> = Vec::new();
        let mut reader = XmlDocumentReader::new(document);
        let mut run = || -> Result<(), XmlError> {
            self.start_document();
            while let Some(node) = reader.read()? {
                match node {
                    XmlNode::Element {
                        local_name,
                        empty,
                        attributes,
                    } => {
                        let mut prefixes: Vec<String> = Vec::new();
                        let mut values: Vec<(String, String)> = Vec::new();
                        for attribute in attributes {
                            if attribute.namespace_uri == XMLNS_NAMESPACE {
                                let prefix = if attribute.prefix == "xmlns" {
                                    attribute.local_name
                                } else {
                                    String::new()
                                };
                                self.start_prefix_mapping();
                                prefixes.push(prefix);
                            } else {
                                values.push((attribute.local_name, attribute.value));
                            }
                        }
                        self.start_element(Some(&local_name), utf16_length(&local_name), &values);
                        if empty {
                            self.end_element(Some(&local_name), utf16_length(&local_name));
                            self.end_prefix_mappings(&prefixes);
                        } else {
                            open.push(prefixes);
                        }
                    }
                    XmlNode::EndElement { local_name } => {
                        self.end_element(Some(&local_name), utf16_length(&local_name));
                        let prefixes = open.pop().unwrap_or_else(|| panic!("Stack empty."));
                        self.end_prefix_mappings(&prefixes);
                    }
                    XmlNode::Text(chars) => {
                        self.characters(&chars, utf16_length(&chars));
                    }
                    XmlNode::ProcessingInstruction => {
                        self.processing_instruction();
                    }
                }
            }
            self.end_document();
            Ok(())
        };
        match run() {
            Ok(()) => RdlxReader::PARSE_SUCCEEDED,
            Err(XmlError) => RdlxReader::PARSE_FAILED,
        }
    }
    fn end_prefix_mappings(&self, prefixes: &[String]) {
        for _ in prefixes {
            self.end_prefix_mapping();
        }
    }
    pub fn start_document(&self) {}
    pub fn end_document(&self) {}
    pub fn start_prefix_mapping(&self) {}
    pub fn end_prefix_mapping(&self) {}
    pub fn start_element(&self, name: Option<&str>, length: i32, attributes: &[(String, String)]) {
        let add = |node: Rc<dyn RdlNode>| {
            self.list
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&node))
        };
        if RdlxReader::matches(name, length, "RDL") {
        } else if RdlxReader::matches(name, length, "TRA") {
            self.add_attributes(attributes);
        } else if RdlxReader::matches(name, length, "TEXT") {
            if !self.in_text.get() {
                add(TextNode::new());
                self.in_text.set(true);
            }
        } else if RdlxReader::matches(name, length, "PARA") {
            add(ParagraphNode::new());
        } else if RdlxReader::matches(name, length, "POS") {
            let node = PositionNode::new();
            RdlxReaderRdlxParser::for_each_attribute(
                attributes,
                &mut |attribute, attribute_length, value, value_length| {
                    if RdlxReader::matches(Some(attribute), attribute_length, "v") {
                        node.set_position_y(Numbers::parse_clamped_int(value) as f32);
                    } else if RdlxReader::matches(Some(attribute), attribute_length, "h") {
                        node.set_position_x(Numbers::parse_clamped_int(value) as f32);
                    } else if RdlxReader::matches(Some(attribute), attribute_length, "relV") {
                        node.set_relative_y(RdlxReader::parse_bool(Some(value), value_length));
                    } else if RdlxReader::matches(Some(attribute), attribute_length, "relH") {
                        node.set_relative_x(RdlxReader::parse_bool(Some(value), value_length));
                    }
                },
            );
            add(node);
        } else if RdlxReader::matches(name, length, "STYLE") {
            let node = StyleNode::new();
            RdlxReaderRdlxParser::for_each_attribute(
                attributes,
                &mut |attribute, attribute_length, value, value_length| {
                    if RdlxReader::matches(Some(attribute), attribute_length, "id") {
                        node.set_style_id(TextStyle(
                            RdlxReader::parse_integer(value, value_length) as u16,
                        ));
                    }
                },
            );
            add(node);
        } else if RdlxReader::matches(name, length, "JUST") {
            let node = JustifyNode::new(TextJustify::Left);
            RdlxReaderRdlxParser::for_each_attribute(
                attributes,
                &mut |attribute, attribute_length, value, _| {
                    if RdlxReader::matches(Some(attribute), attribute_length, "loc") {
                        match value.encode_utf16().next().unwrap_or(0) {
                            0x52 | 0x72 => node.set_justify(TextJustify::Right),
                            0x43 | 0x63 => node.set_justify(TextJustify::Center),
                            _ => node.set_justify(TextJustify::Left),
                        }
                    }
                },
            );
            add(node);
        } else if RdlxReader::matches(name, length, "PUSH") {
            add(AttributeStackNode::new_operation(
                AttributeStackNode::PUSH_DEFAULTS,
            ));
        } else if RdlxReader::matches(name, length, "POP") {
            add(AttributeStackNode::new_operation(
                AttributeStackNode::POP_DEFAULTS,
            ));
        }
    }
    pub fn end_element(&self, name: Option<&str>, length: i32) {
        if !RdlxReader::matches(name, length, "RDL")
            && !RdlxReader::matches(name, length, "TRA")
            && RdlxReader::matches(name, length, "TEXT")
        {
            self.in_text.set(false);
        }
    }
    pub fn characters(&self, chars: &str, length: i32) {
        let last = self
            .list
            .render_display_list_base()
            .nodes
            .borrow()
            .last()
            .cloned();
        if let Some(last) = last
            && self.in_text.get()
            && let Some(node) = last.required_node().to_text_node()
        {
            node.append_text(chars, length);
        }
    }
    pub fn processing_instruction(&self) {}
    fn for_each_attribute(
        attributes: &[(String, String)],
        function: &mut dyn FnMut(&str, i32, &str, i32),
    ) {
        for (attribute, value) in attributes {
            function(
                attribute,
                utf16_length(attribute),
                value,
                utf16_length(value),
            );
        }
    }
    fn add_attributes(&self, attributes: &[(String, String)]) {
        let data = TextRenderAttributes::new();
        data.value.set(0);
        let mut mask: u32 = 0;
        let mut default_mask: u32 = 0;

        RdlxReaderRdlxParser::for_each_attribute(
            attributes,
            &mut |attribute, attribute_length, value, value_length| {
                if RdlxReader::matches(Some(attribute), attribute_length, "mask") {
                    mask = RdlxReader::parse_integer(value, value_length);
                    return;
                }
                if RdlxReader::matches(Some(attribute), attribute_length, "def") {
                    default_mask = RdlxReader::parse_integer(value, value_length);
                    return;
                }
                if RdlxReader::matches(Some(attribute), attribute_length, "data") {
                    data.value
                        .set(RdlxReader::parse_integer(value, value_length));
                    return;
                }

                let is_default = RdlxReader::matches(Some(value), value_length, "default");
                let mut bits = 0;
                if RdlxReader::matches(Some(attribute), attribute_length, "color") {
                    bits = TextRenderAttributes::COLOR_BITS;
                    if let Some(hex) = value.strip_prefix('#') {
                        data.set_color(RdlxReader::parse_hex_color(hex, value_length - 1));
                        mask |= bits;
                        return;
                    }
                    if !is_default {
                        data.set_color(RdlxReader::parse_color(value, value_length));
                    }
                } else if RdlxReader::matches(Some(attribute), attribute_length, "font") {
                    bits = TextRenderAttributes::FACE_BITS;
                    if !is_default {
                        data.set_face(
                            RdlxReader::parse_integer(value, value_length).wrapping_sub(1) as u8,
                        );
                    }
                } else if RdlxReader::matches(Some(attribute), attribute_length, "bold") {
                    bits = TextRenderAttributes::BOLD_BIT;
                    if !is_default {
                        data.set_bold(if RdlxReader::parse_bool(Some(value), value_length) {
                            1
                        } else {
                            0
                        });
                    }
                } else if RdlxReader::matches(Some(attribute), attribute_length, "italic") {
                    bits = TextRenderAttributes::ITALIC_BIT;
                    if !is_default {
                        data.set_italic(if RdlxReader::parse_bool(Some(value), value_length) {
                            1
                        } else {
                            0
                        });
                    }
                } else if RdlxReader::matches(Some(attribute), attribute_length, "underline") {
                    bits = TextRenderAttributes::UNDERLINE_BIT;
                    if !is_default {
                        data.set_underline(if RdlxReader::parse_bool(Some(value), value_length) {
                            1
                        } else {
                            0
                        });
                    }
                }
                mask |= bits;
                if is_default {
                    default_mask |= bits;
                }
            },
        );

        let node = TextAttributesNode::new();
        node.set_attributes(&data, mask);
        node.default_mask.set(default_mask);
        let node: Rc<dyn RdlNode> = node;
        self.list
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&node));
    }
}

#[derive(Default)]
pub struct RdlxReaderNamedColor {
    pub this: Weak<Self>,
    pub name: String,
    pub color: u32,
}

impl RdlxReaderNamedColor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            color: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

const XML_NAMESPACE: &str = "http://www.w3.org/XML/1998/namespace";

const XMLNS_NAMESPACE: &str = "http://www.w3.org/2000/xmlns/";

struct XmlError;

type XmlResult<T> = Result<T, XmlError>;

struct XmlAttribute {
    prefix: String,
    local_name: String,
    namespace_uri: String,
    value: String,
}

enum XmlNode {
    Element {
        local_name: String,
        empty: bool,
        attributes: Vec<XmlAttribute>,
    },
    EndElement {
        local_name: String,
    },
    Text(String),
    ProcessingInstruction,
}

#[derive(Clone, Copy)]
enum RawEvent {
    Text(usize, usize),
    Start(usize, usize),
    Empty(usize, usize),
    End(usize, usize),
    Comment(usize, usize),
    CData(usize, usize),
    Instruction(usize, usize),
    DocType(usize, usize),
    Eof,
    Error,
}

struct XmlDocumentReader<'a> {
    input: &'a str,
    reader: quick_xml::Reader<&'a [u8]>,
    pending: Option<RawEvent>,
    text: Option<(usize, usize)>,
    elements: Vec<String>,
    scopes: Vec<Vec<(String, String)>>,
    root_seen: bool,
    doctype_seen: bool,
    finished: bool,
}

impl<'a> XmlDocumentReader<'a> {
    fn new(document: &'a [u8]) -> Self {
        let mut reader = quick_xml::Reader::from_reader(document);
        let config = reader.config_mut();
        config.allow_dangling_amp = true;
        config.allow_unmatched_ends = true;
        config.check_comments = false;
        config.check_end_names = false;
        config.expand_empty_elements = false;
        config.trim_markup_names_in_closing_tags = false;
        config.trim_text(false);
        Self {
            input: std::str::from_utf8(document).unwrap_or(""),
            reader,
            pending: None,
            text: None,
            elements: Vec::new(),
            scopes: Vec::new(),
            root_seen: false,
            doctype_seen: false,
            finished: false,
        }
    }

    fn next_raw(&mut self) -> RawEvent {
        let start = self.reader.buffer_position() as usize;
        let event = match self.reader.read_event() {
            Ok(event) => event,
            Err(_) => return RawEvent::Error,
        };
        let end = self.reader.buffer_position() as usize;
        match event {
            Event::Text(_) | Event::GeneralRef(_) => RawEvent::Text(start, end),
            Event::Start(_) => RawEvent::Start(start, end),
            Event::Empty(_) => RawEvent::Empty(start, end),
            Event::End(_) => RawEvent::End(start, end),
            Event::Comment(_) => RawEvent::Comment(start, end),
            Event::CData(_) => RawEvent::CData(start, end),
            Event::Decl(_) | Event::PI(_) => RawEvent::Instruction(start, end),
            Event::DocType(_) => RawEvent::DocType(start, end),
            Event::Eof => RawEvent::Eof,
        }
    }

    fn read(&mut self) -> XmlResult<Option<XmlNode>> {
        if self.finished {
            return Ok(None);
        }
        loop {
            let event = match self.pending.take() {
                Some(event) => event,
                None => self.next_raw(),
            };
            if let RawEvent::Text(start, end) = event {
                self.text = Some(match self.text {
                    Some((first, _)) => (first, end),
                    None => (start, end),
                });
                continue;
            }
            if let Some((start, end)) = self.text.take() {
                self.pending = Some(event);
                let raw = &self.input[start..end];
                if self.elements.is_empty() {
                    if !raw.chars().all(is_xml_space) {
                        return Err(XmlError);
                    }
                    return Ok(Some(XmlNode::Text(raw.to_string())));
                }
                return Ok(Some(XmlNode::Text(unescape(raw, false)?)));
            }
            match event {
                RawEvent::Text(..) => continue,
                RawEvent::Start(start, end) => {
                    return self
                        .start_tag(self.input.get(start + 1..end - 1).ok_or(XmlError)?, false)
                        .map(Some);
                }
                RawEvent::Empty(start, end) => {
                    return self
                        .start_tag(self.input.get(start + 1..end - 2).ok_or(XmlError)?, true)
                        .map(Some);
                }
                RawEvent::End(start, end) => {
                    return self
                        .end_tag(self.input.get(start + 2..end - 1).ok_or(XmlError)?)
                        .map(Some);
                }
                RawEvent::Comment(start, end) => {
                    let content = self.input.get(start + 4..end - 3).ok_or(XmlError)?;
                    if !self.input[start..].starts_with("<!--")
                        || content.contains("--")
                        || content.ends_with('-')
                        || !content.chars().all(is_xml_char)
                    {
                        return Err(XmlError);
                    }
                }
                RawEvent::CData(start, end) => {
                    let content = self.input.get(start + 9..end - 3).ok_or(XmlError)?;
                    if self.elements.is_empty()
                        || !self.input[start..].starts_with("<![CDATA[")
                        || !content.chars().all(is_xml_char)
                    {
                        return Err(XmlError);
                    }
                    return Ok(Some(XmlNode::Text(content.to_string())));
                }
                RawEvent::Instruction(start, end) => {
                    let content = self.input.get(start + 2..end - 2).ok_or(XmlError)?;
                    if self.instruction(start, content)? {
                        return Ok(Some(XmlNode::ProcessingInstruction));
                    }
                }
                RawEvent::DocType(start, end) => {
                    let content = self.input.get(start + 2..end - 1).ok_or(XmlError)?;
                    if self.elements.is_empty()
                        && !self.root_seen
                        && !self.doctype_seen
                        && doctype(content)
                    {
                        self.doctype_seen = true;
                    } else {
                        return Err(XmlError);
                    }
                }
                RawEvent::Eof => {
                    if !self.elements.is_empty() || !self.root_seen {
                        return Err(XmlError);
                    }
                    self.finished = true;
                    return Ok(None);
                }
                RawEvent::Error => return Err(XmlError),
            }
        }
    }

    fn instruction(&self, start: usize, content: &str) -> XmlResult<bool> {
        let name_end = content
            .find(|character: char| !is_name_char(character))
            .unwrap_or(content.len());
        let target = &content[..name_end];
        let data = &content[name_end..];
        if !is_nc_name(target) || !content.chars().all(is_xml_char) {
            return Err(XmlError);
        }
        if !data.is_empty() && !data.starts_with(is_xml_space) {
            return Err(XmlError);
        }
        if target.eq_ignore_ascii_case("xml") {
            if start != 0 || target != "xml" || !declaration(data) {
                return Err(XmlError);
            }
            return Ok(false);
        }
        Ok(true)
    }

    fn lookup(&self, scope: &[(String, String)], prefix: &str) -> Option<String> {
        if prefix == "xml" {
            return Some(XML_NAMESPACE.to_string());
        }
        if prefix == "xmlns" {
            return Some(XMLNS_NAMESPACE.to_string());
        }
        scope
            .iter()
            .chain(self.scopes.iter().rev().flatten())
            .find(|(name, _)| name == prefix)
            .map(|(_, uri)| uri.clone())
    }

    fn start_tag(&mut self, content: &str, empty: bool) -> XmlResult<XmlNode> {
        if self.elements.is_empty() && self.root_seen {
            return Err(XmlError);
        }
        let (name, raw_attributes) = parse_start_tag(content)?;
        let mut scope: Vec<(String, String)> = Vec::new();
        for (index, (attribute, value)) in raw_attributes.iter().enumerate() {
            if raw_attributes[..index]
                .iter()
                .any(|(other, _)| other == attribute)
            {
                return Err(XmlError);
            }
            let (prefix, local) = split_qname(attribute);
            if attribute == "xmlns" {
                if value == XML_NAMESPACE || value == XMLNS_NAMESPACE {
                    return Err(XmlError);
                }
                scope.push((String::new(), value.clone()));
            } else if prefix == "xmlns" {
                if local == "xmlns"
                    || value.is_empty()
                    || value == XMLNS_NAMESPACE
                    || (local == "xml") != (value == XML_NAMESPACE)
                {
                    return Err(XmlError);
                }
                scope.push((local.to_string(), value.clone()));
            }
        }
        let (element_prefix, element_local) = split_qname(&name);
        let element_namespace = self.lookup(&scope, element_prefix);
        if !element_prefix.is_empty() && element_namespace.as_deref().is_none_or(str::is_empty) {
            return Err(XmlError);
        }
        let mut attributes: Vec<XmlAttribute> = Vec::new();
        for (attribute, value) in &raw_attributes {
            let (prefix, local) = split_qname(attribute);
            let namespace_uri = if attribute == "xmlns" || prefix == "xmlns" {
                XMLNS_NAMESPACE.to_string()
            } else if prefix.is_empty() {
                String::new()
            } else {
                match self.lookup(&scope, prefix) {
                    Some(uri) if !uri.is_empty() => uri,
                    _ => return Err(XmlError),
                }
            };
            if namespace_uri == XML_NAMESPACE
                && local == "space"
                && value != "default"
                && value != "preserve"
            {
                return Err(XmlError);
            }
            if !namespace_uri.is_empty()
                && attributes
                    .iter()
                    .any(|other| other.local_name == local && other.namespace_uri == namespace_uri)
            {
                return Err(XmlError);
            }
            let local_name = if attribute == "xmlns" {
                "xmlns".to_string()
            } else {
                local.to_string()
            };
            attributes.push(XmlAttribute {
                prefix: prefix.to_string(),
                local_name,
                namespace_uri,
                value: value.clone(),
            });
        }
        let local_name = element_local.to_string();
        self.root_seen = true;
        if !empty {
            self.elements.push(name);
            self.scopes.push(scope);
        }
        Ok(XmlNode::Element {
            local_name,
            empty,
            attributes,
        })
    }

    fn end_tag(&mut self, content: &str) -> XmlResult<XmlNode> {
        let name_end = content.find(is_xml_space).unwrap_or(content.len());
        let (name, rest) = content.split_at(name_end);
        if !rest.chars().all(is_xml_space) || self.elements.last().is_none_or(|open| open != name) {
            return Err(XmlError);
        }
        self.elements.pop();
        self.scopes.pop();
        let (_, local) = split_qname(name);
        Ok(XmlNode::EndElement {
            local_name: local.to_string(),
        })
    }
}

fn normalize_line_ends(input: &str) -> String {
    let mut output = String::with_capacity(input.len());
    let mut characters = input.chars().peekable();
    while let Some(character) = characters.next() {
        if character == '\r' {
            if characters.peek() == Some(&'\n') {
                characters.next();
            }
            output.push('\n');
        } else {
            output.push(character);
        }
    }
    output
}

fn is_xml_char(character: char) -> bool {
    matches!(character, '\t' | '\n' | '\r' | '\u{20}'..='\u{D7FF}' | '\u{E000}'..='\u{FFFD}' | '\u{10000}'..='\u{10FFFF}')
}

fn is_xml_space(character: char) -> bool {
    matches!(character, ' ' | '\t' | '\n' | '\r')
}

fn in_table(table: &[(u16, u16)], character: char) -> bool {
    let Ok(unit) = u16::try_from(character as u32) else {
        return false;
    };
    let index = table.partition_point(|&(_, last)| last < unit);
    index < table.len() && table[index].0 <= unit
}

fn is_name_start_char(character: char) -> bool {
    character == ':' || in_table(NAME_START_CHARACTERS, character)
}

fn is_name_char(character: char) -> bool {
    character == ':' || in_table(NAME_CHARACTERS, character)
}

fn is_name(name: &str) -> bool {
    let mut characters = name.chars();
    characters.next().is_some_and(is_name_start_char) && characters.all(is_name_char)
}

fn is_nc_name(name: &str) -> bool {
    is_name(name) && !name.contains(':')
}

fn is_qname(name: &str) -> bool {
    match name.split_once(':') {
        Some((prefix, local)) => is_nc_name(prefix) && is_nc_name(local),
        None => is_nc_name(name),
    }
}

fn split_qname(name: &str) -> (&str, &str) {
    name.split_once(':').unwrap_or(("", name))
}

fn parse_start_tag(content: &str) -> XmlResult<(String, Vec<(String, String)>)> {
    let name_end = content
        .find(|character: char| !is_name_char(character))
        .unwrap_or(content.len());
    let name = &content[..name_end];
    if !is_qname(name) {
        return Err(XmlError);
    }
    let mut attributes: Vec<(String, String)> = Vec::new();
    let mut rest = &content[name_end..];
    loop {
        let trimmed = rest.trim_start_matches(is_xml_space);
        let separated = trimmed.len() != rest.len();
        rest = trimmed;
        if rest.is_empty() {
            break;
        }
        if !separated {
            return Err(XmlError);
        }
        let attribute_end = rest
            .find(|character: char| !is_name_char(character))
            .unwrap_or(rest.len());
        let attribute = &rest[..attribute_end];
        if !is_qname(attribute) {
            return Err(XmlError);
        }
        rest = rest[attribute_end..].trim_start_matches(is_xml_space);
        rest = rest
            .strip_prefix('=')
            .ok_or(XmlError)?
            .trim_start_matches(is_xml_space);
        let quote = rest
            .chars()
            .next()
            .filter(|&quote| quote == '"' || quote == '\'')
            .ok_or(XmlError)?;
        let value_end = rest[1..].find(quote).ok_or(XmlError)? + 1;
        let raw_value = &rest[1..value_end];
        rest = &rest[value_end + 1..];
        attributes.push((attribute.to_string(), unescape(raw_value, true)?));
    }
    Ok((name.to_string(), attributes))
}

fn unescape(raw: &str, attribute: bool) -> XmlResult<String> {
    let mut output = String::with_capacity(raw.len());
    let mut rest = raw;
    while let Some(character) = rest.chars().next() {
        if !is_xml_char(character) {
            return Err(XmlError);
        }
        if character == '&' {
            let end = rest.find(';').ok_or(XmlError)?;
            let reference = &rest[1..end];
            output.push(resolve_reference(reference)?);
            rest = &rest[end + 1..];
            continue;
        }
        if attribute {
            if character == '<' {
                return Err(XmlError);
            }
            output.push(if is_xml_space(character) {
                ' '
            } else {
                character
            });
        } else {
            if rest.starts_with("]]>") {
                return Err(XmlError);
            }
            output.push(character);
        }
        rest = &rest[character.len_utf8()..];
    }
    Ok(output)
}

fn resolve_reference(reference: &str) -> XmlResult<char> {
    let value = if let Some(hexadecimal) = reference.strip_prefix("#x") {
        parse_reference_number(hexadecimal, 16)?
    } else if let Some(decimal) = reference.strip_prefix('#') {
        parse_reference_number(decimal, 10)?
    } else {
        return match reference {
            "lt" => Ok('<'),
            "gt" => Ok('>'),
            "amp" => Ok('&'),
            "apos" => Ok('\''),
            "quot" => Ok('"'),
            _ => Err(XmlError),
        };
    };
    char::from_u32(value)
        .filter(|&character| is_xml_char(character))
        .ok_or(XmlError)
}

fn parse_reference_number(digits: &str, radix: u32) -> XmlResult<u32> {
    if digits.is_empty() || !digits.chars().all(|digit| digit.is_digit(radix)) {
        return Err(XmlError);
    }
    let mut value: u32 = 0;
    for digit in digits.chars() {
        value = value
            .checked_mul(radix)
            .and_then(|value| value.checked_add(digit.to_digit(radix).unwrap_or(0)))
            .ok_or(XmlError)?;
        if value > 0x10FFFF {
            return Err(XmlError);
        }
    }
    Ok(value)
}

fn declaration(data: &str) -> bool {
    let mut rest = data;
    let mut names = ["version", "encoding", "standalone"].into_iter().peekable();
    let mut first = true;
    loop {
        let trimmed = rest.trim_start_matches(is_xml_space);
        let separated = trimmed.len() != rest.len();
        rest = trimmed;
        if rest.is_empty() {
            return !first;
        }
        if !separated {
            return false;
        }
        let name_end = rest
            .find(|character: char| !is_name_char(character))
            .unwrap_or(rest.len());
        let name = &rest[..name_end];
        let found = loop {
            match names.next() {
                Some(expected) if expected == name => break Some(expected),
                Some(_) if first => break None,
                Some(_) => continue,
                None => break None,
            }
        };
        let Some(found) = found else {
            return false;
        };
        rest = rest[name_end..].trim_start_matches(is_xml_space);
        let Some(after) = rest.strip_prefix('=') else {
            return false;
        };
        rest = after.trim_start_matches(is_xml_space);
        let Some(quote) = rest
            .chars()
            .next()
            .filter(|&quote| quote == '"' || quote == '\'')
        else {
            return false;
        };
        let Some(value_end) = rest[1..].find(quote).map(|end| end + 1) else {
            return false;
        };
        let value = &rest[1..value_end];
        rest = &rest[value_end + 1..];
        if value
            .chars()
            .any(|character| matches!(character, '\t' | '\n' | '\r' | '<' | '>' | '&' | '"' | '\''))
        {
            return false;
        }
        let valid = match found {
            "version" => value.starts_with("1.0"),
            "encoding" => true,
            _ => value == "yes" || value == "no",
        };
        if !valid {
            return false;
        }
        first = false;
    }
}

fn doctype(content: &str) -> bool {
    let Some(rest) = content.strip_prefix("DOCTYPE") else {
        return false;
    };
    let trimmed = rest.trim_start_matches(is_xml_space);
    if trimmed.len() == rest.len() || !content.chars().all(is_xml_char) {
        return false;
    }
    let name_end = trimmed
        .find(|character: char| !is_name_char(character))
        .unwrap_or(trimmed.len());
    if !is_qname(&trimmed[..name_end]) {
        return false;
    }
    let mut rest = &trimmed[name_end..];
    let after = rest.trim_start_matches(is_xml_space);
    let separated = after.len() != rest.len();
    rest = after;
    let literal = |text: &str| -> Option<usize> {
        let quote = text
            .chars()
            .next()
            .filter(|&quote| quote == '"' || quote == '\'')?;
        text[1..].find(quote).map(|end| end + 2)
    };
    if separated && (rest.starts_with("SYSTEM") || rest.starts_with("PUBLIC")) {
        let public = rest.starts_with("PUBLIC");
        let after = rest[6..].trim_start_matches(is_xml_space);
        if after.len() == rest.len() - 6 {
            return false;
        }
        rest = after;
        if public {
            let Some(end) = literal(rest) else {
                return false;
            };
            let after = rest[end..].trim_start_matches(is_xml_space);
            if after.len() == rest.len() - end {
                return false;
            }
            rest = after;
        }
        let Some(end) = literal(rest) else {
            return false;
        };
        rest = rest[end..].trim_start_matches(is_xml_space);
    }
    if let Some(subset) = rest.strip_prefix('[') {
        let Some(close) = subset.find(']') else {
            return false;
        };
        if !subset[..close].chars().all(is_xml_space) {
            return false;
        }
        rest = subset[close + 1..].trim_start_matches(is_xml_space);
    }
    rest.is_empty()
}

const NAME_START_CHARACTERS: &[(u16, u16)] = &[
    (0x0041, 0x005A),
    (0x005F, 0x005F),
    (0x0061, 0x007A),
    (0x00C0, 0x00D6),
    (0x00D8, 0x00F6),
    (0x00F8, 0x0131),
    (0x0134, 0x013E),
    (0x0141, 0x0148),
    (0x014A, 0x017E),
    (0x0180, 0x01C3),
    (0x01CD, 0x01F0),
    (0x01F4, 0x01F5),
    (0x01FA, 0x0217),
    (0x0250, 0x02A8),
    (0x02BB, 0x02C1),
    (0x0386, 0x0386),
    (0x0388, 0x038A),
    (0x038C, 0x038C),
    (0x038E, 0x03A1),
    (0x03A3, 0x03CE),
    (0x03D0, 0x03D6),
    (0x03DA, 0x03DA),
    (0x03DC, 0x03DC),
    (0x03DE, 0x03DE),
    (0x03E0, 0x03E0),
    (0x03E2, 0x03F3),
    (0x0401, 0x040C),
    (0x040E, 0x044F),
    (0x0451, 0x045C),
    (0x045E, 0x0481),
    (0x0490, 0x04C4),
    (0x04C7, 0x04C8),
    (0x04CB, 0x04CC),
    (0x04D0, 0x04EB),
    (0x04EE, 0x04F5),
    (0x04F8, 0x04F9),
    (0x0531, 0x0556),
    (0x0559, 0x0559),
    (0x0561, 0x0586),
    (0x05D0, 0x05EA),
    (0x05F0, 0x05F2),
    (0x0621, 0x063A),
    (0x0641, 0x064A),
    (0x0671, 0x06B7),
    (0x06BA, 0x06BE),
    (0x06C0, 0x06CE),
    (0x06D0, 0x06D3),
    (0x06D5, 0x06D5),
    (0x06E5, 0x06E6),
    (0x0905, 0x0939),
    (0x093D, 0x093D),
    (0x0958, 0x0961),
    (0x0985, 0x098C),
    (0x098F, 0x0990),
    (0x0993, 0x09A8),
    (0x09AA, 0x09B0),
    (0x09B2, 0x09B2),
    (0x09B6, 0x09B9),
    (0x09DC, 0x09DD),
    (0x09DF, 0x09E1),
    (0x09F0, 0x09F1),
    (0x0A05, 0x0A0A),
    (0x0A0F, 0x0A10),
    (0x0A13, 0x0A28),
    (0x0A2A, 0x0A30),
    (0x0A32, 0x0A33),
    (0x0A35, 0x0A36),
    (0x0A38, 0x0A39),
    (0x0A59, 0x0A5C),
    (0x0A5E, 0x0A5E),
    (0x0A72, 0x0A74),
    (0x0A85, 0x0A8B),
    (0x0A8D, 0x0A8D),
    (0x0A8F, 0x0A91),
    (0x0A93, 0x0AA8),
    (0x0AAA, 0x0AB0),
    (0x0AB2, 0x0AB3),
    (0x0AB5, 0x0AB9),
    (0x0ABD, 0x0ABD),
    (0x0AE0, 0x0AE0),
    (0x0B05, 0x0B0C),
    (0x0B0F, 0x0B10),
    (0x0B13, 0x0B28),
    (0x0B2A, 0x0B30),
    (0x0B32, 0x0B33),
    (0x0B36, 0x0B39),
    (0x0B3D, 0x0B3D),
    (0x0B5C, 0x0B5D),
    (0x0B5F, 0x0B61),
    (0x0B85, 0x0B8A),
    (0x0B8E, 0x0B90),
    (0x0B92, 0x0B95),
    (0x0B99, 0x0B9A),
    (0x0B9C, 0x0B9C),
    (0x0B9E, 0x0B9F),
    (0x0BA3, 0x0BA4),
    (0x0BA8, 0x0BAA),
    (0x0BAE, 0x0BB5),
    (0x0BB7, 0x0BB9),
    (0x0C05, 0x0C0C),
    (0x0C0E, 0x0C10),
    (0x0C12, 0x0C28),
    (0x0C2A, 0x0C33),
    (0x0C35, 0x0C39),
    (0x0C60, 0x0C61),
    (0x0C85, 0x0C8C),
    (0x0C8E, 0x0C90),
    (0x0C92, 0x0CA8),
    (0x0CAA, 0x0CB3),
    (0x0CB5, 0x0CB9),
    (0x0CDE, 0x0CDE),
    (0x0CE0, 0x0CE1),
    (0x0D05, 0x0D0C),
    (0x0D0E, 0x0D10),
    (0x0D12, 0x0D28),
    (0x0D2A, 0x0D39),
    (0x0D60, 0x0D61),
    (0x0E01, 0x0E2E),
    (0x0E30, 0x0E30),
    (0x0E32, 0x0E33),
    (0x0E40, 0x0E45),
    (0x0E81, 0x0E82),
    (0x0E84, 0x0E84),
    (0x0E87, 0x0E88),
    (0x0E8A, 0x0E8A),
    (0x0E8D, 0x0E8D),
    (0x0E94, 0x0E97),
    (0x0E99, 0x0E9F),
    (0x0EA1, 0x0EA3),
    (0x0EA5, 0x0EA5),
    (0x0EA7, 0x0EA7),
    (0x0EAA, 0x0EAB),
    (0x0EAD, 0x0EAE),
    (0x0EB0, 0x0EB0),
    (0x0EB2, 0x0EB3),
    (0x0EBD, 0x0EBD),
    (0x0EC0, 0x0EC4),
    (0x0F40, 0x0F47),
    (0x0F49, 0x0F69),
    (0x10A0, 0x10C5),
    (0x10D0, 0x10F6),
    (0x1100, 0x1100),
    (0x1102, 0x1103),
    (0x1105, 0x1107),
    (0x1109, 0x1109),
    (0x110B, 0x110C),
    (0x110E, 0x1112),
    (0x113C, 0x113C),
    (0x113E, 0x113E),
    (0x1140, 0x1140),
    (0x114C, 0x114C),
    (0x114E, 0x114E),
    (0x1150, 0x1150),
    (0x1154, 0x1155),
    (0x1159, 0x1159),
    (0x115F, 0x1161),
    (0x1163, 0x1163),
    (0x1165, 0x1165),
    (0x1167, 0x1167),
    (0x1169, 0x1169),
    (0x116D, 0x116E),
    (0x1172, 0x1173),
    (0x1175, 0x1175),
    (0x119E, 0x119E),
    (0x11A8, 0x11A8),
    (0x11AB, 0x11AB),
    (0x11AE, 0x11AF),
    (0x11B7, 0x11B8),
    (0x11BA, 0x11BA),
    (0x11BC, 0x11C2),
    (0x11EB, 0x11EB),
    (0x11F0, 0x11F0),
    (0x11F9, 0x11F9),
    (0x1E00, 0x1E9B),
    (0x1EA0, 0x1EF9),
    (0x1F00, 0x1F15),
    (0x1F18, 0x1F1D),
    (0x1F20, 0x1F45),
    (0x1F48, 0x1F4D),
    (0x1F50, 0x1F57),
    (0x1F59, 0x1F59),
    (0x1F5B, 0x1F5B),
    (0x1F5D, 0x1F5D),
    (0x1F5F, 0x1F7D),
    (0x1F80, 0x1FB4),
    (0x1FB6, 0x1FBC),
    (0x1FBE, 0x1FBE),
    (0x1FC2, 0x1FC4),
    (0x1FC6, 0x1FCC),
    (0x1FD0, 0x1FD3),
    (0x1FD6, 0x1FDB),
    (0x1FE0, 0x1FEC),
    (0x1FF2, 0x1FF4),
    (0x1FF6, 0x1FFC),
    (0x2126, 0x2126),
    (0x212A, 0x212B),
    (0x212E, 0x212E),
    (0x2180, 0x2182),
    (0x3007, 0x3007),
    (0x3021, 0x3029),
    (0x3041, 0x3094),
    (0x30A1, 0x30FA),
    (0x3105, 0x312C),
    (0x4E00, 0x9FA5),
    (0xAC00, 0xD7A3),
];

const NAME_CHARACTERS: &[(u16, u16)] = &[
    (0x002D, 0x002E),
    (0x0030, 0x0039),
    (0x0041, 0x005A),
    (0x005F, 0x005F),
    (0x0061, 0x007A),
    (0x00B7, 0x00B7),
    (0x00C0, 0x00D6),
    (0x00D8, 0x00F6),
    (0x00F8, 0x0131),
    (0x0134, 0x013E),
    (0x0141, 0x0148),
    (0x014A, 0x017E),
    (0x0180, 0x01C3),
    (0x01CD, 0x01F0),
    (0x01F4, 0x01F5),
    (0x01FA, 0x0217),
    (0x0250, 0x02A8),
    (0x02BB, 0x02C1),
    (0x02D0, 0x02D1),
    (0x0300, 0x0345),
    (0x0360, 0x0361),
    (0x0386, 0x038A),
    (0x038C, 0x038C),
    (0x038E, 0x03A1),
    (0x03A3, 0x03CE),
    (0x03D0, 0x03D6),
    (0x03DA, 0x03DA),
    (0x03DC, 0x03DC),
    (0x03DE, 0x03DE),
    (0x03E0, 0x03E0),
    (0x03E2, 0x03F3),
    (0x0401, 0x040C),
    (0x040E, 0x044F),
    (0x0451, 0x045C),
    (0x045E, 0x0481),
    (0x0483, 0x0486),
    (0x0490, 0x04C4),
    (0x04C7, 0x04C8),
    (0x04CB, 0x04CC),
    (0x04D0, 0x04EB),
    (0x04EE, 0x04F5),
    (0x04F8, 0x04F9),
    (0x0531, 0x0556),
    (0x0559, 0x0559),
    (0x0561, 0x0586),
    (0x0591, 0x05A1),
    (0x05A3, 0x05B9),
    (0x05BB, 0x05BD),
    (0x05BF, 0x05BF),
    (0x05C1, 0x05C2),
    (0x05C4, 0x05C4),
    (0x05D0, 0x05EA),
    (0x05F0, 0x05F2),
    (0x0621, 0x063A),
    (0x0640, 0x0652),
    (0x0660, 0x0669),
    (0x0670, 0x06B7),
    (0x06BA, 0x06BE),
    (0x06C0, 0x06CE),
    (0x06D0, 0x06D3),
    (0x06D5, 0x06E8),
    (0x06EA, 0x06ED),
    (0x06F0, 0x06F9),
    (0x0901, 0x0903),
    (0x0905, 0x0939),
    (0x093C, 0x094D),
    (0x0951, 0x0954),
    (0x0958, 0x0963),
    (0x0966, 0x096F),
    (0x0981, 0x0983),
    (0x0985, 0x098C),
    (0x098F, 0x0990),
    (0x0993, 0x09A8),
    (0x09AA, 0x09B0),
    (0x09B2, 0x09B2),
    (0x09B6, 0x09B9),
    (0x09BC, 0x09BC),
    (0x09BE, 0x09C4),
    (0x09C7, 0x09C8),
    (0x09CB, 0x09CD),
    (0x09D7, 0x09D7),
    (0x09DC, 0x09DD),
    (0x09DF, 0x09E3),
    (0x09E6, 0x09F1),
    (0x0A02, 0x0A02),
    (0x0A05, 0x0A0A),
    (0x0A0F, 0x0A10),
    (0x0A13, 0x0A28),
    (0x0A2A, 0x0A30),
    (0x0A32, 0x0A33),
    (0x0A35, 0x0A36),
    (0x0A38, 0x0A39),
    (0x0A3C, 0x0A3C),
    (0x0A3E, 0x0A42),
    (0x0A47, 0x0A48),
    (0x0A4B, 0x0A4D),
    (0x0A59, 0x0A5C),
    (0x0A5E, 0x0A5E),
    (0x0A66, 0x0A74),
    (0x0A81, 0x0A83),
    (0x0A85, 0x0A8B),
    (0x0A8D, 0x0A8D),
    (0x0A8F, 0x0A91),
    (0x0A93, 0x0AA8),
    (0x0AAA, 0x0AB0),
    (0x0AB2, 0x0AB3),
    (0x0AB5, 0x0AB9),
    (0x0ABC, 0x0AC5),
    (0x0AC7, 0x0AC9),
    (0x0ACB, 0x0ACD),
    (0x0AE0, 0x0AE0),
    (0x0AE6, 0x0AEF),
    (0x0B01, 0x0B03),
    (0x0B05, 0x0B0C),
    (0x0B0F, 0x0B10),
    (0x0B13, 0x0B28),
    (0x0B2A, 0x0B30),
    (0x0B32, 0x0B33),
    (0x0B36, 0x0B39),
    (0x0B3C, 0x0B43),
    (0x0B47, 0x0B48),
    (0x0B4B, 0x0B4D),
    (0x0B56, 0x0B57),
    (0x0B5C, 0x0B5D),
    (0x0B5F, 0x0B61),
    (0x0B66, 0x0B6F),
    (0x0B82, 0x0B83),
    (0x0B85, 0x0B8A),
    (0x0B8E, 0x0B90),
    (0x0B92, 0x0B95),
    (0x0B99, 0x0B9A),
    (0x0B9C, 0x0B9C),
    (0x0B9E, 0x0B9F),
    (0x0BA3, 0x0BA4),
    (0x0BA8, 0x0BAA),
    (0x0BAE, 0x0BB5),
    (0x0BB7, 0x0BB9),
    (0x0BBE, 0x0BC2),
    (0x0BC6, 0x0BC8),
    (0x0BCA, 0x0BCD),
    (0x0BD7, 0x0BD7),
    (0x0BE7, 0x0BEF),
    (0x0C01, 0x0C03),
    (0x0C05, 0x0C0C),
    (0x0C0E, 0x0C10),
    (0x0C12, 0x0C28),
    (0x0C2A, 0x0C33),
    (0x0C35, 0x0C39),
    (0x0C3E, 0x0C44),
    (0x0C46, 0x0C48),
    (0x0C4A, 0x0C4D),
    (0x0C55, 0x0C56),
    (0x0C60, 0x0C61),
    (0x0C66, 0x0C6F),
    (0x0C82, 0x0C83),
    (0x0C85, 0x0C8C),
    (0x0C8E, 0x0C90),
    (0x0C92, 0x0CA8),
    (0x0CAA, 0x0CB3),
    (0x0CB5, 0x0CB9),
    (0x0CBE, 0x0CC4),
    (0x0CC6, 0x0CC8),
    (0x0CCA, 0x0CCD),
    (0x0CD5, 0x0CD6),
    (0x0CDE, 0x0CDE),
    (0x0CE0, 0x0CE1),
    (0x0CE6, 0x0CEF),
    (0x0D02, 0x0D03),
    (0x0D05, 0x0D0C),
    (0x0D0E, 0x0D10),
    (0x0D12, 0x0D28),
    (0x0D2A, 0x0D39),
    (0x0D3E, 0x0D43),
    (0x0D46, 0x0D48),
    (0x0D4A, 0x0D4D),
    (0x0D57, 0x0D57),
    (0x0D60, 0x0D61),
    (0x0D66, 0x0D6F),
    (0x0E01, 0x0E2E),
    (0x0E30, 0x0E3A),
    (0x0E40, 0x0E4E),
    (0x0E50, 0x0E59),
    (0x0E81, 0x0E82),
    (0x0E84, 0x0E84),
    (0x0E87, 0x0E88),
    (0x0E8A, 0x0E8A),
    (0x0E8D, 0x0E8D),
    (0x0E94, 0x0E97),
    (0x0E99, 0x0E9F),
    (0x0EA1, 0x0EA3),
    (0x0EA5, 0x0EA5),
    (0x0EA7, 0x0EA7),
    (0x0EAA, 0x0EAB),
    (0x0EAD, 0x0EAE),
    (0x0EB0, 0x0EB9),
    (0x0EBB, 0x0EBD),
    (0x0EC0, 0x0EC4),
    (0x0EC6, 0x0EC6),
    (0x0EC8, 0x0ECD),
    (0x0ED0, 0x0ED9),
    (0x0F18, 0x0F19),
    (0x0F20, 0x0F29),
    (0x0F35, 0x0F35),
    (0x0F37, 0x0F37),
    (0x0F39, 0x0F39),
    (0x0F3E, 0x0F47),
    (0x0F49, 0x0F69),
    (0x0F71, 0x0F84),
    (0x0F86, 0x0F8B),
    (0x0F90, 0x0F95),
    (0x0F97, 0x0F97),
    (0x0F99, 0x0FAD),
    (0x0FB1, 0x0FB7),
    (0x0FB9, 0x0FB9),
    (0x10A0, 0x10C5),
    (0x10D0, 0x10F6),
    (0x1100, 0x1100),
    (0x1102, 0x1103),
    (0x1105, 0x1107),
    (0x1109, 0x1109),
    (0x110B, 0x110C),
    (0x110E, 0x1112),
    (0x113C, 0x113C),
    (0x113E, 0x113E),
    (0x1140, 0x1140),
    (0x114C, 0x114C),
    (0x114E, 0x114E),
    (0x1150, 0x1150),
    (0x1154, 0x1155),
    (0x1159, 0x1159),
    (0x115F, 0x1161),
    (0x1163, 0x1163),
    (0x1165, 0x1165),
    (0x1167, 0x1167),
    (0x1169, 0x1169),
    (0x116D, 0x116E),
    (0x1172, 0x1173),
    (0x1175, 0x1175),
    (0x119E, 0x119E),
    (0x11A8, 0x11A8),
    (0x11AB, 0x11AB),
    (0x11AE, 0x11AF),
    (0x11B7, 0x11B8),
    (0x11BA, 0x11BA),
    (0x11BC, 0x11C2),
    (0x11EB, 0x11EB),
    (0x11F0, 0x11F0),
    (0x11F9, 0x11F9),
    (0x1E00, 0x1E9B),
    (0x1EA0, 0x1EF9),
    (0x1F00, 0x1F15),
    (0x1F18, 0x1F1D),
    (0x1F20, 0x1F45),
    (0x1F48, 0x1F4D),
    (0x1F50, 0x1F57),
    (0x1F59, 0x1F59),
    (0x1F5B, 0x1F5B),
    (0x1F5D, 0x1F5D),
    (0x1F5F, 0x1F7D),
    (0x1F80, 0x1FB4),
    (0x1FB6, 0x1FBC),
    (0x1FBE, 0x1FBE),
    (0x1FC2, 0x1FC4),
    (0x1FC6, 0x1FCC),
    (0x1FD0, 0x1FD3),
    (0x1FD6, 0x1FDB),
    (0x1FE0, 0x1FEC),
    (0x1FF2, 0x1FF4),
    (0x1FF6, 0x1FFC),
    (0x20D0, 0x20DC),
    (0x20E1, 0x20E1),
    (0x2126, 0x2126),
    (0x212A, 0x212B),
    (0x212E, 0x212E),
    (0x2180, 0x2182),
    (0x3005, 0x3005),
    (0x3007, 0x3007),
    (0x3021, 0x302F),
    (0x3031, 0x3035),
    (0x3041, 0x3094),
    (0x3099, 0x309A),
    (0x309D, 0x309E),
    (0x30A1, 0x30FA),
    (0x30FC, 0x30FE),
    (0x3105, 0x312C),
    (0x4E00, 0x9FA5),
    (0xAC00, 0xD7A3),
];
