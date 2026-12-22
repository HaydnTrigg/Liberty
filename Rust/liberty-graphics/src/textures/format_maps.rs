use liberty_files::profile::ProfileSection;

use crate::PixelFormat;

#[derive(Clone, Debug)]
struct FormatMap {
    values: [i32; 6],
    format: PixelFormat,
}

impl FormatMap {
    fn matches(&self, widths: &[u32; 5], alpha_used: u32) -> bool {
        for (index, width) in widths.iter().enumerate() {
            if self.values[index] >= 0 && *width != self.values[index] as u32 {
                return false;
            }
        }
        self.values[5] < 0 || alpha_used == self.values[5] as u32
    }
}

#[derive(Clone, Debug)]
pub(crate) struct FormatMaps {
    maps: Vec<FormatMap>,
}

impl FormatMaps {
    pub fn new(profile: &ProfileSection) -> FormatMaps {
        let mut maps = FormatMaps { maps: Vec::new() };
        maps.add(8, 8, 8, 8, -1, 0, PixelFormat::R5G6B5);
        maps.add(-1, -1, -1, -1, 1, 0, PixelFormat::A1R5G5B5);
        maps.add(-1, -1, -1, -1, 4, 0, PixelFormat::A4R4G4B4);
        maps.add(-1, -1, -1, -1, 8, 0, PixelFormat::A8R8G8B8);
        maps.add(-1, -1, -1, -1, -1, 0, PixelFormat::X8R8G8B8);
        maps.add(-1, -1, -1, -1, -1, 1, PixelFormat::A1R5G5B5);
        maps.add(-1, -1, -1, -1, -1, 4, PixelFormat::A4R4G4B4);
        maps.add(-1, -1, -1, -1, -1, -1, PixelFormat::A8R8G8B8);

        for line in profile.lines() {
            maps.read_line(line);
        }
        maps
    }

    pub fn choose(&self, source: PixelFormat, format: &mut PixelFormat) -> bool {
        *format = PixelFormat::Unknown;
        if source.is_compressed() {
            *format = source;
            return true;
        }
        if source == PixelFormat::Unknown {
            return false;
        }

        let layout = source.layout();
        let widths: [u32; 5] = if layout.indexed {
            [8, 8, 8, 8, 0]
        } else {
            [
                layout.bits as u32,
                Self::width(layout.red_mask),
                Self::width(layout.green_mask),
                Self::width(layout.blue_mask),
                Self::width(layout.alpha_mask),
            ]
        };
        let alpha_used = if layout.indexed { 0 } else { widths[4] };
        for map in &self.maps {
            if map.matches(&widths, alpha_used) {
                *format = map.format;
                return true;
            }
        }
        false
    }

    fn width(mask: u32) -> u32 {
        mask.count_ones()
    }

    #[allow(clippy::too_many_arguments)]
    fn add(
        &mut self,
        bits: i32,
        red: i32,
        green: i32,
        blue: i32,
        alpha: i32,
        alpha_used: i32,
        format: PixelFormat,
    ) {
        self.maps.push(FormatMap {
            values: [bits, red, green, blue, alpha, alpha_used],
            format,
        });
    }

    fn read_line(&mut self, line: &str) {
        let line: Vec<char> = line.chars().collect();
        let comment = line.iter().position(|&character| character == ';');
        let mut text: &[char] = match comment {
            Some(index) => &line[..index],
            None => &line,
        };
        while let Some((&first, rest)) = text.split_first() {
            if first == ' ' || first == '\t' {
                text = rest;
            } else {
                break;
            }
        }
        if text.len() >= 3
            && text[..3]
                .iter()
                .collect::<String>()
                .eq_ignore_ascii_case("cle")
        {
            self.maps.clear();
            return;
        }
        let equals = text.iter().position(|&character| character == '=');
        let mask: &[char] = match equals {
            Some(index) => &text[..index],
            None => text,
        };
        let mut four_cc: &[char] = match equals {
            Some(index) => &text[index + 1..],
            None => &[],
        };
        while let Some((&first, rest)) = four_cc.split_first() {
            if first == ' ' || first == '\t' {
                four_cc = rest;
            } else {
                break;
            }
        }
        if four_cc.is_empty() {
            return;
        }

        let mut fields = [0i32; 6];
        let mut position = 0usize;
        for (field, slot) in fields.iter_mut().enumerate() {
            let start = position;
            while position < mask.len()
                && (mask[position] == ' '
                    || mask[position] == '\t'
                    || (field > 0 && mask[position] == ':'))
            {
                position += 1;
            }
            while position < mask.len()
                && (mask[position].is_ascii_digit() || mask[position] == '*')
            {
                position += 1;
            }
            let value: String = if start < mask.len() {
                mask[start..position].iter().collect()
            } else {
                String::new()
            };
            *slot = if value.contains('*') {
                -1
            } else {
                Self::parse_integer(&value)
            };
            position += 1;
        }
        let four_cc: String = four_cc.iter().collect();
        self.maps.push(FormatMap {
            values: fields,
            format: Self::from_four_cc(&four_cc),
        });
    }

    fn parse_integer(text: &str) -> i32 {
        let rest: Vec<char> = text
            .chars()
            .skip_while(|character| {
                matches!(character, ' ' | '\t' | '\r' | '\n' | '\u{b}' | '\u{c}')
            })
            .collect();
        let negative = !rest.is_empty() && rest[0] == '-';
        let mut digits: &[char] = &rest;
        if !digits.is_empty() && (digits[0] == '+' || digits[0] == '-') {
            digits = &digits[1..];
        }
        let mut result: i32 = 0;
        for character in digits {
            if !character.is_ascii_digit() {
                break;
            }
            result = result
                .wrapping_mul(10)
                .wrapping_add(*character as i32 - '0' as i32);
        }
        if negative {
            result.wrapping_neg()
        } else {
            result
        }
    }

    fn from_four_cc(four_cc: &str) -> PixelFormat {
        let key: String = four_cc.chars().take(4).collect();
        match key.as_str() {
            "DAOP" => PixelFormat::R5G6B5,
            "DAOT" => PixelFormat::X8R8G8B8,
            "DAAA" => PixelFormat::A8,
            "DAAL" => PixelFormat::A8L8,
            "DAA1" => PixelFormat::A1R5G5B5,
            "DAA4" => PixelFormat::A4R4G4B4,
            "DAA8" => PixelFormat::A8R8G8B8,
            "DXT1" => PixelFormat::Dxt1,
            "DXT2" => PixelFormat::Dxt2,
            "DXT3" => PixelFormat::Dxt3,
            "DXT4" => PixelFormat::Dxt4,
            "DXT5" => PixelFormat::Dxt5,
            _ => PixelFormat::Unknown,
        }
    }
}
