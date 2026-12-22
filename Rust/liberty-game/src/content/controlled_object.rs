use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::content::NpcObjectInfo;
use crate::content::ReputationInstance;
use crate::content::systems::SystemInfo;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ControlledObjectBase {
    pub id: Cell<ObjectId>,
    pub reputation: RefCell<Option<Rc<dyn ReputationInstance>>>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub attackers: Vec<Rc<ControlledObjectAttacker>>,
    pub nickname: String,
    pub comms: RefCell<Vec<Rc<ControlledObjectComm>>>,
}

impl ControlledObjectBase {
    pub fn new(info: &Rc<dyn NpcObjectInfo>) -> Self {
        let info_base = info.npc_object_info_base();
        Self {
            id: Cell::new(ObjectId::default()),
            reputation: RefCell::new(info_base.reputation.object.borrow().clone()),
            system: RefCell::new(info_base.system.borrow().clone()),
            attackers: (0..8).map(|_| ControlledObjectAttacker::new()).collect(),
            nickname: info.nickname(),
            comms: RefCell::new(Vec::new()),
        }
    }
}

pub trait ControlledObject: Any {
    fn controlled_object_base(&self) -> &ControlledObjectBase;
    fn controlled_object_rc(&self) -> Rc<dyn ControlledObject>;
    fn get_id(&self) -> ObjectId {
        self.controlled_object_base().id.get()
    }
    fn get_nickname(&self) -> String {
        self.controlled_object_base().nickname.clone()
    }
    fn destruct(&self) {
        controlled_object_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn cancel_comm(&self, comm_id: u32) {
        let base = self.controlled_object_base();
        let mut index = 0;
        while index < base.comms.borrow().len() {
            let entry = base.comms.borrow()[index].clone();
            if entry.id.get() == comm_id {
                self.required_system().send_comm(
                    base.id.get(),
                    entry.receiver.get(),
                    entry.voice.get(),
                    CommSpeaker::default(),
                    0.5,
                );
                base.comms.borrow_mut().remove(index);
                return;
            }
            index += 1;
        }
    }
    fn set_comms(&self, list: &[Rc<ControlledObjectComm>]) {
        let base = self.controlled_object_base();
        base.comms.borrow_mut().clear();
        for entry in list {
            base.comms
                .borrow_mut()
                .push(ControlledObjectComm::duplicate(entry));
        }
    }
    fn get_affiliation(&self) -> ReputationGroupId {
        let reputation = self.controlled_object_base().reputation.borrow().clone();
        if let Some(reputation) = reputation {
            return reputation.get_affiliation();
        }
        ReputationGroupId::none()
    }
    fn get_reputation(&self) -> i32 {
        let reputation = self.controlled_object_base().reputation.borrow().clone();
        if let Some(reputation) = reputation {
            return reputation.get_reputation();
        }
        -1
    }
    fn required_reputation(&self) -> Rc<dyn ReputationInstance> {
        self.controlled_object_base()
            .reputation
            .borrow()
            .clone()
            .expect("The object has no reputation.")
    }
    fn set_system(&self, system: Option<Rc<SystemInfo>>) {
        *self.controlled_object_base().system.borrow_mut() = system;
    }
    fn get_system(&self) -> Option<Rc<SystemInfo>> {
        self.controlled_object_base().system.borrow().clone()
    }
    fn required_system(&self) -> Rc<SystemInfo> {
        self.controlled_object_base()
            .system
            .borrow()
            .clone()
            .expect("The object is in no system.")
    }
    fn get_transform(&self) -> Transform {
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(
            self.controlled_object_base().id.get(),
            &mut position,
            &mut orientation,
        );
        Transform::new(orientation, position)
    }
    fn get_position(&self) -> Vector {
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(
            self.controlled_object_base().id.get(),
            &mut position,
            &mut orientation,
        );
        position
    }
    fn get_orientation(&self) -> Matrix3 {
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(
            self.controlled_object_base().id.get(),
            &mut position,
            &mut orientation,
        );
        orientation
    }
    fn get_motion(&self, velocity: &mut Vector, angular_velocity: &mut Vector) {
        SpaceObjects::get_motion(
            self.controlled_object_base().id.get(),
            velocity,
            angular_velocity,
        );
    }
    fn get_attacker(
        &self,
        ship: ObjectId,
        attacker: &mut Option<Rc<ControlledObjectAttacker>>,
    ) -> bool {
        let attackers = &self.controlled_object_base().attackers;
        let mut oldest_time = f32::MAX;
        let mut oldest_index: i32 = -1;
        let mut free_index: i32 = -1;

        for attacker_index in 0..8 {
            let candidate = &attackers[attacker_index as usize];
            if candidate.ship.get() == ship {
                *attacker = Some(candidate.clone());
                return true;
            }
            if candidate.ship.get() == ObjectId::none() {
                free_index = attacker_index;
            }
            if oldest_time > candidate.last_attack_time.get() {
                oldest_index = attacker_index;
                oldest_time = candidate.last_attack_time.get();
            }
        }

        let chosen = attackers[(if free_index != -1 {
            free_index
        } else {
            oldest_index
        }) as usize]
            .clone();
        chosen.clear();
        *attacker = Some(chosen);
        true
    }
}

pub fn controlled_object_destruct<This: ControlledObject + ?Sized>(_this: &This) {}

#[derive(Default)]
pub struct ControlledObjectAttacker {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub anger: Cell<f32>,
    pub last_attack_time: Cell<f32>,
    pub anger_time: Cell<f32>,
    pub warned: Cell<bool>,
    pub hostile: Cell<bool>,
}

impl ControlledObjectAttacker {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            anger: Cell::new(Default::default()),
            last_attack_time: Cell::new(Default::default()),
            anger_time: Cell::new(Default::default()),
            warned: Cell::new(Default::default()),
            hostile: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.ship.set(ObjectId::none());
        self.anger.set(0.0);
        self.last_attack_time.set(0.0);
        self.anger_time.set(0.0);
        self.warned.set(false);
        self.hostile.set(false);
    }
}

#[derive(Default)]
pub struct ControlledObjectComm {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub voice: Cell<u32>,
    pub receiver: Cell<ObjectId>,
}

impl ControlledObjectComm {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            voice: Cell::new(Default::default()),
            receiver: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ControlledObjectComm> {
        let copy = ControlledObjectComm::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ControlledObjectComm>) {
        self.id.set(other.id.get());
        self.voice.set(other.voice.get());
        self.receiver.set(other.receiver.get());
    }
}
