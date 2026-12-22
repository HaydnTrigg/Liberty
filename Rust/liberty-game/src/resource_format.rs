#[derive(Clone, Debug, PartialEq)]
pub enum FormatArgument {
    Null,
    I8(i8),
    U8(u8),
    I16(i16),
    U16(u16),
    I32(i32),
    U32(u32),
    I64(i64),
    U64(u64),
    Isize(isize),
    Usize(usize),
    Char(u16),
    Bool(bool),
    Enum(i64),
    F32(f32),
    F64(f64),
    Text(String),
    Chars(Vec<u16>),
    Object(String),
}

impl FormatArgument {
    fn type_name(&self) -> &'static str {
        match self {
            FormatArgument::Null => "null",
            FormatArgument::I8(_) => "SByte",
            FormatArgument::U8(_) => "Byte",
            FormatArgument::I16(_) => "Int16",
            FormatArgument::U16(_) => "UInt16",
            FormatArgument::I32(_) => "Int32",
            FormatArgument::U32(_) => "UInt32",
            FormatArgument::I64(_) => "Int64",
            FormatArgument::U64(_) => "UInt64",
            FormatArgument::Isize(_) => "IntPtr",
            FormatArgument::Usize(_) => "UIntPtr",
            FormatArgument::Char(_) => "Char",
            FormatArgument::Bool(_) => "Boolean",
            FormatArgument::Enum(_) => "Enum",
            FormatArgument::F32(_) => "Single",
            FormatArgument::F64(_) => "Double",
            FormatArgument::Text(_) => "String",
            FormatArgument::Chars(_) => "Char[]",
            FormatArgument::Object(_) => "Object",
        }
    }
}

macro_rules! format_argument_from {
    ($($source:ty => $variant:ident),* $(,)?) => {
        $(impl From<$source> for FormatArgument {
            fn from(value: $source) -> FormatArgument {
                FormatArgument::$variant(value)
            }
        })*
    };
}

format_argument_from!(i8 => I8, u8 => U8, i16 => I16, u16 => U16, i32 => I32, u32 => U32, i64 => I64, u64 => U64, isize => Isize, usize => Usize, bool => Bool, f32 => F32, f64 => F64, String => Text);

impl From<&str> for FormatArgument {
    fn from(value: &str) -> FormatArgument {
        FormatArgument::Text(value.to_string())
    }
}

impl From<&String> for FormatArgument {
    fn from(value: &String) -> FormatArgument {
        FormatArgument::Text(value.clone())
    }
}

impl From<Option<&str>> for FormatArgument {
    fn from(value: Option<&str>) -> FormatArgument {
        value.map_or(FormatArgument::Null, |text| {
            FormatArgument::Text(text.to_string())
        })
    }
}

pub struct ResourceFormat;

impl ResourceFormat {
    const FUNCTION_TEXT_KIND: i32 = 0;
    const NARROW_TEXT_KIND: i32 = 1;
    const WIDE_TEXT_KIND: i32 = 2;

    pub fn format(format: &str, arguments: &[FormatArgument]) -> String {
        ResourceFormat::format_str_objects_bool(format, arguments, false)
    }

    pub fn format_wide(format: &str, arguments: &[FormatArgument]) -> String {
        ResourceFormat::format_str_objects_bool(format, arguments, true)
    }

    fn format_str_objects_bool(format: &str, arguments: &[FormatArgument], wide: bool) -> String {
        let format_text = format;
        let format: Vec<u16> = format.encode_utf16().collect();
        let mut output: Vec<u16> = Vec::with_capacity(format.len() + 16);
        let mut argument_index = 0i32;
        let mut index = 0usize;
        while index < format.len() {
            let character = format[index];
            if character != b'%' as u16 {
                output.push(character);
                index += 1;
                continue;
            }
            let mut specification = ResourceFormatConversionSpecification {
                precision: -1,
                ..Default::default()
            };
            index += 1;
            while index < format.len() {
                match format[index] {
                    0x2D => specification.left_justify = true,
                    0x2B => specification.force_sign = true,
                    0x20 => specification.space_for_positive = true,
                    0x23 => specification.alternate_form = true,
                    0x30 => specification.zero_pad = true,
                    _ => break,
                }
                index += 1;
            }
            if ResourceFormat::character_at(&format, index) == b'*' as u16 {
                specification.width = ResourceFormat::integer(
                    ResourceFormat::argument(arguments, &mut argument_index),
                    32,
                    true,
                ) as i32;
                if specification.width < 0 {
                    specification.left_justify = true;
                    specification.width = specification.width.wrapping_neg();
                }
                index += 1;
            } else {
                while is_ascii_digit(ResourceFormat::character_at(&format, index)) {
                    specification.width = specification
                        .width
                        .wrapping_mul(10)
                        .wrapping_add((format[index] - b'0' as u16) as i32);
                    index += 1;
                }
            }
            if ResourceFormat::character_at(&format, index) == b'.' as u16 {
                index += 1;
                specification.precision = 0;
                if ResourceFormat::character_at(&format, index) == b'*' as u16 {
                    specification.precision = ResourceFormat::integer(
                        ResourceFormat::argument(arguments, &mut argument_index),
                        32,
                        true,
                    ) as i32;
                    if specification.precision < 0 {
                        specification.precision = -1;
                    }
                    index += 1;
                } else {
                    while is_ascii_digit(ResourceFormat::character_at(&format, index)) {
                        specification.precision = specification
                            .precision
                            .wrapping_mul(10)
                            .wrapping_add((format[index] - b'0' as u16) as i32);
                        index += 1;
                    }
                }
            }

            let pointer_bits = (std::mem::size_of::<isize>() * 8) as i32;
            let mut integer_bits = 32;
            let mut text_kind = ResourceFormat::FUNCTION_TEXT_KIND;
            match ResourceFormat::character_at(&format, index) {
                0x68 => {
                    index += 1;
                    if ResourceFormat::character_at(&format, index) == b'h' as u16 {
                        index += 1;
                        integer_bits = 8;
                    } else {
                        integer_bits = 16;
                    }
                    text_kind = ResourceFormat::NARROW_TEXT_KIND;
                }
                0x6C => {
                    index += 1;
                    if ResourceFormat::character_at(&format, index) == b'l' as u16 {
                        index += 1;
                        integer_bits = 64;
                    }
                    text_kind = ResourceFormat::WIDE_TEXT_KIND;
                }
                0x77 => {
                    index += 1;
                    text_kind = ResourceFormat::WIDE_TEXT_KIND;
                }
                0x4C => index += 1,
                0x6A => {
                    index += 1;
                    integer_bits = 64;
                }
                0x7A | 0x74 => {
                    index += 1;
                    integer_bits = pointer_bits;
                }
                0x49 => {
                    index += 1;
                    if ResourceFormat::character_at(&format, index) == b'6' as u16
                        && ResourceFormat::character_at(&format, index + 1) == b'4' as u16
                    {
                        index += 2;
                        integer_bits = 64;
                    } else if ResourceFormat::character_at(&format, index) == b'3' as u16
                        && ResourceFormat::character_at(&format, index + 1) == b'2' as u16
                    {
                        index += 2;
                    } else {
                        integer_bits = pointer_bits;
                    }
                }
                _ => {}
            }

            let conversion = ResourceFormat::character_at(&format, index);
            let mut body: Vec<u16>;
            let mut prefix: &str = "";
            let mut numeric = true;
            let mut finite = true;
            match conversion {
                0x25 => {
                    output.push(b'%' as u16);
                    index += 1;
                    continue;
                }
                0x64 | 0x69 => {
                    let value = ResourceFormat::integer(
                        ResourceFormat::argument(arguments, &mut argument_index),
                        integer_bits,
                        true,
                    );
                    body = units(&ResourceFormat::digits(
                        value.unsigned_abs(),
                        10,
                        false,
                        specification.precision,
                    ));
                    prefix = if value < 0 {
                        "-"
                    } else if specification.force_sign {
                        "+"
                    } else if specification.space_for_positive {
                        " "
                    } else {
                        ""
                    };
                }
                0x75 | 0x6F | 0x78 | 0x58 => {
                    let value = ResourceFormat::integer(
                        ResourceFormat::argument(arguments, &mut argument_index),
                        integer_bits,
                        false,
                    ) as u64;
                    let radix = if conversion == b'u' as u16 {
                        10
                    } else if conversion == b'o' as u16 {
                        8
                    } else {
                        16
                    };
                    let mut digits = ResourceFormat::digits(
                        value,
                        radix,
                        conversion == b'X' as u16,
                        specification.precision,
                    );
                    if specification.alternate_form && value != 0 && radix == 16 {
                        prefix = if conversion == b'X' as u16 {
                            "0X"
                        } else {
                            "0x"
                        };
                    } else if specification.alternate_form && radix == 8 && !digits.starts_with('0')
                    {
                        digits = format!("0{digits}");
                    }
                    body = units(&digits);
                }
                0x70 => {
                    let argument = ResourceFormat::argument(arguments, &mut argument_index);
                    let value = if matches!(argument, FormatArgument::Null) {
                        0
                    } else if ResourceFormat::is_integer(argument) {
                        ResourceFormat::integer(argument, 64, false) as u64
                    } else {
                        0
                    };
                    body = units(&ResourceFormat::digits(
                        value,
                        16,
                        true,
                        (std::mem::size_of::<isize>() * 2) as i32,
                    ));
                    specification.precision = -1;
                }
                0x63 | 0x43 => {
                    let argument = ResourceFormat::argument(arguments, &mut argument_index);
                    let value = match argument {
                        FormatArgument::Char(character) => *character as i64,
                        _ => ResourceFormat::integer(argument, 32, true),
                    };
                    let wide_character = text_kind == ResourceFormat::WIDE_TEXT_KIND
                        || (text_kind == ResourceFormat::FUNCTION_TEXT_KIND
                            && (conversion == b'C' as u16) != wide);
                    body = vec![if wide_character {
                        value as u16
                    } else {
                        value as u8 as u16
                    }];
                    numeric = false;
                    specification.precision = -1;
                }
                0x73 | 0x53 => {
                    let argument = ResourceFormat::argument(arguments, &mut argument_index);
                    let mut text: Vec<u16> = match argument {
                        FormatArgument::Null => units("(null)"),
                        FormatArgument::Text(text) => units(text),
                        FormatArgument::Chars(characters) => characters
                            .iter()
                            .copied()
                            .take_while(|&unit| unit != 0)
                            .collect(),
                        other => units(&argument_text(other)),
                    };
                    if specification.precision >= 0 && text.len() > specification.precision as usize
                    {
                        text.truncate(specification.precision as usize);
                    }
                    body = text;
                    numeric = false;
                    specification.precision = -1;
                }
                0x65 | 0x45 | 0x66 | 0x46 | 0x67 | 0x47 => {
                    let value = ResourceFormat::real(ResourceFormat::argument(
                        arguments,
                        &mut argument_index,
                    ));
                    let (text, negative) =
                        ResourceFormat::format_real(value, conversion, specification);
                    body = units(&text);
                    prefix = if negative {
                        "-"
                    } else if specification.force_sign {
                        "+"
                    } else if specification.space_for_positive {
                        " "
                    } else {
                        ""
                    };
                    finite = value.is_finite();
                    if !finite
                        && specification.alternate_form
                        && specification.precision == 0
                        && conversion != b'g' as u16
                        && conversion != b'G' as u16
                    {
                        let mut changed = Vec::new();
                        if negative {
                            changed.push(b'.' as u16);
                            changed.extend_from_slice(&body);
                        } else {
                            changed.push(body[0]);
                            changed.push(b'.' as u16);
                            changed.extend_from_slice(&body[1..]);
                        }
                        body = changed;
                    }
                    specification.precision = -1;
                }
                _ => panic!(
                    "printf conversion '%{}' is not supported (\"{}\")",
                    String::from_utf16_lossy(&[conversion]).trim_end_matches('\0'),
                    format_text
                ),
            }

            let pad_with_zeros = specification.zero_pad
                && !specification.left_justify
                && !(numeric && specification.precision >= 0)
                && finite;
            let padding = specification.width - prefix.len() as i32 - body.len() as i32;
            if padding > 0 && !specification.left_justify && !pad_with_zeros {
                output.extend(std::iter::repeat_n(b' ' as u16, padding as usize));
            }
            output.extend(prefix.encode_utf16());
            if padding > 0 && pad_with_zeros {
                output.extend(std::iter::repeat_n(b'0' as u16, padding as usize));
            }
            output.extend_from_slice(&body);
            if padding > 0 && specification.left_justify {
                output.extend(std::iter::repeat_n(b' ' as u16, padding as usize));
            }
            index += 1;
        }
        String::from_utf16_lossy(&output)
    }

    fn character_at(text: &[u16], index: usize) -> u16 {
        if index < text.len() { text[index] } else { 0 }
    }

    fn argument<'a>(
        arguments: &'a [FormatArgument],
        argument_index: &mut i32,
    ) -> &'a FormatArgument {
        if *argument_index as usize >= arguments.len() {
            panic!("printf: fewer arguments than the format reads");
        }
        let argument = &arguments[*argument_index as usize];
        *argument_index += 1;
        argument
    }

    fn is_integer(argument: &FormatArgument) -> bool {
        matches!(
            argument,
            FormatArgument::I32(_)
                | FormatArgument::U32(_)
                | FormatArgument::I64(_)
                | FormatArgument::U64(_)
                | FormatArgument::I16(_)
                | FormatArgument::U16(_)
                | FormatArgument::U8(_)
                | FormatArgument::I8(_)
                | FormatArgument::Char(_)
                | FormatArgument::Bool(_)
                | FormatArgument::Isize(_)
                | FormatArgument::Usize(_)
                | FormatArgument::Enum(_)
        )
    }

    fn integer(argument: &FormatArgument, bits: i32, signed: bool) -> i64 {
        let raw: i64 = match argument {
            FormatArgument::Null => 0,
            FormatArgument::I32(value) => *value as i64,
            FormatArgument::U32(value) => *value as i64,
            FormatArgument::I64(value) => *value,
            FormatArgument::U64(value) => *value as i64,
            FormatArgument::I16(value) => *value as i64,
            FormatArgument::U16(value) => *value as i64,
            FormatArgument::U8(value) => *value as i64,
            FormatArgument::I8(value) => *value as i64,
            FormatArgument::Char(value) => *value as i64,
            FormatArgument::Bool(value) => *value as i64,
            FormatArgument::Isize(value) => *value as i64,
            FormatArgument::Usize(value) => *value as i64,
            FormatArgument::Enum(value) => *value,
            other => panic!("printf: an integer conversion of a {}", other.type_name()),
        };
        match bits {
            8 => {
                if signed {
                    raw as i8 as i64
                } else {
                    raw as u8 as i64
                }
            }
            16 => {
                if signed {
                    raw as i16 as i64
                } else {
                    raw as u16 as i64
                }
            }
            32 => {
                if signed {
                    raw as i32 as i64
                } else {
                    raw as u32 as i64
                }
            }
            _ => raw,
        }
    }

    fn real(argument: &FormatArgument) -> f64 {
        match argument {
            FormatArgument::F64(value) => *value,
            FormatArgument::F32(value) => *value as f64,
            FormatArgument::Null => panic!("printf: a floating point conversion of null"),
            other => panic!(
                "printf: a floating point conversion of a {}",
                other.type_name()
            ),
        }
    }

    fn digits(value: u64, radix: i32, upper: bool, precision: i32) -> String {
        let digits = match radix {
            10 => value.to_string(),
            16 => {
                if upper {
                    format!("{value:X}")
                } else {
                    format!("{value:x}")
                }
            }
            _ => format!("{value:o}"),
        };
        if precision == 0 && value == 0 {
            return String::new();
        }
        if precision > digits.len() as i32 {
            "0".repeat(precision as usize - digits.len()) + &digits
        } else {
            digits
        }
    }

    fn format_real(
        value: f64,
        conversion: u16,
        specification: ResourceFormatConversionSpecification,
    ) -> (String, bool) {
        let negative = value.is_sign_negative();
        let upper = (0x41..=0x5A).contains(&conversion);
        if value.is_nan() {
            let bits = value.to_bits() as i64;
            let quiet = (bits & 0x0008000000000000) != 0;
            let text = if negative && quiet && (bits & 0x0007FFFFFFFFFFFF) == 0 {
                "nan(ind)"
            } else if quiet {
                "nan"
            } else {
                "nan(snan)"
            };
            return (
                if upper {
                    text.to_ascii_uppercase()
                } else {
                    text.to_string()
                },
                negative,
            );
        }
        if value.is_infinite() {
            return ((if upper { "INF" } else { "inf" }).to_string(), negative);
        }
        let precision = if specification.precision < 0 {
            6
        } else {
            specification.precision
        };
        let (digits, point) = ResourceFormat::exact_digits(value.abs());
        let text = match conversion | 0x20 {
            0x66 => ResourceFormat::fixed(&digits, point, precision, specification.alternate_form),
            0x65 => ResourceFormat::scientific(
                &digits,
                point,
                precision,
                specification.alternate_form,
                upper,
            ),
            _ => {
                let significant = if precision == 0 { 1 } else { precision };
                let (rounded, rounded_point) = ResourceFormat::round(&digits, point, significant);
                let exponent = if rounded.is_empty() {
                    0
                } else {
                    rounded_point - 1
                };
                let text = if significant > exponent && exponent >= -4 {
                    ResourceFormat::fixed(
                        &digits,
                        point,
                        significant - 1 - exponent,
                        specification.alternate_form,
                    )
                } else {
                    ResourceFormat::scientific(
                        &digits,
                        point,
                        significant - 1,
                        specification.alternate_form,
                        upper,
                    )
                };
                if specification.alternate_form {
                    text
                } else {
                    ResourceFormat::trim_fraction(&text)
                }
            }
        };
        (text, negative)
    }

    fn fixed(digits: &str, point: i32, precision: i32, alternate: bool) -> String {
        let (rounded, rounded_point) = ResourceFormat::round(digits, point, point + precision);
        let rounded = rounded.as_bytes();
        let mut text = String::new();
        if rounded_point <= 0 {
            text.push('0');
        } else {
            for index in 0..rounded_point as usize {
                text.push(if index < rounded.len() {
                    rounded[index] as char
                } else {
                    '0'
                });
            }
        }
        if precision > 0 || alternate {
            text.push('.');
        }
        for index in 0..precision {
            let digit = rounded_point + index;
            text.push(if digit >= 0 && (digit as usize) < rounded.len() {
                rounded[digit as usize] as char
            } else {
                '0'
            });
        }
        text
    }

    fn scientific(
        digits: &str,
        point: i32,
        precision: i32,
        alternate: bool,
        upper: bool,
    ) -> String {
        let (rounded, rounded_point) = ResourceFormat::round(digits, point, precision + 1);
        let exponent = if rounded.is_empty() {
            0
        } else {
            rounded_point - 1
        };
        let rounded = rounded.as_bytes();
        let mut text = String::new();
        text.push(if !rounded.is_empty() {
            rounded[0] as char
        } else {
            '0'
        });
        if precision > 0 || alternate {
            text.push('.');
        }
        for index in 1..=precision.max(0) as usize {
            text.push(if index < rounded.len() {
                rounded[index] as char
            } else {
                '0'
            });
        }
        text.push(if upper { 'E' } else { 'e' });
        text.push(if exponent < 0 { '-' } else { '+' });
        text.push_str(&format!("{:02}", exponent.unsigned_abs()));
        text
    }

    fn trim_fraction(text: &str) -> String {
        let exponent = text.find(['e', 'E']);
        let (mantissa, suffix) = match exponent {
            Some(position) => (&text[..position], &text[position..]),
            None => (text, ""),
        };
        let mantissa = if mantissa.contains('.') {
            mantissa.trim_end_matches('0').trim_end_matches('.')
        } else {
            mantissa
        };
        format!("{mantissa}{suffix}")
    }

    fn exact_digits(value: f64) -> (String, i32) {
        if value == 0.0 {
            return (String::new(), 0);
        }
        let bits = value.to_bits() as i64;
        let mut exponent = ((bits >> 52) & 0x7FF) as i32;
        let mut mantissa = (bits as u64) & 0xFFFFFFFFFFFFF;
        if exponent == 0 {
            exponent = 1;
        } else {
            mantissa |= 1u64 << 52;
        }
        exponent -= 1075;
        let digits: String;

        let mut number = Decimal::new(mantissa);
        let point: i32 = if exponent >= 0 {
            for _ in 0..exponent {
                number.multiply(2);
            }
            digits = number.to_string();
            digits.len() as i32
        } else {
            for _ in 0..-exponent {
                number.multiply(5);
            }
            digits = number.to_string();
            digits.len() as i32 + exponent
        };
        (digits.trim_end_matches('0').to_string(), point)
    }

    fn round(digits: &str, point: i32, count: i32) -> (String, i32) {
        if count >= digits.len() as i32 {
            return (digits.to_string(), point);
        }
        if count < 0 {
            return (String::new(), point);
        }
        let bytes = digits.as_bytes();
        let count = count as usize;
        let first_dropped = bytes[count];
        let round_up = if first_dropped != b'5' {
            first_dropped > b'5'
        } else if count + 1 < bytes.len() {
            true
        } else {
            count > 0 && (bytes[count - 1] - b'0') % 2 == 1
        };
        let mut kept = bytes[..count].to_vec();
        if round_up {
            let mut index = count as i32 - 1;
            while index >= 0 && kept[index as usize] == b'9' {
                kept[index as usize] = b'0';
                index -= 1;
            }
            if index < 0 {
                let mut text = String::from("1");
                text.push_str(std::str::from_utf8(&kept).expect("digits are ASCII"));
                return (text.trim_end_matches('0').to_string(), point + 1);
            }
            kept[index as usize] += 1;
        }
        (
            std::str::from_utf8(&kept)
                .expect("digits are ASCII")
                .trim_end_matches('0')
                .to_string(),
            point,
        )
    }
}

fn is_ascii_digit(unit: u16) -> bool {
    (0x30..=0x39).contains(&unit)
}

fn units(text: &str) -> Vec<u16> {
    text.encode_utf16().collect()
}

fn argument_text(argument: &FormatArgument) -> String {
    match argument {
        FormatArgument::Null => String::new(),
        FormatArgument::I8(value) => value.to_string(),
        FormatArgument::U8(value) => value.to_string(),
        FormatArgument::I16(value) => value.to_string(),
        FormatArgument::U16(value) => value.to_string(),
        FormatArgument::I32(value) => value.to_string(),
        FormatArgument::U32(value) => value.to_string(),
        FormatArgument::I64(value) => value.to_string(),
        FormatArgument::U64(value) => value.to_string(),
        FormatArgument::Isize(value) => value.to_string(),
        FormatArgument::Usize(value) => value.to_string(),
        FormatArgument::Char(value) => String::from_utf16_lossy(&[*value]),
        FormatArgument::Bool(value) => (if *value { "True" } else { "False" }).to_string(),
        FormatArgument::Enum(value) => value.to_string(),
        FormatArgument::F32(value) => value.to_string(),
        FormatArgument::F64(value) => value.to_string(),
        FormatArgument::Text(text) | FormatArgument::Object(text) => text.clone(),
        FormatArgument::Chars(characters) => String::from_utf16_lossy(characters),
    }
}

struct Decimal {
    limbs: Vec<u32>,
}

impl Decimal {
    const BASE: u64 = 1_000_000_000;

    fn new(value: u64) -> Decimal {
        let mut limbs = Vec::new();
        let mut rest = value;
        while rest > 0 {
            limbs.push((rest % Decimal::BASE) as u32);
            rest /= Decimal::BASE;
        }
        Decimal { limbs }
    }

    fn multiply(&mut self, factor: u64) {
        let mut carry = 0u64;
        for limb in &mut self.limbs {
            let product = *limb as u64 * factor + carry;
            *limb = (product % Decimal::BASE) as u32;
            carry = product / Decimal::BASE;
        }
        while carry > 0 {
            self.limbs.push((carry % Decimal::BASE) as u32);
            carry /= Decimal::BASE;
        }
    }
}

impl std::fmt::Display for Decimal {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self.limbs.split_last() {
            None => formatter.write_str("0"),
            Some((last, rest)) => {
                write!(formatter, "{last}")?;
                for limb in rest.iter().rev() {
                    write!(formatter, "{limb:09}")?;
                }
                Ok(())
            }
        }
    }
}

#[derive(Clone, Copy, Default)]
pub struct ResourceFormatConversionSpecification {
    pub left_justify: bool,
    pub force_sign: bool,
    pub space_for_positive: bool,
    pub alternate_form: bool,
    pub zero_pad: bool,
    pub width: i32,
    pub precision: i32,
}
