use std::rc::{Rc, Weak};

use liberty_engine::mathematics::{Quaternion, Vector};

use crate::replay::Replay;
use crate::world::{
    IPhysicsControllerUser, IPhysicsGolemUser, IPhysicsObjectUser, IPhysicsPhantomUser,
    IPhysicsWorldUser, PhysicsCollision, PhysicsObjectEvent,
};

pub struct ReplayUser {
    pub replay: Weak<Replay>,
    pub address: isize,
}

impl ReplayUser {
    fn replay(&self) -> Rc<Replay> {
        self.replay.upgrade().expect("The replay no longer exists.")
    }
}

impl IPhysicsWorldUser for ReplayUser {
    fn can_collide(
        &self,
        first: Option<&Rc<dyn IPhysicsObjectUser>>,
        second: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> bool {
        self.replay().can_collide(first, second)
    }

    fn object_changed(
        &self,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
        object_event: PhysicsObjectEvent,
    ) {
        self.replay().object_changed(self, user, object_event);
    }

    fn collided(&self, collision: &PhysicsCollision) {
        self.replay().collided(self, collision);
    }
}

impl IPhysicsObjectUser for ReplayUser {
    fn has_part(&self, part: u32) -> bool {
        self.replay().has_part(self, part)
    }
}

impl IPhysicsPhantomUser for ReplayUser {
    fn object_entered(&self, user: &Rc<dyn IPhysicsObjectUser>) {
        self.replay().phantom_crossed(self, user, true);
    }

    fn object_left(&self, user: &Rc<dyn IPhysicsObjectUser>) {
        self.replay().phantom_crossed(self, user, false);
    }
}

impl IPhysicsControllerUser for ReplayUser {
    fn simulate(&self, delta_time: f32) {
        self.replay().simulate(self, delta_time);
    }
}

impl IPhysicsGolemUser for ReplayUser {
    fn predict(&self, delta_time: f32) -> (Vector, Vector, Quaternion) {
        self.replay().predict(self, delta_time)
    }
}
