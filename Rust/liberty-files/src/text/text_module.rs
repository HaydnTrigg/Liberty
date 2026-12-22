use indexmap::{IndexMap, IndexSet};

const BLOCK_SHIFT: u32 = 4;
const ID_START: usize = 2;
const BYTE_ORDER_MARK: u16 = 0xFEFF;

pub(crate) struct TextModule {
    texts: Vec<u16>,
    strings: IndexMap<u16, (usize, usize)>,
    infocards: IndexMap<u16, (usize, usize)>,
    blocks: IndexSet<i32>,
}

impl TextModule {
    fn new(
        texts: Vec<u16>,
        strings: IndexMap<u16, (usize, usize)>,
        infocards: IndexMap<u16, (usize, usize)>,
    ) -> Self {
        let mut blocks = IndexSet::new();
        for &id in strings.keys() {
            blocks.insert((id >> BLOCK_SHIFT) as i32);
        }
        TextModule {
            texts,
            strings,
            infocards,
            blocks,
        }
    }

    pub(crate) fn empty() -> Self {
        Self::new(vec![b' ' as u16], IndexMap::new(), IndexMap::new())
    }

    pub(crate) fn read(content: &[u8], path: &str) -> Result<TextModule, String> {
        let mut all_text: Vec<u16> = Vec::new();
        let mut strings = IndexMap::new();
        let mut infocards = IndexMap::new();
        let mut line_number = 0;
        for line in lines(content) {
            line_number += 1;
            let line: Vec<u16> = line.encode_utf16().collect();
            if line.is_empty() || line[0] == b'#' as u16 {
                continue;
            }
            let space = if line.len() < 3 {
                None
            } else {
                line[ID_START..]
                    .iter()
                    .position(|&unit| unit == b' ' as u16)
                    .map(|found| found + ID_START)
            };
            let id = match space {
                Some(space)
                    if line[1] == b' ' as u16
                        && (line[0] == b'S' as u16 || line[0] == b'H' as u16) =>
                {
                    parse_ushort(&line[ID_START..space])
                }
                _ => None,
            };
            let (Some(space), Some(id)) = (space, id) else {
                return Err(format!(
                    "{path}({line_number}): not \"S <id> <text>\" or \"H <id> <text>\""
                ));
            };
            let start = all_text.len();
            if line[0] == b'H' as u16 {
                all_text.push(BYTE_ORDER_MARK);
            }
            unescape(&line[space + 1..], &mut all_text, path, line_number)?;
            let entry = (start, all_text.len() - start);
            if line[0] == b'S' as u16 {
                strings.insert(id, entry);
            } else {
                infocards.insert(id, entry);
            }
        }
        if all_text.is_empty() {
            all_text.push(0);
        }
        Ok(Self::new(all_text, strings, infocards))
    }

    pub(crate) fn find_string(&self, id: u16) -> Option<String> {
        if let Some(&(start, length)) = self.strings.get(&id) {
            return Some(String::from_utf16_lossy(&self.texts[start..start + length]));
        }
        if self.blocks.contains(&((id >> BLOCK_SHIFT) as i32)) {
            Some(String::new())
        } else {
            None
        }
    }

    pub(crate) fn find_infocard(&self, id: u16) -> Option<String> {
        self.infocards
            .get(&id)
            .map(|&(start, length)| String::from_utf16_lossy(&self.texts[start..start + length]))
    }
}

fn lines(content: &[u8]) -> Vec<String> {
    let content = content.strip_prefix(&[0xEF, 0xBB, 0xBF]).unwrap_or(content);
    let text = String::from_utf8_lossy(content);
    let mut lines = Vec::new();
    let mut rest: &str = &text;
    while !rest.is_empty() {
        match rest.find(['\r', '\n']) {
            Some(end) => {
                lines.push(rest[..end].to_string());
                let skip = if rest[end..].starts_with("\r\n") {
                    2
                } else {
                    1
                };
                rest = &rest[end + skip..];
            }
            None => {
                lines.push(rest.to_string());
                rest = "";
            }
        }
    }
    lines
}

fn is_white(unit: u16) -> bool {
    unit == b' ' as u16 || (b'\t' as u16..=b'\r' as u16).contains(&unit)
}

fn parse_ushort(text: &[u16]) -> Option<u16> {
    let start = text
        .iter()
        .position(|&unit| !is_white(unit))
        .unwrap_or(text.len());
    let end = text
        .iter()
        .rposition(|&unit| !is_white(unit))
        .map_or(start, |last| last + 1);
    let mut digits = &text[start..end.max(start)];
    let mut negative = false;
    if let Some(&sign) = digits.first()
        && (sign == b'+' as u16 || sign == b'-' as u16)
    {
        negative = sign == b'-' as u16;
        digits = &digits[1..];
    }
    if digits.is_empty() {
        return None;
    }
    let mut value: u32 = 0;
    for &unit in digits {
        if !(b'0' as u16..=b'9' as u16).contains(&unit) {
            return None;
        }
        value = value * 10 + (unit - b'0' as u16) as u32;
        if value > u16::MAX as u32 {
            return None;
        }
    }
    if negative && value != 0 {
        return None;
    }
    Some(value as u16)
}

fn parse_hex_ushort(text: &[u16]) -> Option<u16> {
    let mut value: u16 = 0;
    for &unit in text {
        let digit = char::from_u32(unit as u32)?.to_digit(16)?;
        value = value * 16 + digit as u16;
    }
    Some(value)
}

fn unescape(
    text: &[u16],
    output: &mut Vec<u16>,
    path: &str,
    line_number: i32,
) -> Result<(), String> {
    let mut index = 0;
    while index < text.len() {
        let character = text[index];
        if character != b'\\' as u16 {
            output.push(character);
            index += 1;
            continue;
        }
        index += 1;
        let escape = if index < text.len() { text[index] } else { 0 };
        match escape {
            0x5C => output.push(b'\\' as u16),
            0x6E => output.push(b'\n' as u16),
            0x72 => output.push(b'\r' as u16),
            0x74 => output.push(b'\t' as u16),
            0x30 => output.push(0),
            0x75 if index + 4 < text.len()
                && parse_hex_ushort(&text[index + 1..index + 5]).is_some() =>
            {
                output.push(parse_hex_ushort(&text[index + 1..index + 5]).unwrap_or(0));
                index += 4;
            }
            _ => {
                return Err(format!(
                    "{path}({line_number}): an unknown escape \\{}",
                    String::from_utf16_lossy(&[escape])
                ));
            }
        }
        index += 1;
    }
    Ok(())
}
