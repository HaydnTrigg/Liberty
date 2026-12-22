use crate::common::GameObject;
use crate::common::ISwitchableController;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::StrafeDirection;
use crate::common::SwitchableControllerState;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsControllerUser;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct StrafeEngine {
    pub this: Weak<Self>,
    pub owner: Option<Weak<Ship>>,
    pub direction: Cell<StrafeDirection>,
    pub switchable_controller_state: Rc<SwitchableControllerState>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl StrafeEngine {
    pub fn new(owner: Rc<Ship>) -> Rc<Self> {
        Self::new_weak(Rc::downgrade(&owner))
    }
    pub fn new_weak(owner: Weak<Ship>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Some(owner),
            direction: Cell::new(StrafeDirection::None),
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
    pub fn get_strafe(&self) -> StrafeDirection {
        self.direction.get()
    }
    pub fn enable_controller(&self) {
        let this_value: Rc<dyn ISwitchableController> = self.rc();
        let owner: Rc<dyn GameObject> = self.owner();
        <dyn ISwitchableController>::control_object_self(&this_value, &owner);
    }
    pub fn set_strafe(&self, direction: StrafeDirection) {
        if direction != self.direction.get() {
            self.direction.set(direction);
            if self.direction.get() != StrafeDirection::None {
                self.wakeup();
            }
        }
    }
}

impl ISwitchableController for StrafeEngine {
    fn switchable_controller_state(&self) -> Rc<SwitchableControllerState> {
        self.switchable_controller_state.clone()
    }
}

impl PhysicsSystemIController for StrafeEngine {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for StrafeEngine {
    fn simulate(&self, delta_time: f32) {
        if self.direction.get() == StrafeDirection::None {
            return;
        }
        let ship = self.owner();
        let usage = ship.ship_archetype().strafe_power_usage.get() * delta_time;
        let power = ship.thrust_power.get();
        if usage > power {
            self.direction.set(StrafeDirection::None);
            return;
        }
        ship.thrust_power.set(power - usage);

        let mut force: Vector = match self.direction.get() {
            StrafeDirection::Left => -ship.get_orientation().get_i(),
            StrafeDirection::Right => ship.get_orientation().get_i(),
            StrafeDirection::Up => ship.get_orientation().get_j(),
            StrafeDirection::Down => -ship.get_orientation().get_j(),
            _ => {
                Log::error("No strafe direction!");
                return;
            }
        };
        force *= ship.ship_archetype().strafe_force.get();
        self.push(force, delta_time);
    }
}
