use crate::common::ArchetypeEquipment;
use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::StringId;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LootLaunch {
    pub this: Weak<Self>,
    pub id: Cell<ObjectId>,
    crate_: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    contents: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    pub hit_points: Cell<f32>,
    pub contents_hit_points: Cell<f32>,
    pub units: Cell<u32>,
    pub flagged_client: Cell<ClientId>,
    pub infocard: Cell<StringId>,
    pub velocity: Cell<Vector>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub angular_velocity: Cell<Vector>,
    pub can_ai_tractor: Cell<bool>,
    pub temporary: Cell<bool>,
}

impl LootLaunch {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            can_ai_tractor: Cell::new(true),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn crate_(&self) -> Rc<dyn ArchetypeEquipment> {
        self.crate_
            .borrow()
            .clone()
            .expect("The loot launch has no crate.")
    }
    pub fn set_crate(&self, value: Rc<dyn ArchetypeEquipment>) {
        *self.crate_.borrow_mut() = Some(value);
    }
    pub fn contents(&self) -> Rc<dyn ArchetypeEquipment> {
        self.contents
            .borrow()
            .clone()
            .expect("The loot launch has no contents.")
    }
    pub fn set_contents(&self, value: Rc<dyn ArchetypeEquipment>) {
        *self.contents.borrow_mut() = Some(value);
    }
    pub fn duplicate(&self) -> Rc<LootLaunch> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: self.id.clone(),
            crate_: self.crate_.clone(),
            contents: self.contents.clone(),
            hit_points: self.hit_points.clone(),
            contents_hit_points: self.contents_hit_points.clone(),
            units: self.units.clone(),
            flagged_client: self.flagged_client.clone(),
            infocard: self.infocard.clone(),
            velocity: self.velocity.clone(),
            position: self.position.clone(),
            orientation: self.orientation.clone(),
            angular_velocity: self.angular_velocity.clone(),
            can_ai_tractor: self.can_ai_tractor.clone(),
            temporary: self.temporary.clone(),
        })
    }
}
