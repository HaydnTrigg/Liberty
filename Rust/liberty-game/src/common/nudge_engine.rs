use crate::common::GameObject;
use crate::common::ISwitchableController;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::SwitchableControllerState;
use glam::Vec3;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NudgeEngine {
    pub this: Weak<Self>,
    pub owner: Option<Weak<Ship>>,
    pub active: Cell<bool>,
    pub nudge_vector: Cell<Vec3>,
    pub switchable_controller_state: Rc<SwitchableControllerState>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl NudgeEngine {
    pub const NUDGE_CHANGE_THRESHOLD: f32 = 0.0001;
    pub fn new(owner: Rc<Ship>) -> Rc<Self> {
        Self::new_weak(Rc::downgrade(&owner))
    }
    pub fn new_weak(owner: Weak<Ship>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Some(owner),
            active: Cell::new(false),
            nudge_vector: Cell::new(Vec3::ZERO),
            switchable_controller_state: SwitchableControllerState::new(),
            controller_state: PhysicsSystemControllerState::new(),
        })
    }
    fn owner(&self) -> Rc<Ship> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The controller has no ship.")
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct_default(&self) {
        let this_value: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::destruct(&this_value);
        self.controller_state.delete();
    }
    pub fn delete(&self) {
        self.destruct_default();
    }
    pub fn get_nudge_vector(&self) -> Vec3 {
        self.nudge_vector.get()
    }
    pub fn is_active(&self) -> bool {
        self.is_controller_enabled() && self.active.get()
    }
    pub fn activate(&self, activate: bool) {
        self.active.set(activate);
    }
    pub fn enable_controller(&self) {
        let this_value: Rc<dyn ISwitchableController> = self.rc();
        let owner: Rc<dyn GameObject> = self.owner();
        <dyn ISwitchableController>::control_object_self(&this_value, &owner);
    }
    pub fn set_nudge_vector(&self, nudge: Vec3) {
        if self
            .nudge_vector
            .get()
            .abs_diff_eq(nudge, Self::NUDGE_CHANGE_THRESHOLD)
        {
            return;
        }
        self.wakeup();
        let length = nudge.length();
        self.nudge_vector.set(nudge);
        if length as f64 > 1.0 {
            self.nudge_vector
                .set(self.nudge_vector.get() * (1.0 / length));
        }
    }
}

impl ISwitchableController for NudgeEngine {
    fn switchable_controller_state(&self) -> Rc<SwitchableControllerState> {
        self.switchable_controller_state.clone()
    }
}

impl PhysicsSystemIController for NudgeEngine {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for NudgeEngine {
    fn simulate(&self, delta_time: f32) {
        if self.is_active() && self.nudge_vector.get().length_squared() != 0.0 {
            let owner = self.owner();
            let mut force = owner
                .get_transform()
                .transform_vector3(self.nudge_vector.get());
            force *= owner.ship_archetype().nudge_force.get();
            self.push(force, delta_time);
        }
    }
}
