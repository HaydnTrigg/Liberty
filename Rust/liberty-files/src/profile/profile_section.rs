use liberty_platform::{eq_ignore_case, starts_with_ignore_case};

use crate::ini::Numbers;

const VALID_UNSIGNED_CHARACTERS: &str = "0123456789truefalsynoxTRUEFALSYNOX+-";
const VALID_FLOAT_CHARACTERS: &str = "0123456789eE.+-";

const NEGATIVE_NAN_BITS: u64 = 0xFFF8000000000000;

#[derive(Debug, Default)]
pub struct ProfileSection {
    lines: Vec<String>,
}

static NONE: ProfileSection = ProfileSection { lines: Vec::new() };

impl ProfileSection {
    pub(crate) fn new(lines: Vec<String>) -> Self {
        ProfileSection { lines }
    }

    pub fn none() -> &'static ProfileSection {
        &NONE
    }

    pub fn lines(&self) -> &[String] {
        &self.lines
    }

    pub fn get_value(&self, key: &str) -> Option<String> {
        let key_length = key.encode_utf16().count();
        for raw_line in &self.lines {
            let line = raw_line.trim_start_matches([' ', '\t']);
            if line.encode_utf16().count() < key_length || !starts_with_ignore_case(line, key) {
                continue;
            }
            let after = unit_offset(line, key_length);
            if let Some(next) = line[after..].chars().next()
                && (next.is_ascii_alphanumeric() || next == '_')
            {
                continue;
            }
            if let Some(equals) = line[after..].find('=') {
                return Some(
                    line[after + equals + 1..]
                        .trim_start_matches(' ')
                        .to_string(),
                );
            }
        }
        None
    }

    pub fn get_unsigned(&self, key: &str, default_value: u32) -> u32 {
        match self.get_value(key) {
            Some(value) => Self::parse_unsigned(&value),
            None => default_value,
        }
    }

    pub fn get_bool(&self, key: &str, default_value: bool) -> bool {
        self.get_unsigned(key, if default_value { 1 } else { 0 }) != 0
    }

    pub fn get_float(&self, key: &str, default_value: f32) -> f32 {
        match self.get_value(key) {
            Some(value) => Self::parse_float(&value),
            None => default_value,
        }
    }

    pub fn parse_float(value: &str) -> f32 {
        let length = value
            .chars()
            .take_while(|&character| VALID_FLOAT_CHARACTERS.contains(character))
            .count();
        let value = if length > 0 { &value[..length] } else { value };
        let mut ends: Vec<usize> = value
            .char_indices()
            .map(|(index, _)| index)
            .skip(1)
            .collect();
        ends.push(value.len());
        for &end in ends.iter().rev() {
            if let Some(result) = try_parse_double(&value[..end]) {
                return result as f32;
            }
        }
        0.0
    }

    pub fn parse_unsigned(value: &str) -> u32 {
        let length = value
            .chars()
            .take_while(|&character| VALID_UNSIGNED_CHARACTERS.contains(character))
            .count();
        let value = if length > 0 { &value[..length] } else { value };
        if eq_ignore_case(value, "true") || eq_ignore_case(value, "yes") {
            return 1;
        }
        if eq_ignore_case(value, "false") || eq_ignore_case(value, "no") {
            return 0;
        }
        if value.contains('x') || value.contains('X') {
            Numbers::parse_clamped_hexadecimal(value, true)
        } else {
            Numbers::parse_clamped_int(value) as u32
        }
    }
}

fn unit_offset(text: &str, units: usize) -> usize {
    let mut counted = 0;
    for (index, character) in text.char_indices() {
        if counted >= units {
            return index;
        }
        counted += character.len_utf16();
    }
    text.len()
}

fn is_white(character: char) -> bool {
    character == ' ' || ('\t'..='\r').contains(&character)
}

pub fn try_parse_double(text: &str) -> Option<f64> {
    parse_number(text).or_else(|| parse_symbol(text))
}

fn parse_number(text: &str) -> Option<f64> {
    let bytes = text.as_bytes();
    let mut position = 0;
    while position < bytes.len() && is_white(bytes[position] as char) {
        position += 1;
    }
    let mut negative = false;
    if position < bytes.len() && (bytes[position] == b'+' || bytes[position] == b'-') {
        negative = bytes[position] == b'-';
        position += 1;
    }
    let mut digits = String::new();
    let mut integral = 0;
    while position < bytes.len() && bytes[position].is_ascii_digit() {
        digits.push(bytes[position] as char);
        integral += 1;
        position += 1;
    }
    let mut fraction = 0;
    if position < bytes.len() && bytes[position] == b'.' {
        position += 1;
        digits.push('.');
        while position < bytes.len() && bytes[position].is_ascii_digit() {
            digits.push(bytes[position] as char);
            fraction += 1;
            position += 1;
        }
    }
    if integral + fraction == 0 {
        return None;
    }
    if position < bytes.len() && (bytes[position] | 0x20) == b'e' {
        let mut exponent_position = position + 1;
        let mut exponent_negative = false;
        if exponent_position < bytes.len()
            && (bytes[exponent_position] == b'+' || bytes[exponent_position] == b'-')
        {
            exponent_negative = bytes[exponent_position] == b'-';
            exponent_position += 1;
        }
        if exponent_position < bytes.len() && bytes[exponent_position].is_ascii_digit() {
            let mut exponent: i32 = 0;
            while exponent_position < bytes.len() && bytes[exponent_position].is_ascii_digit() {
                exponent = (exponent * 10 + (bytes[exponent_position] - b'0') as i32).min(9999);
                exponent_position += 1;
            }
            digits.push_str(&format!(
                "e{}{exponent}",
                if exponent_negative { "-" } else { "" }
            ));
            position = exponent_position;
        }
    }
    while position < bytes.len() && is_white(bytes[position] as char) {
        position += 1;
    }
    if bytes[position..].iter().any(|&byte| byte != 0) {
        return None;
    }
    let value: f64 = format!("0{digits}").parse().ok()?;
    Some(if negative { -value } else { value })
}

fn parse_symbol(text: &str) -> Option<f64> {
    let text = text.trim();
    if eq_ignore_case(text, "Infinity") {
        return Some(f64::INFINITY);
    }
    if eq_ignore_case(text, "-Infinity") {
        return Some(f64::NEG_INFINITY);
    }
    if eq_ignore_case(text, "NaN") {
        return Some(f64::from_bits(NEGATIVE_NAN_BITS));
    }
    if let Some(rest) = text.strip_prefix('+') {
        if eq_ignore_case(rest, "Infinity") {
            return Some(f64::INFINITY);
        }
        if eq_ignore_case(rest, "NaN") {
            return Some(f64::from_bits(NEGATIVE_NAN_BITS));
        }
        return None;
    }
    if let Some(rest) = text.strip_prefix('-')
        && eq_ignore_case(rest, "NaN")
    {
        return Some(f64::from_bits(NEGATIVE_NAN_BITS));
    }
    None
}
