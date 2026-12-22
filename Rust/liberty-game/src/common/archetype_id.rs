use crate::common::IGameId;
use crate::common::NicknameId;
use std::cmp::Ordering;
use std::fmt;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ArchetypeId {
    pub value: u32,
}

impl ArchetypeId {
    pub fn new(value: u32) -> Self {
        Self { value }
    }

    pub fn none() -> ArchetypeId {
        Self::new(0)
    }

    pub fn from_nickname(name: Option<&str>) -> ArchetypeId {
        Self::new(NicknameId::create(name))
    }

    pub fn is_valid(&self) -> bool {
        !NicknameId::is_null(self.value)
    }

    pub fn compare_to(&self, other: ArchetypeId) -> i32 {
        match self.value.cmp(&other.value) {
            Ordering::Less => -1,
            Ordering::Equal => 0,
            Ordering::Greater => 1,
        }
    }
}

impl IGameId<ArchetypeId> for ArchetypeId {
    fn value(&self) -> u32 {
        self.value
    }

    fn create(value: u32) -> ArchetypeId {
        Self::new(value)
    }
}

impl fmt::Display for ArchetypeId {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}", self.value)
    }
}

impl PartialOrd for ArchetypeId {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for ArchetypeId {
    fn cmp(&self, other: &Self) -> Ordering {
        self.compare_to(*other).cmp(&0)
    }
}
