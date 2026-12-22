use crate::common::IGameId;
use std::cmp::Ordering;
use std::fmt;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ClientId {
    pub value: u32,
}

impl ClientId {
    pub fn new(value: u32) -> Self {
        Self { value }
    }

    pub fn none() -> ClientId {
        Self::new(0)
    }

    pub fn all() -> ClientId {
        Self::new(0)
    }

    pub fn single_player() -> ClientId {
        Self::new(1)
    }

    pub fn local() -> ClientId {
        Self::new(u32::MAX)
    }

    pub fn from_slot(slot: u32) -> ClientId {
        Self::new(slot.wrapping_add(1))
    }

    pub fn slot(&self) -> u32 {
        self.value.wrapping_sub(1)
    }

    pub fn compare_to(&self, other: ClientId) -> i32 {
        match self.value.cmp(&other.value) {
            Ordering::Less => -1,
            Ordering::Equal => 0,
            Ordering::Greater => 1,
        }
    }
}

impl IGameId<ClientId> for ClientId {
    fn value(&self) -> u32 {
        self.value
    }

    fn create(value: u32) -> ClientId {
        Self::new(value)
    }
}

impl fmt::Display for ClientId {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}", self.value)
    }
}

impl PartialOrd for ClientId {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for ClientId {
    fn cmp(&self, other: &Self) -> Ordering {
        self.compare_to(*other).cmp(&0)
    }
}
