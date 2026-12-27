use crate::common::PhysicsSystemObjectController;
use crate::common::PhysicsSystemObjectControllerBase;
use crate::common::RemoteMotion;
use crate::common::RemoteTiming;
use crate::common::RemoteTrack;
use crate::common::physics_system_object_controller_destruct;
use glam::{Quat, Vec3};
use liberty_physics::world::IPhysicsGolemUser;
use liberty_physics::world::PhysicsBody;
use liberty_physics::world::PhysicsGolemParameters;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RemotePhysicsController {
    pub this: Weak<Self>,
    pub base: PhysicsSystemObjectControllerBase,
    pub timing: RemoteTiming,
    pub track: RefCell<RemoteTrack>,
    pub predicted: Cell<RemoteMotion>,
    pub sample_count: Cell<u32>,
}

impl RemotePhysicsController {
    pub fn new(
        body: &Rc<PhysicsBody>,
        parameters: PhysicsGolemParameters,
        motion: RemoteMotion,
        timing: RemoteTiming,
    ) -> Rc<Self> {
        let controller = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PhysicsSystemObjectControllerBase::new_deferred(),
            timing,
            track: RefCell::new(RemoteTrack::new(timing.sample_time(), motion)),
            predicted: Cell::new(motion),
            sample_count: Cell::new(0),
        });
        let user: Rc<dyn IPhysicsGolemUser> = controller.clone();
        controller.base.create_golem(body, parameters, Some(&user));
        controller.base.golem().wake();
        controller
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn remote_update(&self, motion: RemoteMotion) {
        self.track
            .borrow_mut()
            .add(self.timing.sample_time(), motion, self.timing.view_time());
        self.sample_count
            .set(self.sample_count.get().wrapping_add(1));
        self.base.golem().wake();
    }
    pub fn get_sample_count(&self) -> u32 {
        self.sample_count.get()
    }
    pub fn get_latest_update(&self) -> Vec3 {
        self.track.borrow().latest().position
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
        physics_system_object_controller_destruct(self);
    }
}

impl IPhysicsGolemUser for RemotePhysicsController {
    fn predict(&self, _delta_time: f32) -> (Vec3, Vec3, Quat) {
        let motion = self.track.borrow_mut().view(self.timing.view_time());
        self.predicted.set(motion);
        (motion.position, motion.velocity, motion.orientation)
    }
}
