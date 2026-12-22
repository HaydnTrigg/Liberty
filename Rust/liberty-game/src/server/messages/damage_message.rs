use crate::common::CollisionGroupType;
use crate::common::DamageCause;
use crate::common::EquipType;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DamageMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub object: Cell<ObjectId>,
    pub system: Cell<SystemId>,
    pub inflictor: Cell<ObjectId>,
    pub equipment_type: Cell<EquipType>,
    pub group_type: Cell<CollisionGroupType>,
    pub cause: Cell<DamageCause>,
    pub damage: Cell<f32>,
    pub relative_damage: Cell<f32>,
    pub relative_health: Cell<f32>,
}

impl DamageMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            object: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            inflictor: Cell::new(Default::default()),
            equipment_type: Cell::new(Default::default()),
            group_type: Cell::new(Default::default()),
            cause: Cell::new(Default::default()),
            damage: Cell::new(Default::default()),
            relative_damage: Cell::new(Default::default()),
            relative_health: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<DamageMessage> {
        let copy = DamageMessage::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<DamageMessage>) {
        self.object.set(other.object.get());
        self.system.set(other.system.get());
        self.inflictor.set(other.inflictor.get());
        self.equipment_type.set(other.equipment_type.get());
        self.group_type.set(other.group_type.get());
        self.cause.set(other.cause.get());
        self.damage.set(other.damage.get());
        self.relative_damage.set(other.relative_damage.get());
        self.relative_health.set(other.relative_health.get());
    }
}

impl ControllerMessage for DamageMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
