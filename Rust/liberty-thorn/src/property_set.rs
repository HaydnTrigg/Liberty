use std::fmt;
use std::marker::PhantomData;

pub trait PropertyIndex: Copy {
    fn value(self) -> i32;
}

pub struct PropertySet<TProperty: PropertyIndex> {
    bits: u32,
    marker: PhantomData<TProperty>,
}

impl<TProperty: PropertyIndex> PropertySet<TProperty> {
    pub const fn new() -> PropertySet<TProperty> {
        PropertySet {
            bits: 0,
            marker: PhantomData,
        }
    }

    pub const fn all() -> PropertySet<TProperty> {
        PropertySet {
            bits: u32::MAX,
            marker: PhantomData,
        }
    }

    pub fn is_empty(&self) -> bool {
        self.bits == 0
    }

    pub fn contains(&self, property: TProperty) -> bool {
        (self.bits & Self::bit_of(property)) != 0
    }

    pub fn add(&mut self, property: TProperty) {
        self.bits |= Self::bit_of(property);
    }

    pub fn remove(&mut self, property: TProperty) {
        self.bits &= !Self::bit_of(property);
    }

    fn bit_of(property: TProperty) -> u32 {
        1u32.wrapping_shl(property.value() as u32)
    }
}

impl<TProperty: PropertyIndex> Clone for PropertySet<TProperty> {
    fn clone(&self) -> PropertySet<TProperty> {
        *self
    }
}

impl<TProperty: PropertyIndex> Copy for PropertySet<TProperty> {}

impl<TProperty: PropertyIndex> Default for PropertySet<TProperty> {
    fn default() -> PropertySet<TProperty> {
        PropertySet::new()
    }
}

impl<TProperty: PropertyIndex> PartialEq for PropertySet<TProperty> {
    fn eq(&self, other: &PropertySet<TProperty>) -> bool {
        self.bits == other.bits
    }
}

impl<TProperty: PropertyIndex> Eq for PropertySet<TProperty> {}

impl<TProperty: PropertyIndex> fmt::Display for PropertySet<TProperty> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{:08X}", self.bits)
    }
}

impl<TProperty: PropertyIndex> fmt::Debug for PropertySet<TProperty> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        fmt::Display::fmt(self, formatter)
    }
}
