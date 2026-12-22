use crate::common::GameObject;
use crate::common::ISwitchableController;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::SwitchableControllerState;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Steering {
    pub this: Weak<Self>,
    pub owner: Option<Weak<Ship>>,
    pub active: Cell<bool>,
    pub axis_throttle: Cell<Vector>,
    pub switchable_controller_state: Rc<SwitchableControllerState>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl Steering {
    pub const AXIS_CHANGE_THRESHOLD: f32 = 1.0e-06;
    pub fn new(owner: Rc<Ship>) -> Rc<Self> {
        Self::new_weak(Rc::downgrade(&owner))
    }
    pub fn new_weak(owner: Weak<Ship>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Some(owner),
            active: Cell::new(false),
            axis_throttle: Cell::new(Vector::default()),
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
    pub fn get_axis_throttle(&self) -> Vector {
        self.axis_throttle.get()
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
    pub fn get_axis_steering_torque(&self, axis: u32, throttle: f32) -> f32 {
        if !self.is_active() {
            return 0.0;
        }
        let mut torque = 0.0;
        let steering_torque = self.owner().ship_archetype().steering_torque.get();
        if axis == 0 {
            torque = steering_torque.x;
        } else if axis == 1 {
            torque = steering_torque.y;
        } else if axis == 2 {
            torque = steering_torque.z;
        }
        torque * throttle
    }
    pub fn set_axis_throttle(&self, throttle: Vector) {
        let clamped = Vector::new(
            Self::clamp(throttle.x, -1.0, 1.0),
            Self::clamp(throttle.y, -1.0, 1.0),
            Self::clamp(throttle.z, -1.0, 1.0),
        );
        if !self
            .axis_throttle
            .get()
            .equal(clamped, Self::AXIS_CHANGE_THRESHOLD)
        {
            self.axis_throttle.set(clamped);
            self.wakeup();
        }
    }
    pub fn clamp(value: f32, low: f32, high: f32) -> f32 {
        if value < low {
            return low;
        }
        if value > high {
            return high;
        }
        value
    }
}

impl ISwitchableController for Steering {
    fn switchable_controller_state(&self) -> Rc<SwitchableControllerState> {
        self.switchable_controller_state.clone()
    }
}

impl PhysicsSystemIController for Steering {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for Steering {
    fn simulate(&self, delta_time: f32) {
        if self.is_active() && self.axis_throttle.get().magnitude_squared() != 0.0 {
            let owner = self.owner();
            let mut torque = Matrix3::transpose_multiply(
                owner.get_transform().orientation,
                self.axis_throttle.get(),
            );
            let steering_torque = owner.ship_archetype().steering_torque.get();
            torque.x *= steering_torque.x;
            torque.y *= steering_torque.y;
            torque.z *= steering_torque.z;
            self.rotate(owner.get_transform().rotate(torque), delta_time);
        }
    }
}
