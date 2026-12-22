use crate::common::AccessoryDescription;
use crate::common::Bodypart;
use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::CostumePart;
use crate::common::Gender;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CostumeDescription {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub gender: Cell<Gender>,
    pub parts: RefCell<Vec<Option<Rc<Bodypart>>>>,
    pub accessories: RefCell<Vec<Option<Rc<AccessoryDescription>>>>,
    pub accessory_count: Cell<i32>,
}

impl CostumeDescription {
    pub const PART_COUNT: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0),
            gender: Cell::new(Gender::None),
            parts: RefCell::new(vec![None; CostumeDescription::PART_COUNT as usize]),
            accessories: RefCell::new(vec![None; Costume::MAX_ACCESSORIES as usize]),
            accessory_count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn body(&self) -> Option<Rc<Bodypart>> {
        self.parts.borrow()[CostumePart::Body as usize].clone()
    }
    pub fn set_body(&self, value: Option<Rc<Bodypart>>) {
        self.parts.borrow_mut()[CostumePart::Body as usize] = value;
    }
    pub fn head(&self) -> Option<Rc<Bodypart>> {
        self.parts.borrow()[CostumePart::Head as usize].clone()
    }
    pub fn set_head(&self, value: Option<Rc<Bodypart>>) {
        self.parts.borrow_mut()[CostumePart::Head as usize] = value;
    }
    pub fn left_hand(&self) -> Option<Rc<Bodypart>> {
        self.parts.borrow()[CostumePart::LeftHand as usize].clone()
    }
    pub fn set_left_hand(&self, value: Option<Rc<Bodypart>>) {
        self.parts.borrow_mut()[CostumePart::LeftHand as usize] = value;
    }
    pub fn right_hand(&self) -> Option<Rc<Bodypart>> {
        self.parts.borrow()[CostumePart::RightHand as usize].clone()
    }
    pub fn set_right_hand(&self, value: Option<Rc<Bodypart>>) {
        self.parts.borrow_mut()[CostumePart::RightHand as usize] = value;
    }
    pub fn accessory(&self, index: i32) -> Rc<AccessoryDescription> {
        self.accessories.borrow()[index as usize]
            .clone()
            .unwrap_or_else(|| panic!("The costume has no accessory at the index."))
    }
    pub fn set_part(&self, r#type: CostumePart, part: &Rc<Bodypart>) {
        self.parts.borrow_mut()[r#type as usize] = Some(part.clone());
        let mut gender = self.gender.get();
        CostumeDescriptions::adjust_gender(&mut gender, part.gender.get());
        self.gender.set(gender);
    }
}
