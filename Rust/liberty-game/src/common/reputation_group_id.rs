use crate::common::Crc16;
use crate::common::IGameId;
use std::cmp::Ordering;
use std::fmt;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash, Debug)]
pub struct ReputationGroupId {
    pub value: u32,
}

impl ReputationGroupId {
    pub fn new(value: u32) -> Self {
        Self { value }
    }

    pub fn none() -> ReputationGroupId {
        Self::new(u32::MAX)
    }

    pub fn nomads() -> ReputationGroupId {
        Self::new(25320)
    }

    pub fn from_nickname(name: &str) -> ReputationGroupId {
        Self::new(Crc16::make_id(name) as u32)
    }

    pub fn compare_to(&self, other: ReputationGroupId) -> i32 {
        match self.value.cmp(&other.value) {
            Ordering::Less => -1,
            Ordering::Equal => 0,
            Ordering::Greater => 1,
        }
    }
}

impl IGameId<ReputationGroupId> for ReputationGroupId {
    fn value(&self) -> u32 {
        self.value
    }

    fn create(value: u32) -> ReputationGroupId {
        Self::new(value)
    }
}

impl fmt::Display for ReputationGroupId {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}", self.value)
    }
}

impl PartialOrd for ReputationGroupId {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for ReputationGroupId {
    fn cmp(&self, other: &Self) -> Ordering {
        self.compare_to(*other).cmp(&0)
    }
}
