use super::Numbers;
use crate::text::AsciiCase;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
#[repr(u8)]
pub(crate) enum IniValueKind {
    Byte,
    Int,
    Float,
    String,
    Field,
    None,
}

#[derive(Clone, Debug)]
pub(crate) struct IniValue {
    kind: IniValueKind,
    bits: i32,
    text: String,
}

pub(crate) static EMPTY_FIELD: IniValue = IniValue {
    kind: IniValueKind::Field,
    bits: 0,
    text: String::new(),
};

pub(crate) static NONE: IniValue = IniValue {
    kind: IniValueKind::None,
    bits: 0,
    text: String::new(),
};

impl Default for IniValue {
    fn default() -> Self {
        IniValue {
            kind: IniValueKind::Byte,
            bits: 0,
            text: String::new(),
        }
    }
}

impl IniValue {
    pub(crate) fn new(kind: IniValueKind, bits: i32, text: String) -> Self {
        IniValue { kind, bits, text }
    }

    pub(crate) fn kind(&self) -> IniValueKind {
        self.kind
    }

    pub(crate) fn text(&self) -> &str {
        &self.text
    }

    fn single(&self) -> f32 {
        f32::from_bits(self.bits as u32)
    }

    pub(crate) fn bool(&self) -> bool {
        match self.kind {
            IniValueKind::Byte | IniValueKind::Int => self.bits != 0,
            IniValueKind::Float => self.single() as f64 != 0.0,
            IniValueKind::String => {
                AsciiCase::equals_ignore_case(&self.text, "true")
                    || !AsciiCase::equals_ignore_case(&self.text, "false")
                        && Numbers::parse_int(&self.text) != 0
            }
            _ => false,
        }
    }

    pub(crate) fn int(&self) -> i32 {
        match self.kind {
            IniValueKind::Byte | IniValueKind::Int => self.bits,
            IniValueKind::Float => Numbers::truncate_to_int(self.single() as f64),
            IniValueKind::String | IniValueKind::Field => Numbers::parse_int(&self.text),
            _ => 0,
        }
    }

    pub(crate) fn float(&self) -> f32 {
        match self.kind {
            IniValueKind::Byte | IniValueKind::Int => self.bits as f32,
            IniValueKind::Float => self.single(),
            IniValueKind::String => Numbers::parse_double(&self.text) as f32,
            IniValueKind::Field => Numbers::parse_number(&self.text) as f32,
            _ => 0.0,
        }
    }

    pub(crate) fn string(&self) -> String {
        match self.kind {
            IniValueKind::Byte | IniValueKind::Int => self.bits.to_string(),
            IniValueKind::Float => Numbers::format_g(self.single() as f64),
            _ => self.text.clone(),
        }
    }
}
