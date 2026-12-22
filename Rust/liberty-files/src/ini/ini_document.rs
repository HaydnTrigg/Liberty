use indexmap::IndexMap;

use super::Unit;
use super::ini_value::{IniValue, IniValueKind};
use super::numbers::{comma_separated_field, zero_terminated};

const BINI_SIGNATURE: u32 = 0x494E4942;
const BINI_HEADER_SIZE: usize = 12;
const BINI_STRING_TABLE_FIELD: usize = 8;
const BLOCK_SIZE: usize = 4;
const VALUE_SIZE: usize = 3;
const PARAMETER_SIZE: usize = 5;
const LINE_LENGTH: usize = 1023;

#[derive(Debug)]
pub(crate) struct IniEntry {
    pub(crate) name: String,
    pub(crate) values: Vec<IniValue>,
    pub(crate) text: Option<String>,
    pub(crate) ends_file: bool,
}

pub(crate) static NONE_ENTRY: IniEntry = IniEntry {
    name: String::new(),
    values: Vec::new(),
    text: Some(String::new()),
    ends_file: false,
};

impl IniEntry {
    pub(crate) fn value(&self) -> String {
        match &self.text {
            Some(text) => text.clone(),
            None => self
                .values
                .iter()
                .map(IniValue::string)
                .collect::<Vec<String>>()
                .join(", "),
        }
    }
}

#[derive(Debug)]
pub(crate) struct IniSection {
    pub(crate) name: String,
    pub(crate) ends_file: bool,
    pub(crate) entries: Vec<IniEntry>,
}

pub(crate) static NONE_SECTION: IniSection = IniSection {
    name: String::new(),
    ends_file: true,
    entries: Vec::new(),
};

impl IniSection {
    fn new(name: String, ends_file: bool) -> Self {
        IniSection {
            name,
            ends_file,
            entries: Vec::new(),
        }
    }
}

#[derive(Debug)]
pub(crate) struct IniDocument {
    pub(crate) file_name: String,
    pub(crate) is_text: bool,
    pub(crate) sections: Vec<IniSection>,
}

impl IniDocument {
    pub(crate) fn empty() -> Self {
        IniDocument {
            file_name: String::new(),
            is_text: false,
            sections: vec![IniSection::new(String::new(), true)],
        }
    }

    fn new(file_name: &str, is_text: bool) -> Self {
        IniDocument {
            file_name: file_name.to_string(),
            is_text,
            sections: Vec::new(),
        }
    }

    pub(crate) fn parse(content: &[u8], file_name: &str) -> Self {
        if content.len() >= BINI_HEADER_SIZE
            && read_u32(content, 0) == BINI_SIGNATURE
            && read_u32(content, BINI_STRING_TABLE_FIELD) < content.len() as u32
        {
            Self::parse_binary(content, file_name)
        } else {
            Self::parse_text(content, file_name)
        }
    }

    fn parse_binary(content: &[u8], file_name: &str) -> Self {
        let mut document = IniDocument::new(file_name, false);
        let strings = read_u32(content, BINI_STRING_TABLE_FIELD) as i32 as usize;
        let table = &content[strings..];
        let mut decoded: IndexMap<i32, String> = IndexMap::new();

        let mut position = BINI_HEADER_SIZE;
        document
            .sections
            .push(IniSection::new(String::new(), position >= strings));
        while position < strings && position + BLOCK_SIZE <= content.len() {
            let value_count = read_u16(content, position + 2) as i32;
            let name = string_at(table, &mut decoded, read_u16(content, position) as i32);
            let mut section = IniSection::new(name, position + BLOCK_SIZE >= strings);
            position += BLOCK_SIZE;
            let mut value = 0;
            while value < value_count && position + VALUE_SIZE <= content.len() {
                let name_offset = read_u16(content, position) as i32;
                let mut values = vec![IniValue::default(); content[position + 2] as usize];
                position += VALUE_SIZE;
                let mut index = 0;
                while index < values.len() && position + PARAMETER_SIZE <= content.len() {
                    let bits = read_u32(content, position + 1) as i32;
                    values[index] = match content[position] {
                        kind if kind == IniValueKind::Byte as u8 => {
                            IniValue::new(IniValueKind::Byte, bits & 0xFF, String::new())
                        }
                        kind if kind == IniValueKind::Int as u8 => {
                            IniValue::new(IniValueKind::Int, bits, String::new())
                        }
                        kind if kind == IniValueKind::Float as u8 => {
                            IniValue::new(IniValueKind::Float, bits, String::new())
                        }
                        kind if kind == IniValueKind::String as u8 => IniValue::new(
                            IniValueKind::String,
                            0,
                            string_at(table, &mut decoded, bits),
                        ),
                        _ => IniValue::new(IniValueKind::None, 0, String::new()),
                    };
                    index += 1;
                    position += PARAMETER_SIZE;
                }
                section.entries.push(IniEntry {
                    name: string_at(table, &mut decoded, name_offset),
                    values,
                    text: None,
                    ends_file: position >= strings,
                });
                value += 1;
            }
            document.sections.push(section);
        }
        document
    }

    pub(crate) fn parse_text(content: &[u8], file_name: &str) -> Self {
        let mut document = IniDocument::new(file_name, true);
        document
            .sections
            .push(IniSection::new(String::new(), content.is_empty()));
        let mut section = Some(0);
        let mut position = 0;
        while position < content.len() {
            let line = next_line(content, &mut position);
            let ends_file = position >= content.len();
            let line = trim_start(line);
            if line.is_empty() || line[0] == 0 || line[0] == b';' {
                continue;
            }
            if line[0] == b'[' {
                let name = trimmed(&line[1..], b"]");
                section = if name.first() == Some(&b';') {
                    None
                } else {
                    document
                        .sections
                        .push(IniSection::new(u8::text(&name), ends_file));
                    Some(document.sections.len() - 1)
                };
                continue;
            }
            let end = line
                .iter()
                .position(|&character| character == b'=' || character == b';');
            let value_text = match end {
                Some(end) if line[end] == b'=' => trimmed(trim_start(&line[end + 1..]), b";"),
                _ => Vec::new(),
            };
            let values = if value_text.is_empty() {
                Vec::new()
            } else {
                let count = value_text
                    .iter()
                    .filter(|&&character| character == b',')
                    .count()
                    + 1;
                (0..count)
                    .map(|index| {
                        IniValue::new(
                            IniValueKind::Field,
                            0,
                            u8::text(comma_separated_field(&value_text, index as u32)),
                        )
                    })
                    .collect()
            };
            if let Some(index) = section {
                document.sections[index].entries.push(IniEntry {
                    name: u8::text(&trimmed(line, b"=;")),
                    values,
                    text: Some(u8::text(&value_text)),
                    ends_file,
                });
            }
        }
        document
    }
}

fn read_u16(content: &[u8], offset: usize) -> u16 {
    u16::from_le_bytes([content[offset], content[offset + 1]])
}

fn read_u32(content: &[u8], offset: usize) -> u32 {
    u32::from_le_bytes([
        content[offset],
        content[offset + 1],
        content[offset + 2],
        content[offset + 3],
    ])
}

fn string_at(table: &[u8], decoded: &mut IndexMap<i32, String>, offset: i32) -> String {
    if let Some(text) = decoded.get(&offset) {
        return text.clone();
    }
    let rest = &table[offset.min(table.len() as i32) as usize..];
    let end = rest.iter().position(|&byte| byte == 0);
    let text = u8::text(match end {
        Some(end) => &rest[..end],
        None => rest,
    });
    decoded.insert(offset, text.clone());
    text
}

fn next_line<'a>(content: &'a [u8], position: &mut usize) -> &'a [u8] {
    let text = &content[*position..*position + LINE_LENGTH.min(content.len() - *position)];
    let Some(end) = text
        .iter()
        .position(|&character| character == b'\r' || character == b'\n')
    else {
        *position += text.len();
        return text;
    };
    let mut next = end + 1;
    if next < text.len() && text[next] == if text[end] == b'\r' { b'\n' } else { b'\r' } {
        next += 1;
    }
    *position += next;
    &text[..end]
}

fn trim_start(text: &[u8]) -> &[u8] {
    let start = text
        .iter()
        .position(|&character| character != b' ' && character != b'\t')
        .unwrap_or(text.len());
    &text[start..]
}

fn trimmed(text: &[u8], terminators: &[u8]) -> Vec<u8> {
    let end = text
        .iter()
        .position(|character| terminators.contains(character))
        .unwrap_or(text.len());
    let text = &text[..end];
    let length = text
        .iter()
        .rposition(|&character| character != b' ' && character != b'\t')
        .map_or(0, |last| last + 1);
    zero_terminated(&text[..length]).to_vec()
}
