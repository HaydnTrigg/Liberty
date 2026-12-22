use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SubObjectIds;

impl SubObjectIds {
    pub const FIRST_GROUP_ID: u16 = 3;
    pub const FIRST_EQUIPMENT_ID: u16 = 33;
    pub const FIRST_SHIELD_ID: u16 = 65520;
    pub const END_EQUIPMENT_ID: u16 = 65535;
    pub const NONE: u16 = 0;
    pub const ROOT: u16 = 1;
    pub const POWER: u16 = 2;
    pub fn is_collision_group_id(id: u16) -> bool {
        (Self::FIRST_GROUP_ID..Self::FIRST_EQUIPMENT_ID).contains(&id)
    }
    pub fn is_equipment_id(id: u16) -> bool {
        (Self::FIRST_EQUIPMENT_ID..Self::END_EQUIPMENT_ID).contains(&id)
    }
    pub fn is_shield_id(id: u16) -> bool {
        (Self::FIRST_SHIELD_ID..Self::END_EQUIPMENT_ID).contains(&id)
    }
}

#[derive(Clone, Copy, Default)]
pub struct SubObjectIdsCollisionGroupIdMaker {
    last_id: u16,
}

impl SubObjectIdsCollisionGroupIdMaker {
    pub fn new() -> Self {
        Self {
            last_id: SubObjectIds::FIRST_GROUP_ID,
        }
    }
    pub fn create_group_id(&mut self) -> u16 {
        self.last_id = self.last_id.wrapping_add(1);
        self.last_id
    }
    pub fn reset(&mut self) {
        self.last_id = SubObjectIds::FIRST_GROUP_ID;
    }
}

#[derive(Default)]
pub struct SubObjectIdsEquipmentIdMaker {
    pub this: Weak<Self>,
    last_id: Cell<u16>,
}

impl SubObjectIdsEquipmentIdMaker {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            last_id: Cell::new(SubObjectIds::FIRST_EQUIPMENT_ID),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<SubObjectIdsEquipmentIdMaker> {
        let copy = SubObjectIdsEquipmentIdMaker::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<SubObjectIdsEquipmentIdMaker>) {
        self.last_id.set(other.last_id.get());
    }
    pub fn create_equipment_id(&self) -> u16 {
        self.last_id.set(self.last_id.get().wrapping_add(1));
        self.last_id.get()
    }
    pub fn reset(&self) {
        self.last_id.set(SubObjectIds::FIRST_EQUIPMENT_ID);
    }
}

#[derive(Clone, Copy, Default)]
pub struct SubObjectIdsShieldIdMaker {
    last_id: u16,
}

impl SubObjectIdsShieldIdMaker {
    pub fn new() -> Self {
        Self {
            last_id: SubObjectIds::FIRST_SHIELD_ID,
        }
    }
    pub fn create_shield_id(&mut self) -> u16 {
        self.last_id = self.last_id.wrapping_add(1);
        self.last_id
    }
}
