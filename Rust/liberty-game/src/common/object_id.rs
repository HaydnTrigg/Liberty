use crate::common::IGameId;
use crate::common::NicknameId;
use std::cmp::Ordering;
use std::fmt;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash, Debug)]
pub struct ObjectId {
    pub value: u32,
}

impl ObjectId {
    pub fn new(value: u32) -> Self {
        Self { value }
    }

    pub fn none() -> ObjectId {
        Self::new(0)
    }

    pub fn from_nickname(name: Option<&str>) -> ObjectId {
        Self::new(NicknameId::create(name))
    }

    pub fn is_valid(&self) -> bool {
        !NicknameId::is_null(self.value)
    }

    pub fn is_static(&self) -> bool {
        (self.value & NicknameId::STATIC_BIT) != 0
    }

    pub fn compare_to(&self, other: ObjectId) -> i32 {
        match self.value.cmp(&other.value) {
            Ordering::Less => -1,
            Ordering::Equal => 0,
            Ordering::Greater => 1,
        }
    }
}

impl IGameId<ObjectId> for ObjectId {
    fn value(&self) -> u32 {
        self.value
    }

    fn create(value: u32) -> ObjectId {
        Self::new(value)
    }
}

impl fmt::Display for ObjectId {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}", self.value)
    }
}

impl PartialOrd for ObjectId {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for ObjectId {
    fn cmp(&self, other: &Self) -> Ordering {
        self.compare_to(*other).cmp(&0)
    }
}
