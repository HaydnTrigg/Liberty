use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::simulation::{PhysicsEnvironment, RealObject};
use crate::utility::{NumericLimits, WeakLink};

pub struct RangeManager {
    this: Weak<RangeManager>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub look_ahead_time_intra: Cell<f32>,
    pub look_ahead_radius_factor_intra: Cell<f32>,
    pub look_ahead_min_distance_intra: Cell<f32>,
    pub look_ahead_max_distance_intra: Cell<f32>,
    pub look_ahead_min_seconds_intra: Cell<f32>,
    pub look_ahead_time_world: Cell<f32>,
    pub look_ahead_radius_factor_world: Cell<f32>,
    pub look_ahead_min_distance_world: Cell<f32>,
    pub look_ahead_max_distance_world: Cell<f32>,
    pub look_ahead_min_seconds_world: Cell<f32>,
}

impl RangeManager {
    pub fn rc(&self) -> Rc<RangeManager> {
        self.this.upgrade().unwrap()
    }

    pub fn new(environment: &Weak<PhysicsEnvironment>) -> Rc<RangeManager> {
        Rc::new_cyclic(|this| RangeManager {
            this: this.clone(),
            environment: WeakLink::from_weak(environment.clone()),
            look_ahead_time_world: Cell::new(1.0f32),
            look_ahead_radius_factor_world: Cell::new(5.0f32),
            look_ahead_min_distance_world: Cell::new(0.5f32),
            look_ahead_max_distance_world: Cell::new(15.0f32),
            look_ahead_min_seconds_world: Cell::new(0.1f32),
            look_ahead_time_intra: Cell::new(0.5f32),
            look_ahead_radius_factor_intra: Cell::new(0.9f32),
            look_ahead_min_distance_intra: Cell::new(0.8f32),
            look_ahead_max_distance_intra: Cell::new(10.0f32),
            look_ahead_min_seconds_intra: Cell::new(0.1f32),
        })
    }

    pub fn get_collision_range_between_objects(
        &self,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
        first_range: &mut f32,
        second_range: &mut f32,
    ) {
        let first_core = first_object.physical_core.get();
        let second_core = second_object.physical_core.get();

        let mut first_speed = first_core.current_speed.get()
            + first_core.max_surface_rotation_speed.get()
            + NumericLimits::DOUBLE_EPSILON;
        let mut second_speed = second_core.current_speed.get()
            + second_core.max_surface_rotation_speed.get()
            + NumericLimits::DOUBLE_EPSILON;

        let sum_speed = first_speed + second_speed;

        let min_radius =
            if first_core.upper_limit_radius.get() < second_core.upper_limit_radius.get() {
                first_core.upper_limit_radius.get()
            } else {
                second_core.upper_limit_radius.get()
            };
        let mut max_distance = sum_speed * self.look_ahead_time_intra.get();

        if min_radius * self.look_ahead_radius_factor_intra.get() < max_distance {
            max_distance = min_radius * self.look_ahead_radius_factor_intra.get();
        }
        if max_distance < self.look_ahead_min_distance_intra.get() {
            max_distance = self.look_ahead_min_distance_intra.get();
        }

        if max_distance > self.look_ahead_max_distance_intra.get() {
            max_distance = self.look_ahead_max_distance_intra.get();
        }

        max_distance -= sum_speed * self.environment.get().delta_psi_time();

        if max_distance < self.look_ahead_min_seconds_intra.get() * sum_speed {
            max_distance = self.look_ahead_min_seconds_intra.get() * sum_speed;
        }

        first_speed += 0.2f32 * second_speed;
        second_speed += 0.18f32 * first_speed;

        let sum = first_speed + second_speed;
        let inverse_sum = 1.0f32 / sum;

        *first_range = max_distance * first_speed * inverse_sum;
        *second_range = max_distance * second_speed * inverse_sum;
    }

    pub fn get_collision_range_in_world(&self, real_object: &Rc<RealObject>) -> f32 {
        let core = real_object.physical_core.get();

        let speed = core.current_speed.get()
            + core.max_surface_rotation_speed.get()
            + NumericLimits::DOUBLE_EPSILON;

        let min_radius = core.upper_limit_radius.get();

        let mut max_distance = speed * self.look_ahead_time_world.get();

        if min_radius * self.look_ahead_radius_factor_world.get() < max_distance {
            max_distance = min_radius * self.look_ahead_radius_factor_world.get();
        }
        if max_distance < self.look_ahead_min_distance_world.get() {
            max_distance = self.look_ahead_min_distance_world.get();
        }

        if max_distance > self.look_ahead_max_distance_world.get() {
            max_distance = self.look_ahead_max_distance_world.get();
        }

        max_distance -= speed * self.environment.get().delta_psi_time();

        if max_distance
            < core.upper_limit_radius.get() + self.look_ahead_min_seconds_world.get() * speed
        {
            max_distance =
                self.look_ahead_min_seconds_world.get() * speed + core.upper_limit_radius.get();
        }

        max_distance
    }
}
