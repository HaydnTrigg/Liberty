use liberty_platform::Log;

const MAX_HEX_EXPONENT: i32 = 100000;

const HEX_DIGIT_CLASS: u8 = 0x10;
const SPACE_CLASS: u8 = 0x40;

const POSITIVE_NAN_BITS: u64 = 0x7FFFFFFFFFFFFFFF;

const BLANKS: [u32; 6] = [
    b' ' as u32,
    b'\t' as u32,
    b'\n' as u32,
    0x0B,
    0x0C,
    b'\r' as u32,
];

static CHARACTER_CLASSES: [u8; 0x80] = build_character_classes();

pub(crate) trait Unit: Copy {
    fn code(self) -> u32;

    fn text(units: &[Self]) -> String;
}

impl Unit for u8 {
    fn code(self) -> u32 {
        self as u32
    }

    fn text(units: &[Self]) -> String {
        units.iter().map(|&unit| unit as char).collect()
    }
}

impl Unit for u16 {
    fn code(self) -> u32 {
        self as u32
    }

    fn text(units: &[Self]) -> String {
        String::from_utf16_lossy(units)
    }
}

pub struct Numbers;

macro_rules! on_units {
    ($text:expr, $function:ident $(, $argument:expr)*) => {
        if $text.is_ascii() {
            $function($text.as_bytes() $(, $argument)*)
        } else {
            $function(&$text.encode_utf16().collect::<Vec<u16>>() $(, $argument)*)
        }
    };
}

impl Numbers {
    pub fn zero_terminated(text: &str) -> &str {
        match text.find('\0') {
            Some(end) => &text[..end],
            None => text,
        }
    }

    pub fn parse_int(text: &str) -> i32 {
        on_units!(text, parse_int)
    }

    pub fn parse_clamped_int(text: &str) -> i32 {
        on_units!(text, parse_clamped_int)
    }

    pub fn parse_clamped_unsigned(text: &str) -> u32 {
        on_units!(text, parse_clamped_unsigned)
    }

    pub fn parse_clamped_hexadecimal(text: &str, allow_sign: bool) -> u32 {
        on_units!(text, parse_clamped_hexadecimal, allow_sign)
    }

    pub fn truncate_to_int(value: f64) -> i32 {
        (if value.is_nan() || value >= 9.223_372_036_854_776e18 || value < -9.223_372_036_854_776e18
        {
            i64::MIN
        } else {
            value as i64
        }) as i32
    }

    pub fn parse_double(text: &str) -> f64 {
        on_units!(text, parse_double)
    }

    pub fn format_g(value: f64) -> String {
        Self::format_g_with(value, 6, 3)
    }

    pub fn format_g_with(value: f64, precision: i32, exponent_digits: i32) -> String {
        if value.is_nan() {
            return if value.is_sign_negative() {
                "-nan(ind)".to_string()
            } else {
                "nan".to_string()
            };
        }
        let sign = if value.is_sign_negative() { "-" } else { "" };
        if value.is_infinite() {
            return format!("{sign}inf");
        }
        let magnitude = value.abs();
        if magnitude == 0.0 {
            return format!("{sign}0");
        }
        let precision = precision.max(1);
        let scientific = format!("{:.*e}", (precision - 1) as usize, magnitude);
        let exponent_mark = scientific.find('e').unwrap_or(scientific.len());
        let exponent: i32 = scientific[exponent_mark + 1..].parse().unwrap_or(0);
        if exponent >= -4 && exponent < precision {
            return format!(
                "{sign}{}",
                trim_zeros(&format!(
                    "{:.*}",
                    (precision - 1 - exponent) as usize,
                    magnitude
                ))
            );
        }
        let digits = format!(
            "{:0>width$}",
            exponent.unsigned_abs(),
            width = exponent_digits.max(0) as usize
        );
        format!(
            "{sign}{}e{}{digits}",
            trim_zeros(&scientific[..exponent_mark]),
            if exponent < 0 { '-' } else { '+' }
        )
    }

    pub fn comma_separated_field(text: &str, index: u32) -> String {
        if text.is_ascii() {
            u8::text(comma_separated_field(text.as_bytes(), index))
        } else {
            u16::text(comma_separated_field(
                &text.encode_utf16().collect::<Vec<u16>>(),
                index,
            ))
        }
    }

    pub fn parse_number(text: &str) -> f64 {
        on_units!(text, parse_number)
    }

    pub fn is_number(text: &str) -> bool {
        on_units!(text, is_number)
    }
}

pub(crate) fn zero_terminated<U: Unit>(text: &[U]) -> &[U] {
    match text.iter().position(|unit| unit.code() == 0) {
        Some(end) => &text[..end],
        None => text,
    }
}

fn parse_int<U: Unit>(text: &[U]) -> i32 {
    let text = zero_terminated(text);
    let mut index = 0;
    while index < text.len() && is_blank(text[index].code()) {
        index += 1;
    }
    let sign = char_at(text, index);
    if sign == '-' as u32 || sign == '+' as u32 {
        index += 1;
    }
    let mut total: u32 = 0;
    while index < text.len() && is_digit(text[index].code()) {
        total = total
            .wrapping_mul(10)
            .wrapping_add(text[index].code() - '0' as u32);
        index += 1;
    }
    (if sign == '-' as u32 {
        0u32.wrapping_sub(total)
    } else {
        total
    }) as i32
}

fn parse_clamped_int<U: Unit>(text: &[U]) -> i32 {
    let (rest, negative) = signed(text);
    let magnitude = digits(rest, 10, 1u64 << 31) as i64;
    (if negative { -magnitude } else { magnitude }).clamp(i32::MIN as i64, i32::MAX as i64) as i32
}

fn parse_clamped_unsigned<U: Unit>(text: &[U]) -> u32 {
    let (rest, negative) = signed(text);
    clamped_unsigned(rest, 10, negative)
}

fn parse_clamped_hexadecimal<U: Unit>(text: &[U], allow_sign: bool) -> u32 {
    let (mut rest, negative) = if allow_sign {
        signed(text)
    } else {
        (trim_blanks(text), false)
    };
    if rest.len() > 2
        && rest[0].code() == '0' as u32
        && rest[1].code() | 0x20 == 'x' as u32
        && is_hex_digit(rest[2].code())
    {
        rest = &rest[2..];
    }
    clamped_unsigned(rest, 16, negative)
}

fn parse_double<U: Unit>(text: &[U]) -> f64 {
    let text = zero_terminated(text);
    let mut index = 0;
    while index < text.len() && is_blank(text[index].code()) {
        index += 1;
    }
    let mut negative = false;
    if index < text.len() && (text[index].code() == '-' as u32 || text[index].code() == '+' as u32)
    {
        negative = text[index].code() == '-' as u32;
        index += 1;
    }
    let rest = &text[index..];
    let value = if starts_with_ignore_case(rest, "inf") {
        f64::INFINITY
    } else if starts_with_ignore_case(rest, "nan") {
        f64::from_bits(POSITIVE_NAN_BITS)
    } else if rest.len() > 2
        && rest[0].code() == '0' as u32
        && rest[1].code() | 0x20 == 'x' as u32
        && is_hex_digit(rest[2].code())
        || rest.len() > 3
            && rest[0].code() == '0' as u32
            && rest[1].code() | 0x20 == 'x' as u32
            && rest[2].code() == '.' as u32
            && is_hex_digit(rest[3].code())
    {
        hex_float(&rest[2..])
    } else {
        let mut end = 0;
        while end < rest.len() && is_digit(rest[end].code()) {
            end += 1;
        }
        let mut digit_count = end;
        if end < rest.len() && rest[end].code() == '.' as u32 {
            end += 1;
            while end < rest.len() && is_digit(rest[end].code()) {
                end += 1;
                digit_count += 1;
            }
        }
        if digit_count == 0 {
            return 0.0;
        }
        if end < rest.len() && rest[end].code() | 0x20 == 'e' as u32 {
            let mut exponent = end + 1;
            if exponent < rest.len()
                && (rest[exponent].code() == '-' as u32 || rest[exponent].code() == '+' as u32)
            {
                exponent += 1;
            }
            if exponent < rest.len() && is_digit(rest[exponent].code()) {
                while exponent < rest.len() && is_digit(rest[exponent].code()) {
                    exponent += 1;
                }
                end = exponent;
            }
        }
        U::text(&rest[..end]).parse::<f64>().unwrap_or(0.0)
    };
    if negative { -value } else { value }
}

pub(crate) fn comma_separated_field<U: Unit>(text: &[U], mut index: u32) -> &[U] {
    let text = zero_terminated(text);
    let mut start = 0;
    let mut comma;
    loop {
        while start < text.len() && is_class(text[start].code(), SPACE_CLASS) {
            start += 1;
        }
        comma = text[start..]
            .iter()
            .position(|unit| unit.code() == ',' as u32);
        if index == 0 {
            break;
        }
        match comma {
            None => return &[],
            Some(found) => start += found + 1,
        }
        index -= 1;
    }
    let mut end = match comma {
        None => text.len(),
        Some(found) => start + found,
    };
    while end > start && is_class(text[end - 1].code(), SPACE_CLASS) {
        end -= 1;
    }
    &text[start..end]
}

fn parse_number<U: Unit>(text: &[U]) -> f64 {
    let text = zero_terminated(text);
    let mut position = 0;
    let mut sign = 1;
    let mut number_base = 10;
    if char_at(text, position) == '+' as u32 {
        position += 1;
    }
    if char_at(text, position) == '-' as u32 {
        sign = -1;
        position += 1;
    }
    if char_at(text, position) == '0' as u32 {
        position += 1;
        while char_at(text, position) == '0' as u32 {
            position += 1;
        }
        if char_at(text, position) | 0x20 == 'x' as u32 {
            position += 1;
            number_base = 16;
        }
    }

    let mut end = position;
    if number_base == 16 {
        while is_class(char_at(text, end), HEX_DIGIT_CLASS) {
            end += 1;
        }
        if char_at(text, end) == '.' as u32 {
            end += 1;
        }
        while is_class(char_at(text, end), HEX_DIGIT_CLASS) {
            end += 1;
        }
    } else if char_at(text, position) == '\'' as u32 {
        return (char_at(text, position + 1) as u8 as i8) as f64;
    } else if char_at(text, position) != 0 {
        while is_class(char_at(text, end), HEX_DIGIT_CLASS) {
            end += 1;
        }
        let length = end - position;
        if length > 0 {
            let last = char_at(text, end - 1) | 0x20;
            if length > 1 {
                if last == 'd' as u32 {
                    end -= 1;
                    number_base = 10;
                } else if last == 'b' as u32 {
                    end -= 1;
                    number_base = 2;
                }
            } else if char_at(text, end) == 'h' as u32 {
                number_base = 16;
            }
        }
    }

    let mut value = 0.0;
    if number_base == 10 {
        value = parse_double(&text[position..]);
    } else {
        let mut scale = 0.0;
        for index in position..end {
            let character = text[index].code();
            if character == '.' as u32 {
                scale = number_base as f64;
                continue;
            }
            let digit = digit_of(character);
            if digit >= number_base {
                Log::warning(&format!(
                    "ParseNumber: illegal BASE-N digit(s) in argument! '{}'",
                    U::text(text)
                ));
                break;
            }
            if scale > 0.0 {
                value += digit as f64 / scale;
                scale *= number_base as f64;
            } else {
                value = value * number_base as f64 + digit as f64;
            }
        }
    }
    if sign < 0 { -value } else { value }
}

fn is_number<U: Unit>(text: &[U]) -> bool {
    let text = zero_terminated(text);
    let mut index = 0;
    let mut exponent = false;
    let mut point = false;
    let mut sign = true;
    if char_at(text, index) == '-' as u32 || char_at(text, index) == '+' as u32 {
        index += 1;
    }
    if char_at(text, index) == '.' as u32 {
        index += 1;
        point = true;
    }
    if char_at(text, index) == '\'' as u32 {
        index += 1;
        if (b'a' as u32..=b'z' as u32).contains(&to_lower(char_at(text, index)))
            && char_at(text, index + 1) == '\'' as u32
        {
            return true;
        }
    }
    if char_at(text, index) == '0' as u32 && to_lower(char_at(text, index + 1)) == 'x' as u32 {
        index += 2;
        while index < text.len() {
            let character = to_lower(text[index].code());
            if !is_digit(character) && !(b'a' as u32..=b'f' as u32).contains(&character) {
                return false;
            }
            index += 1;
        }
        return true;
    }
    if !is_digit(char_at(text, index)) {
        return false;
    }
    index += 1;
    while index < text.len() {
        let character = text[index].code();
        index += 1;
        if is_digit(character) {
            continue;
        }
        if !sign && (character == '+' as u32 || character == '-' as u32) {
            sign = true;
        } else if !point && character == '.' as u32 {
            point = true;
        } else if !exponent && to_lower(character) == 'e' as u32 {
            exponent = true;
            sign = false;
        } else {
            return false;
        }
    }
    true
}

fn char_at<U: Unit>(text: &[U], index: usize) -> u32 {
    if index < text.len() {
        text[index].code()
    } else {
        0
    }
}

fn to_lower(character: u32) -> u32 {
    if (b'A' as u32..=b'Z' as u32).contains(&character) {
        character + 32
    } else {
        character
    }
}

fn is_blank(character: u32) -> bool {
    character == ' ' as u32 || (b'\t' as u32..=b'\r' as u32).contains(&character)
}

fn is_digit(character: u32) -> bool {
    (b'0' as u32..=b'9' as u32).contains(&character)
}

fn is_hex_digit(character: u32) -> bool {
    is_digit(character) || (b'a' as u32..=b'f' as u32).contains(&(character | 0x20))
}

fn is_class(character: u32, mask: u8) -> bool {
    CHARACTER_CLASSES[(character & 0x7F) as usize] & mask != 0
}

fn digit_of(character: u32) -> i32 {
    match character {
        0x80.. => CHARACTER_CLASSES[(character & 0x7F) as usize] as i32,
        0x30..=0x39 => (character - '0' as u32) as i32,
        0x41..=0x46 => (character - 'A' as u32 + 10) as i32,
        0x61..=0x66 => (character - 'a' as u32 + 10) as i32,
        _ => 0,
    }
}

fn trim_blanks<U: Unit>(text: &[U]) -> &[U] {
    let start = text
        .iter()
        .position(|unit| !BLANKS.contains(&unit.code()))
        .unwrap_or(text.len());
    &text[start..]
}

fn signed<U: Unit>(text: &[U]) -> (&[U], bool) {
    let text = trim_blanks(text);
    let negative = !text.is_empty() && text[0].code() == '-' as u32;
    if !text.is_empty() && (text[0].code() == '-' as u32 || text[0].code() == '+' as u32) {
        (&text[1..], negative)
    } else {
        (text, negative)
    }
}

fn clamped_unsigned<U: Unit>(digit_text: &[U], number_base: i32, negative: bool) -> u32 {
    let value = digits(digit_text, number_base, 1u64 << 32);
    if value > u32::MAX as u64 {
        u32::MAX
    } else if negative {
        0u32.wrapping_sub(value as u32)
    } else {
        value as u32
    }
}

fn digits<U: Unit>(text: &[U], number_base: i32, limit: u64) -> u64 {
    let mut value: u64 = 0;
    for unit in text {
        let character = unit.code();
        let digit = if is_hex_digit(character) {
            digit_of(character)
        } else {
            number_base
        };
        if digit >= number_base {
            break;
        }
        value = (value * number_base as u64 + digit as u64).min(limit);
    }
    value
}

fn starts_with_ignore_case<U: Unit>(text: &[U], prefix: &str) -> bool {
    text.len() >= prefix.len()
        && text
            .iter()
            .zip(prefix.bytes())
            .all(|(unit, byte)| to_lower(unit.code()) == to_lower(byte as u32))
}

fn hex_float<U: Unit>(text: &[U]) -> f64 {
    let mut value = 0.0;
    let mut index = 0;
    let mut scale = 0;
    let mut point = false;
    while index < text.len() {
        let character = text[index].code();
        if character == '.' as u32 && !point {
            point = true;
            index += 1;
            continue;
        }
        if !is_hex_digit(character) {
            break;
        }
        value = value * 16.0 + digit_of(character) as f64;
        if point {
            scale -= 4;
        }
        index += 1;
    }
    if index < text.len() && text[index].code() | 0x20 == 'p' as u32 {
        let mut exponent_index = index + 1;
        let mut negative = false;
        if exponent_index < text.len()
            && (text[exponent_index].code() == '-' as u32
                || text[exponent_index].code() == '+' as u32)
        {
            negative = text[exponent_index].code() == '-' as u32;
            exponent_index += 1;
        }
        if exponent_index < text.len() && is_digit(text[exponent_index].code()) {
            let mut exponent = 0;
            while exponent_index < text.len() && is_digit(text[exponent_index].code()) {
                exponent = (exponent * 10 + text[exponent_index].code() as i32 - '0' as i32)
                    .min(MAX_HEX_EXPONENT);
                exponent_index += 1;
            }
            scale += if negative { -exponent } else { exponent };
        }
    }
    scale_b(value, scale)
}

fn scale_b(x: f64, mut n: i32) -> f64 {
    let mut y = x;
    if n > 1023 {
        y *= f64::from_bits(0x7FE0000000000000);
        n -= 1023;
        if n > 1023 {
            y *= f64::from_bits(0x7FE0000000000000);
            n -= 1023;
            if n > 1023 {
                n = 1023;
            }
        }
    } else if n < -1022 {
        let small = f64::from_bits(0x0010000000000000) * f64::from_bits(0x4340000000000000);
        y *= small;
        n += 1022 - 53;
        if n < -1022 {
            y *= small;
            n += 1022 - 53;
            if n < -1022 {
                n = -1022;
            }
        }
    }
    y * f64::from_bits(((0x3FF + n) as u64) << 52)
}

fn trim_zeros(number: &str) -> &str {
    if !number.contains('.') {
        return number;
    }
    let number = number.trim_end_matches('0');
    number.strip_suffix('.').unwrap_or(number)
}

const fn build_character_classes() -> [u8; 0x80] {
    const SPACE: u8 = 0x40;
    const OPERATOR: u8 = 0x80;
    const NAME: u8 = 0x20;
    const DIGIT: u8 = 0x38;
    const UPPER_HEX: u8 = 0x33;
    const UPPER: u8 = 0x23;
    const LOWER_HEX: u8 = 0x35;
    const LOWER: u8 = 0x25;
    let mut classes = [0u8; 0x80];
    classes[0x09] = SPACE;
    classes[0x0A] = SPACE;
    classes[0x0D] = SPACE;
    classes[0x20] = SPACE;
    let operators = b"!&*+-/<=>^|~";
    let mut index = 0;
    while index < operators.len() {
        classes[operators[index] as usize] = OPERATOR;
        index += 1;
    }
    classes[b'#' as usize] = NAME;
    classes[b'_' as usize] = NAME;
    let mut character = b'0';
    while character <= b'9' {
        classes[character as usize] = DIGIT;
        character += 1;
    }
    let mut character = b'A';
    while character <= b'Z' {
        classes[character as usize] = if character <= b'F' { UPPER_HEX } else { UPPER };
        classes[character as usize + 32] = if character <= b'F' { LOWER_HEX } else { LOWER };
        character += 1;
    }
    classes
}
