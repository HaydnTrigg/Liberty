use std::cell::Cell;
use std::rc::{Rc, Weak};

use liberty_platform::Log;

use crate::collisions::{Collision, MinDistance};
use crate::simulation::{MovementType, PhantomController, RealObject};
use crate::utility::same_option;
use crate::world::{IPhysicsObjectUser, PhysicsBody};

pub struct PhysicsCollisionState {
    this: Weak<PhysicsCollisionState>,
    intruder_count: Cell<i32>,
    phantom_physics: bool,
}

impl PhysicsCollisionState {
    pub fn new(phantom_physics: bool) -> Rc<PhysicsCollisionState> {
        Rc::new_cyclic(|this| PhysicsCollisionState {
            this: this.clone(),
            intruder_count: Cell::new(0),
            phantom_physics,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsCollisionState> {
        self.this.upgrade().unwrap()
    }

    pub fn min_distance_entered_volume(
        &self,
        phantom: &Rc<PhantomController>,
        min_distance: &Rc<MinDistance>,
    ) {
        if PhysicsCollisionState::counts_as_intruder(phantom, min_distance) {
            self.intruder_count.set(self.intruder_count.get() + 1);
        }
    }

    pub fn min_distance_left_volume(
        &self,
        phantom: &Rc<PhantomController>,
        min_distance: &Rc<MinDistance>,
    ) {
        if PhysicsCollisionState::counts_as_intruder(phantom, min_distance) {
            self.intruder_count.set(self.intruder_count.get() - 1);
            if self.intruder_count.get() < 0 {
                Log::error("Negative intruder count!");
            }
        }
    }

    fn get_other_object(
        real_object: &Rc<RealObject>,
        min_distance: &Rc<MinDistance>,
    ) -> Rc<RealObject> {
        let objects = min_distance.get_objects();
        let [first, second] = objects;
        if same_option(&real_object.client_data.get(), &first.client_data.get()) {
            second
        } else {
            first
        }
    }

    fn counts_as_intruder(phantom: &Rc<PhantomController>, min_distance: &Rc<MinDistance>) -> bool {
        let phantom_object = phantom.phantom_object.get();
        let other_object = PhysicsCollisionState::get_other_object(&phantom_object, min_distance);
        if other_object.client_data.is_none() {
            return false;
        }
        let other_state = other_object.flags.get().object_movement_state;
        phantom_object.flags.get().object_movement_state != MovementType::StaticPhantom
            || (other_state != MovementType::Static && other_state != MovementType::StaticPhantom)
    }

    pub fn destroy(&self, body: Option<&PhysicsBody>) {
        if let Some(phantom) = body.and_then(|body| body.real_object.controller_phantom.get())
            && phantom.collision_state.is(&self.rc())
        {
            phantom.collision_state.set(None);
        }
    }

    pub fn enable(&self, body: &PhysicsBody, enable: bool, force: bool) {
        let real_object = &body.real_object;
        let enabled = real_object.flags.get().collision_detection_enabled;
        if !enable {
            if enabled {
                real_object.enable_collision_detection(false);
                self.intruder_count.set(0);
            }
            return;
        }

        if !force && !self.phantom_physics {
            if real_object.controller_phantom.is_some() {
                real_object.convert_phantom_to_object();
                self.intruder_count.set(0);
            }
            if !enabled {
                real_object.enable_collision_detection(true);
            }
        } else if !enabled {
            if real_object.controller_phantom.is_none() {
                real_object
                    .convert_to_phantom(false, true)
                    .collision_state
                    .set(Some(self.rc()));
            }
            real_object.enable_collision_detection(true);

            if real_object.controller_phantom.is_some()
                && !self.phantom_physics
                && real_object.flags.get().collision_detection_enabled
                && self.intruder_count.get() == 0
            {
                real_object.convert_phantom_to_object();
            }
        }
    }

    pub fn is_desired(&self, body: &PhysicsBody) -> bool {
        body.real_object.flags.get().collision_detection_enabled
    }

    pub fn is_actual(&self, body: &PhysicsBody) -> bool {
        let real_object = &body.real_object;
        real_object.flags.get().collision_detection_enabled
            && real_object.controller_phantom.is_none()
    }

    pub fn update(&self, body: &PhysicsBody) {
        let real_object = &body.real_object;
        if real_object.controller_phantom.is_some()
            && !self.phantom_physics
            && real_object.flags.get().collision_detection_enabled
            && self.intruder_count.get() == 0
        {
            real_object.convert_phantom_to_object();
        }
    }

    pub fn get_intruder_users(
        &self,
        body: &PhysicsBody,
        users: &mut [Option<Rc<dyn IPhysicsObjectUser>>],
    ) -> i32 {
        let real_object = &body.real_object;
        let mut count = 0;
        if let Some(phantom) = real_object.controller_phantom.get() {
            let mut min_distance_index = 0;
            while min_distance_index < phantom.intruding_min_distances.borrow().slot_count() {
                let element = phantom
                    .intruding_min_distances
                    .borrow()
                    .element_at(min_distance_index);
                if let Some(min_distance) = element {
                    let user = PhysicsCollisionState::get_other_object(real_object, &min_distance)
                        .client_data
                        .get();
                    if user.is_some() {
                        if count < users.len() {
                            users[count] = user;
                        }
                        count += 1;
                    }
                }
                min_distance_index += 1;
            }
        }
        count as i32
    }
}
