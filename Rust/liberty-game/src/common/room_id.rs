use crate::common::IGameId;
use crate::common::NicknameId;
use std::cmp::Ordering;
use std::fmt;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct RoomId {
    pub value: u32,
}

impl RoomId {
    pub fn new(value: u32) -> Self {
        Self { value }
    }

    pub fn none() -> RoomId {
        Self::new(0)
    }

    pub fn is_valid(&self) -> bool {
        !NicknameId::is_null(self.value)
    }

    pub fn compare_to(&self, other: RoomId) -> i32 {
        match self.value.cmp(&other.value) {
            Ordering::Less => -1,
            Ordering::Equal => 0,
            Ordering::Greater => 1,
        }
    }
}

impl IGameId<RoomId> for RoomId {
    fn value(&self) -> u32 {
        self.value
    }

    fn create(value: u32) -> RoomId {
        Self::new(value)
    }
}

impl fmt::Display for RoomId {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}", self.value)
    }
}

impl PartialOrd for RoomId {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for RoomId {
    fn cmp(&self, other: &Self) -> Ordering {
        self.compare_to(*other).cmp(&0)
    }
}
