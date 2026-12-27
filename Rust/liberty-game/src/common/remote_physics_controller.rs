use crate::common::IRemotePhysicsSimulation;
use crate::common::PhysicsSystemObjectController;
use crate::common::PhysicsSystemObjectControllerBase;
use crate::common::RemoteMotion;
use crate::common::RemotePhysicsSimulationState;
use crate::common::physics_system_object_controller_destruct;
use glam::{Quat, Vec3};
use liberty_physics::world::IPhysicsGolemUser;
use liberty_physics::world::PhysicsBody;
use liberty_physics::world::PhysicsGolemParameters;
use std::rc::Rc;
use std::rc::Weak;

pub struct RemotePhysicsController {
    pub this: Weak<Self>,
    pub base: PhysicsSystemObjectControllerBase,
    pub simulation_state: Rc<RemotePhysicsSimulationState>,
}

impl RemotePhysicsController {
    pub fn new(
        body: &Rc<PhysicsBody>,
        parameters: PhysicsGolemParameters,
        motion: RemoteMotion,
    ) -> Rc<Self> {
        let controller = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PhysicsSystemObjectControllerBase::new_deferred(),
            simulation_state: RemotePhysicsSimulationState::new(),
        });
        let user: Rc<dyn IPhysicsGolemUser> = controller.clone();
        controller.base.create_golem(body, parameters, Some(&user));
        controller.apply_remote_update(motion, 0.0);
        controller.simulation_state.sample_count.set(0);
        controller
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn apply_remote_update(&self, motion: RemoteMotion, age: f64) {
        let this_value: Rc<dyn IRemotePhysicsSimulation> = self.rc();
        <dyn IRemotePhysicsSimulation>::remote_update_own(&this_value, motion, age);
        self.base.golem().wake();
    }
}

impl PhysicsSystemObjectController for RemotePhysicsController {
    fn physics_system_object_controller_base(&self) -> &PhysicsSystemObjectControllerBase {
        &self.base
    }
    fn physics_system_object_controller_rc(&self) -> Rc<dyn PhysicsSystemObjectController> {
        self.rc()
    }
    fn destruct(&self) {
        self.simulation_state.delete();
        physics_system_object_controller_destruct(self);
    }
}

impl IRemotePhysicsSimulation for RemotePhysicsController {
    fn simulation_state(&self) -> Rc<RemotePhysicsSimulationState> {
        self.simulation_state.clone()
    }
    fn remote_update(&self, motion: RemoteMotion, age: f64) {
        self.apply_remote_update(motion, age);
    }
}

impl IPhysicsGolemUser for RemotePhysicsController {
    fn predict(&self, delta_time: f32) -> (Vec3, Vec3, Quat) {
        self.advance(delta_time as f64);
        let predicted = self.predicted();
        (
            predicted.position,
            predicted.velocity,
            predicted.orientation,
        )
    }
}
