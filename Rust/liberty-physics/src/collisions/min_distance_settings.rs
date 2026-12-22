use std::cell::Cell;
use std::rc::Rc;

pub struct MinDistanceSettings {
    pub real_collision_distance: Cell<f32>,
    pub min_collision_distance: Cell<f32>,
    pub collision_distances: Cell<[f32; 64]>,
    pub minimum_friction_distance: Cell<f32>,
    pub friction_distance: Cell<f32>,
    pub keeper_distance: Cell<f32>,
    pub speed_after_keeper_distance: Cell<f32>,
    pub distance_keepers_safety: Cell<f32>,
    pub max_distance_for_friction: Cell<f32>,
    pub max_distance_for_impact_system: Cell<f32>,
    pub min_distance_change_force_distance: Cell<f32>,
    pub min_vertical_speed_at_collision: Cell<f32>,
    pub max_spawned_min_distance_count: Cell<i32>,
    pub event_queue_min_delta_time_base: Cell<f32>,
}

thread_local! {
    static INSTANCE: Rc<MinDistanceSettings> = Rc::new(MinDistanceSettings::new());
}

impl MinDistanceSettings {
    pub const MAX_MINIMIZE_STEPS_BEFORE_LOOP_CHECK: i32 = 20;
    pub const MAX_PIERCINGS: i32 = 2;
    pub const MAX_STEPS_FOR_COLLISION_DISTANCE_DECREASE: i32 = 64;

    pub fn instance() -> Rc<MinDistanceSettings> {
        INSTANCE.with(Rc::clone)
    }

    pub fn set_collision_tolerance(&self, tolerance: f32) {
        self.real_collision_distance.set(0.1f32 * tolerance);

        self.min_collision_distance
            .set(self.real_collision_distance.get() + 0.9f32 * tolerance);
        self.minimum_friction_distance
            .set(self.min_collision_distance.get() + 0.0f32 * tolerance);

        let mut collision_distances = self.collision_distances.get();
        let mut step_index = Self::MAX_STEPS_FOR_COLLISION_DISTANCE_DECREASE - 1;
        while step_index >= 0 {
            collision_distances[step_index as usize] = self.min_collision_distance.get()
                + (step_index as f32 / (Self::MAX_STEPS_FOR_COLLISION_DISTANCE_DECREASE as f32))
                    * (self.minimum_friction_distance.get() - self.min_collision_distance.get());
            step_index -= 1;
        }
        self.collision_distances.set(collision_distances);
        self.friction_distance
            .set(self.minimum_friction_distance.get() + 1.0f32 * tolerance);

        self.keeper_distance
            .set(self.friction_distance.get() + 0.3f32 * tolerance);

        self.speed_after_keeper_distance.set(
            (2.0f32 * (self.keeper_distance.get() - self.min_collision_distance.get()) * 9.81f32)
                .sqrt(),
        );
        self.distance_keepers_safety.set(0.01f32 * tolerance);
        self.max_distance_for_friction
            .set(self.friction_distance.get() + 2.5f32 * tolerance);
        self.max_distance_for_impact_system
            .set(self.friction_distance.get() + 20.0f32 * tolerance);

        self.min_vertical_speed_at_collision.set(2.0f32 * tolerance);

        self.min_distance_change_force_distance
            .set(self.min_collision_distance.get() * 0.1f32);
    }

    pub fn set_event_queue_min_delta_time_base(&self, time_base: f32) {
        self.event_queue_min_delta_time_base.set(time_base);
    }

    pub fn new() -> MinDistanceSettings {
        let settings = MinDistanceSettings {
            real_collision_distance: Cell::new(0.0),
            min_collision_distance: Cell::new(0.0),
            collision_distances: Cell::new(
                [0.0; Self::MAX_STEPS_FOR_COLLISION_DISTANCE_DECREASE as usize],
            ),
            minimum_friction_distance: Cell::new(0.0),
            friction_distance: Cell::new(0.0),
            keeper_distance: Cell::new(0.0),
            speed_after_keeper_distance: Cell::new(0.0),
            distance_keepers_safety: Cell::new(0.0),
            max_distance_for_friction: Cell::new(0.0),
            max_distance_for_impact_system: Cell::new(0.0),
            min_distance_change_force_distance: Cell::new(0.0),
            min_vertical_speed_at_collision: Cell::new(0.0),
            max_spawned_min_distance_count: Cell::new(0),
            event_queue_min_delta_time_base: Cell::new(0.0),
        };
        settings.set_collision_tolerance(0.01f32);
        settings.set_event_queue_min_delta_time_base(1.0f32);
        settings.max_spawned_min_distance_count.set(1000);
        settings
    }
}

impl Default for MinDistanceSettings {
    fn default() -> MinDistanceSettings {
        MinDistanceSettings::new()
    }
}
