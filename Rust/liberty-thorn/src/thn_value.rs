use std::hash::{Hash, Hasher};
use std::rc::Rc;

use crate::{ThnKind, ThnTable};

#[derive(Clone)]
enum ThnReference {
    String(Rc<str>),
    Table(Rc<ThnTable>),
}

#[derive(Clone, Default)]
pub struct ThnValue {
    reference: Option<ThnReference>,
    number: f64,
    kind: ThnKind,
}

impl ThnValue {
    fn create(number: f64, reference: Option<ThnReference>, kind: ThnKind) -> ThnValue {
        ThnValue {
            reference,
            number,
            kind,
        }
    }

    pub fn kind(&self) -> ThnKind {
        self.kind
    }

    pub fn number(&self) -> f64 {
        self.number
    }

    pub fn string(&self) -> Option<&str> {
        match &self.reference {
            Some(ThnReference::String(text)) => Some(text),
            _ => None,
        }
    }

    pub fn table(&self) -> Option<&Rc<ThnTable>> {
        match &self.reference {
            Some(ThnReference::Table(table)) => Some(table),
            _ => None,
        }
    }

    pub fn is_nil(&self) -> bool {
        self.kind == ThnKind::Nil
    }
}

impl From<f64> for ThnValue {
    fn from(number: f64) -> ThnValue {
        ThnValue::create(number, None, ThnKind::Number)
    }
}

impl From<&str> for ThnValue {
    fn from(text: &str) -> ThnValue {
        ThnValue::create(
            0.0,
            Some(ThnReference::String(Rc::from(text))),
            ThnKind::String,
        )
    }
}

impl From<String> for ThnValue {
    fn from(text: String) -> ThnValue {
        ThnValue::create(
            0.0,
            Some(ThnReference::String(Rc::from(text))),
            ThnKind::String,
        )
    }
}

impl From<Rc<ThnTable>> for ThnValue {
    fn from(table: Rc<ThnTable>) -> ThnValue {
        ThnValue::create(0.0, Some(ThnReference::Table(table)), ThnKind::Table)
    }
}

impl PartialEq for ThnValue {
    fn eq(&self, other: &ThnValue) -> bool {
        let references = match (&self.reference, &other.reference) {
            (None, None) => true,
            (Some(ThnReference::String(left)), Some(ThnReference::String(right))) => left == right,
            (Some(ThnReference::Table(left)), Some(ThnReference::Table(right))) => {
                Rc::ptr_eq(left, right)
            }
            _ => false,
        };
        references
            && (self.number == other.number || (self.number.is_nan() && other.number.is_nan()))
            && self.kind == other.kind
    }
}

impl Eq for ThnValue {}

impl Hash for ThnValue {
    fn hash<H: Hasher>(&self, state: &mut H) {
        match &self.reference {
            None => 0u8.hash(state),
            Some(ThnReference::String(text)) => {
                1u8.hash(state);
                text.hash(state);
            }
            Some(ThnReference::Table(table)) => {
                2u8.hash(state);
                (Rc::as_ptr(table) as usize).hash(state);
            }
        }
        let bits = if self.number == 0.0 {
            0
        } else if self.number.is_nan() {
            f64::NAN.to_bits()
        } else {
            self.number.to_bits()
        };
        bits.hash(state);
        self.kind.hash(state);
    }
}
