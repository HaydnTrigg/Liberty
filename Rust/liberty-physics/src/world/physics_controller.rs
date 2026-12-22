use std::cell::RefCell;
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::Vector;

use crate::controllers::{ControllerPriority, IController, IDependentController, SimulationEvent};
use crate::simulation::{ControllerManager, Core};
use crate::utility::{FloatPoint, WeakLink};
use crate::world::{IPhysicsControllerUser, PhysicsBody};

pub struct PhysicsController {
    this: Weak<PhysicsController>,
    cores: Rc<RefCell<Vec<Rc<Core>>>>,
    user: WeakLink<dyn IPhysicsControllerUser>,
}

impl PhysicsController {
    pub fn new(user: &Rc<dyn IPhysicsControllerUser>) -> Rc<PhysicsController> {
        Rc::new_cyclic(|this| PhysicsController {
            this: this.clone(),
            cores: Rc::new(RefCell::new(Vec::new())),
            user: WeakLink::new(user),
        })
    }

    pub fn rc(&self) -> Rc<PhysicsController> {
        self.this.upgrade().unwrap()
    }

    pub fn unregister(&self) {
        if !self.cores.borrow().is_empty() {
            let controller: Rc<dyn IController> = self.rc();
            ControllerManager::remove_controller_from_environment(&controller, true);
            self.cores.borrow_mut().clear();
        }
    }

    pub fn dispose(&self) {
        self.unregister();
    }

    pub fn register(&self, body: &PhysicsBody) {
        let core = body.real_object.physical_core.get();
        self.cores.borrow_mut().push(core.clone());
        let controller: Rc<dyn IController> = self.rc();
        ControllerManager::announce_controller_to_environment(&core.environment.get(), &controller);
        ControllerManager::ensure_controller_in_simulation(&controller);
    }

    pub fn wakeup(&self) {
        if !self.cores.borrow().is_empty() {
            let controller: Rc<dyn IController> = self.rc();
            ControllerManager::ensure_controller_in_simulation(&controller);
        }
    }

    pub fn push(&self, force: &Vector, time: f32) {
        let force_world_space = FloatPoint::from(force);
        let core = self.cores.borrow()[0].clone();
        core.async_center_push_core_multiple_world(&force_world_space, time);
    }

    pub fn rotate(&self, torque: &Vector, time: f32) {
        let torque_world_space = FloatPoint::from(torque);
        let core = self.cores.borrow()[0].clone();
        core.async_rotation_push_core_multiple_world(&torque_world_space, time);
    }
}

impl IController for PhysicsController {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {
        self.unregister();
    }

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>> {
        self.cores.clone()
    }

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        _core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    ) {
        self.user.get().simulate(simulation_event.delta_time);
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::Actuator
    }
}

impl IDependentController for PhysicsController {}
