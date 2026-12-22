use crate::common::CostumePart;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Default)]
pub struct Costume {
    pub head: u32,
    pub body: u32,
    pub left_hand: u32,
    pub right_hand: u32,
    accessory_ids: Option<Vec<u32>>,
}

impl Costume {
    pub const MAX_ACCESSORIES: i32 = 8;
    pub fn new() -> Self {
        Self {
            head: 0,
            body: 0,
            left_hand: 0,
            right_hand: 0,
            accessory_ids: None,
        }
    }
    pub fn part(&mut self, part: CostumePart) -> u32 {
        match part {
            CostumePart::Body => self.body,
            CostumePart::Head => self.head,
            CostumePart::LeftHand => self.left_hand,
            CostumePart::RightHand => self.right_hand,
        }
    }
    pub fn add_accessory(&mut self, id: u32) {
        if self.accessory_count() >= Costume::MAX_ACCESSORIES {
            panic!("Index was outside the bounds of the array.");
        }
        let mut added = self.accessories();
        added.push(id);
        self.accessory_ids = Some(added);
    }
    pub fn set_accessories(&mut self, ids: &[u32]) {
        if ids.len() > Costume::MAX_ACCESSORIES as usize {
            panic!("Index was outside the bounds of the array.");
        }
        self.accessory_ids = if ids.is_empty() {
            None
        } else {
            Some(ids.to_vec())
        };
    }
    pub fn accessories(&self) -> Vec<u32> {
        self.accessory_ids.clone().unwrap_or_default()
    }
    pub fn accessory_count(&self) -> i32 {
        self.accessory_ids
            .as_ref()
            .map_or(0, |ids| ids.len() as i32)
    }
    pub fn is_equal(first: &Costume, second: &Costume) -> bool {
        if first.accessory_count() != second.accessory_count() {
            return false;
        }
        let mut equal = first.head == second.head
            && first.body == second.body
            && first.left_hand == second.left_hand
            && first.right_hand == second.right_hand;
        let (left, right) = (first.accessories(), second.accessories());
        for accessory_index in 0..first.accessory_count() as usize {
            if left[accessory_index] != right[accessory_index] {
                equal = false;
            }
        }
        equal
    }
}

impl PartialEq for Costume {
    fn eq(&self, other: &Self) -> bool {
        if self.head != other.head
            || self.body != other.body
            || self.left_hand != other.left_hand
            || self.right_hand != other.right_hand
            || self.accessory_count() != other.accessory_count()
        {
            return false;
        }
        self.accessories() == other.accessories()
    }
}

impl Eq for Costume {}

impl Hash for Costume {
    fn hash<H: Hasher>(&self, state: &mut H) {
        self.head.hash(state);
        self.body.hash(state);
        self.left_hand.hash(state);
        self.right_hand.hash(state);
        self.accessory_count().hash(state);
    }
}
