use std::rc::Rc;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;
use glam::{Affine3, Vec3};

pub struct ImpactSolver {
    pub rescue_speed: f32,
    pub virtual_mass: [f32; 2],
    pub delaying_is_allowed: bool,
    pub first_world_from_core: Affine3,
    pub second_world_from_core: Affine3,
    pub rotation_speed: [Vec3; 2],
    pub translation_speed: [Vec3; 2],
    pub rotation_speed_change: [Vec3; 2],
    pub translation_speed_change: [Vec3; 2],
    pub relative_world_speed: Vec3,
    pub world_push_direction: Vec3,
    pub integral_pushes_world: Vec3,
    pub cores: [Rc<Core>; 2],
    pub first_object_point: Vec3,
    pub second_object_point: Vec3,
    pub percent_energy_conservation: f32,
    pub cos_friction: f32,
    pub sin_friction: f32,
    pub surface_normal: Vec3,
    pub speed: Vec3,
}

impl ImpactSolver {
    pub const SAFETY_FACTOR_FOR_DELAY: f32 = 1.2;
    pub const SYSTEM_IMPACT_SPEED_ADDON: f32 = 0.01;
    pub const INVERSE_HALF_CONSERVATION_STEPS: f32 = 0.5;
    pub const IMPACT_EPSILON: f32 = 10E-5;
    pub const MAX_PUSH_COUNT: i32 = 100;

    pub fn new(
        cores: [Rc<Core>; 2],
        first_object_point: Vec3,
        second_object_point: Vec3,
        surface_normal: Vec3,
        speed: Vec3,
    ) -> ImpactSolver {
        ImpactSolver {
            rescue_speed: 0.0,
            virtual_mass: [0.0; 2],
            delaying_is_allowed: false,
            first_world_from_core: Affine3::default(),
            second_world_from_core: Affine3::default(),
            rotation_speed: [Vec3::default(); 2],
            translation_speed: [Vec3::default(); 2],
            rotation_speed_change: [Vec3::default(); 2],
            translation_speed_change: [Vec3::default(); 2],
            relative_world_speed: Vec3::default(),
            world_push_direction: Vec3::default(),
            integral_pushes_world: Vec3::default(),
            cores,
            first_object_point,
            second_object_point,
            percent_energy_conservation: 0.0,
            cos_friction: 0.0,
            sin_friction: 0.0,
            surface_normal,
            speed,
        }
    }

    pub fn world_from_core(&self, core_index: i32) -> Affine3 {
        if core_index == 0 {
            self.first_world_from_core
        } else {
            self.second_world_from_core
        }
    }

    pub fn object_point(&self, core_index: i32) -> Vec3 {
        if core_index == 0 {
            self.first_object_point
        } else {
            self.second_object_point
        }
    }

    fn get_relative_speed_vector(&mut self) {
        let mut first_surface_speed = Vec3::default();
        let mut second_surface_speed = Vec3::default();
        self.cores[0].get_surface_speed_on_test(
            &self.first_object_point,
            &self.translation_speed[0],
            &self.rotation_speed[0],
            &mut first_surface_speed,
        );
        self.cores[1].get_surface_speed_on_test(
            &self.second_object_point,
            &self.translation_speed[1],
            &self.rotation_speed[1],
            &mut second_surface_speed,
        );
        self.relative_world_speed = second_surface_speed - first_surface_speed;
    }

    fn get_world_push_direction(&mut self) {
        self.world_push_direction = self.relative_world_speed.normalize();

        let cos_angle = self.world_push_direction.dot(self.surface_normal);

        if cos_angle > 0.0 {
            self.world_push_direction = self.integral_pushes_world.normalize();
            return;
        }

        if cos_angle > -self.cos_friction {
            let surface_component = (self.world_push_direction + self.surface_normal * -cos_angle)
                .normalize()
                * self.sin_friction;

            self.world_push_direction =
                surface_component + self.surface_normal * -self.cos_friction;
        }
    }

    fn confirm_impact(&self, core_index: i32) {
        let core = &self.cores[core_index as usize];
        core.speed.set(self.translation_speed[core_index as usize]);
        core.rotation_speed
            .set(self.rotation_speed[core_index as usize]);
    }

    fn undo_push(&mut self) {
        for i in 0..2 {
            if !self.cores[i].physically_unmovable.get() {
                self.rotation_speed[i] -= self.rotation_speed_change[i];
                self.translation_speed[i] -= self.translation_speed_change[i];
            }
        }
    }

    fn do_rescue_push(&mut self, normalized_push_direction: &mut Vec3, panic_mode: bool) {
        let separation_direction = -*normalized_push_direction;

        let mut first_surface_speed = Vec3::default();
        let mut second_surface_speed = Vec3::default();

        self.cores[0].get_surface_speed_on_test(
            &self.first_object_point,
            &self.translation_speed[0],
            &self.rotation_speed[0],
            &mut first_surface_speed,
        );

        self.cores[1].get_surface_speed_on_test(
            &self.second_object_point,
            &self.translation_speed[1],
            &self.rotation_speed[1],
            &mut second_surface_speed,
        );

        let relative_speed_world = second_surface_speed - first_surface_speed;

        let mut distance_velocity = relative_speed_world.dot(separation_direction);
        if panic_mode && distance_velocity > 0.0 {
            distance_velocity = 0.0;
        }

        let desired_velocity_change = self.rescue_speed - distance_velocity;

        if desired_velocity_change < 0.0 {
            return;
        }

        let mut push_direction_world = separation_direction;
        let mut test_rotation_speed = Vec3::default();
        let mut test_translation_speed = Vec3::default();
        let mut test_surface_speed = Vec3::default();
        let mut distance_speed_per_impulse = 0.0f32;

        if !self.cores[1].physically_unmovable.get() {
            let world_from_core = self.world_from_core(1);
            let push_direction_core = world_from_core.matrix3.transpose() * push_direction_world;

            self.cores[1].test_push_core(
                &self.second_object_point,
                &push_direction_core,
                &push_direction_world,
                &mut test_translation_speed,
                &mut test_rotation_speed,
            );
            self.cores[1].get_surface_speed_on_test(
                &self.second_object_point,
                &test_translation_speed,
                &test_rotation_speed,
                &mut test_surface_speed,
            );
            distance_speed_per_impulse += push_direction_world.dot(test_surface_speed);
        }

        if !self.cores[0].physically_unmovable.get() {
            let world_from_core = self.world_from_core(0);
            push_direction_world = -push_direction_world;
            let push_direction_core = world_from_core.matrix3.transpose() * push_direction_world;

            self.cores[0].test_push_core(
                &self.first_object_point,
                &push_direction_core,
                &push_direction_world,
                &mut test_translation_speed,
                &mut test_rotation_speed,
            );
            self.cores[0].get_surface_speed_on_test(
                &self.first_object_point,
                &test_translation_speed,
                &test_rotation_speed,
                &mut test_surface_speed,
            );
            distance_speed_per_impulse += push_direction_world.dot(test_surface_speed);
        }

        let resulting_push = desired_velocity_change / (distance_speed_per_impulse + 1e-15f32);
        if resulting_push < 0.0 {
            return;
        }

        if !self.cores[0].physically_unmovable.get() {
            let world_from_core = self.world_from_core(0);
            let impulse_world = separation_direction * -resulting_push;
            let impulse_core = world_from_core.matrix3.transpose() * impulse_world;
            self.cores[0].test_push_core(
                &self.first_object_point,
                &impulse_core,
                &impulse_world,
                &mut self.translation_speed_change[0],
                &mut self.rotation_speed_change[0],
            );
            self.rotation_speed[0] += self.rotation_speed_change[0];
            self.translation_speed[0] += self.translation_speed_change[0];
        }

        if !self.cores[1].physically_unmovable.get() {
            let world_from_core = self.world_from_core(1);
            let impulse_world = separation_direction * resulting_push;
            let impulse_core = world_from_core.matrix3.transpose() * impulse_world;
            self.cores[1].test_push_core(
                &self.second_object_point,
                &impulse_core,
                &impulse_world,
                &mut self.translation_speed_change[1],
                &mut self.rotation_speed_change[1],
            );
            self.rotation_speed[1] += self.rotation_speed_change[1];
            self.translation_speed[1] += self.translation_speed_change[1];
        }
    }

    pub fn do_impact(
        &mut self,
        pushed_cores: &mut [Option<Rc<Core>>],
        allow_delaying: bool,
        system_push_count: i32,
        rescue_speed_addon: f32,
    ) {
        let mut virtual_speed: f32;
        let mut give_back_speed: f32;

        let used_conservation: f32 = 1.0
            - (1.0 / (system_push_count as f32 * Self::INVERSE_HALF_CONSERVATION_STEPS + 1.0))
                * (1.0 - self.percent_energy_conservation);

        self.rescue_speed = (MinDistanceSettings::instance()
            .min_vertical_speed_at_collision
            .get()
            + rescue_speed_addon)
            * Self::SAFETY_FACTOR_FOR_DELAY;

        self.delaying_is_allowed = allow_delaying;
        pushed_cores[0] = Some(self.cores[0].clone());
        pushed_cores[1] = Some(self.cores[1].clone());

        self.first_world_from_core = self.cores[0].world_from_core_last_psi.get();
        self.second_world_from_core = self.cores[1].world_from_core_last_psi.get();

        let mut _first_mass: f32;
        let mut _second_mass: f32;
        _first_mass = self.cores[0].mass();
        _second_mass = self.cores[1].mass();
        if self.cores[0].physically_unmovable.get() {
            _first_mass = _second_mass * 10000000.0;
        }

        if self.cores[1].physically_unmovable.get() {
            _second_mass = _first_mass * 10000000.0;
        }

        for i in 0..2 {
            let core = &self.cores[i];
            self.rotation_speed[i] = core.rotation_speed.get() + core.rotation_speed_change.get();
            self.translation_speed[i] = core.speed.get() + core.speed_change.get();
        }

        self.get_relative_speed_vector();
        self.speed = self.relative_world_speed;

        let mut push_count = 0;

        let impulse = self.estimate_push_impulse() * 0.1;

        let normal_speed = self.relative_world_speed.dot(self.surface_normal);

        if normal_speed > -Self::IMPACT_EPSILON {
            let mut push_direction = -self.surface_normal;
            self.do_rescue_push(&mut push_direction, true);

            if system_push_count > 10 {
                self.delaying_is_allowed = false;
            }
        } else {
            self.get_world_push_direction();

            self.integral_pushes_world = Vec3::ZERO;
            virtual_speed = -self.surface_normal.dot(self.relative_world_speed);

            give_back_speed = virtual_speed * used_conservation.sqrt();
            give_back_speed += Self::SYSTEM_IMPACT_SPEED_ADDON * (system_push_count as f32).sqrt();

            while (virtual_speed > 0.0) && (push_count < Self::MAX_PUSH_COUNT) {
                push_count += 1;
                self.do_push(impulse);
                self.get_relative_speed_vector();
                virtual_speed = -self.surface_normal.dot(self.relative_world_speed);
                self.get_world_push_direction();
            }

            give_back_speed += virtual_speed;
            self.world_push_direction = -self.surface_normal;
            if (give_back_speed > 0.0) && (push_count != Self::MAX_PUSH_COUNT) {
                self.do_push(1.0);
                self.get_relative_speed_vector();
                let test_normal_speed = self.surface_normal.dot(self.relative_world_speed);
                let normal_speed_change = test_normal_speed + virtual_speed;
                let target_push: f32 = if normal_speed_change.abs() > Self::IMPACT_EPSILON {
                    give_back_speed / normal_speed_change
                } else {
                    0.0
                };
                self.undo_push();
                self.do_push(target_push);
            }

            let mut world_push_direction = self.world_push_direction;
            self.do_rescue_push(&mut world_push_direction, false);
            self.world_push_direction = world_push_direction;
        }

        self.cores[0].clip_velocity(&mut self.translation_speed[0], &mut self.rotation_speed[0]);
        self.cores[1].clip_velocity(&mut self.translation_speed[1], &mut self.rotation_speed[1]);

        self.delay_decision(pushed_cores);

        if self.cores[0].temporarily_unmovable.get() | self.cores[1].temporarily_unmovable.get() {
            let mut core = self.cores[0].clone();
            core.temporarily_unmovable
                .set(!core.physically_unmovable.get());
            core.speed_change
                .set(core.speed_change.get() + core.speed.get());
            core.rotation_speed_change
                .set(core.rotation_speed_change.get() + core.rotation_speed.get());
            core.speed.set(Vec3::ZERO);
            core.rotation_speed.set(Vec3::ZERO);
            pushed_cores[0] = Some(core);
            core = self.cores[1].clone();
            core.temporarily_unmovable
                .set(!core.physically_unmovable.get());
            core.speed_change
                .set(core.speed_change.get() + core.speed.get());
            core.rotation_speed_change
                .set(core.rotation_speed_change.get() + core.rotation_speed.get());
            core.speed.set(Vec3::ZERO);
            core.rotation_speed.set(Vec3::ZERO);
            pushed_cores[1] = Some(core);
        }
    }

    fn delay_decision(&mut self, pushed_cores: &mut [Option<Rc<Core>>]) {
        if self.delaying_is_allowed {
            let delayed_core_index: i32;
            let other_core_index: i32;

            if self.virtual_mass[0] > self.virtual_mass[1] {
                delayed_core_index = 0;
                other_core_index = 1;
            } else {
                delayed_core_index = 1;
                other_core_index = 0;
            }

            if !self.cores[delayed_core_index as usize]
                .physically_unmovable
                .get()
            {
                let other_rotation_speed = self.rotation_speed[other_core_index as usize];
                let other_translation_speed = self.translation_speed[other_core_index as usize];
                let delayer_rotation_speed =
                    self.cores[delayed_core_index as usize].rotation_speed.get();
                let delayer_translation_speed = self.cores[delayed_core_index as usize].speed.get();

                let mut closing_speed: f32;
                let mut relative_world_speed = Vec3::default();
                Core::get_surface_speed_difference_on_test(
                    TestSurfacePoint {
                        core: &self.cores[delayed_core_index as usize],
                        core_point: &self.object_point(delayed_core_index),
                        translation_speed: &delayer_translation_speed,
                        rotation_speed: &delayer_rotation_speed,
                    },
                    TestSurfacePoint {
                        core: &self.cores[other_core_index as usize],
                        core_point: &self.object_point(other_core_index),
                        translation_speed: &other_translation_speed,
                        rotation_speed: &other_rotation_speed,
                    },
                    &mut relative_world_speed,
                );
                closing_speed = relative_world_speed.dot(self.surface_normal);
                if delayed_core_index != 0 {
                    closing_speed *= -1.0;
                }

                if closing_speed < -self.rescue_speed * 1.0 / Self::SAFETY_FACTOR_FOR_DELAY {
                    pushed_cores[delayed_core_index as usize] = None;
                    self.clear_core_change_values();
                    self.confirm_impact(1 - delayed_core_index);
                    self.delay_of_impact(delayed_core_index);
                    return;
                }
            }
        }
        self.clear_core_change_values();
        self.confirm_impact(0);
        self.confirm_impact(1);
    }

    fn delay_of_impact(&self, delayed_core_index: i32) {
        let core = &self.cores[delayed_core_index as usize];
        core.speed_change
            .set(self.translation_speed[delayed_core_index as usize] - core.speed.get());
        core.rotation_speed_change
            .set(self.rotation_speed[delayed_core_index as usize] - core.rotation_speed.get());
    }

    fn clear_core_change_values(&self) {
        for core in &self.cores {
            core.rotation_speed_change.set(Vec3::ZERO);
            core.speed_change.set(Vec3::ZERO);
        }
    }

    fn do_push(&mut self, impulse: f32) {
        let mut impulse_world = self.world_push_direction * impulse;

        if !self.cores[0].physically_unmovable.get() {
            let impulse_core = self.first_world_from_core.matrix3.transpose() * impulse_world;
            self.cores[0].test_push_core(
                &self.first_object_point,
                &impulse_core,
                &impulse_world,
                &mut self.translation_speed_change[0],
                &mut self.rotation_speed_change[0],
            );
            self.rotation_speed[0] += self.rotation_speed_change[0];
            self.translation_speed[0] += self.translation_speed_change[0];
        }

        if !self.cores[1].physically_unmovable.get() {
            impulse_world = -impulse_world;
            let impulse_core = self.second_world_from_core.matrix3.transpose() * impulse_world;
            self.cores[1].test_push_core(
                &self.second_object_point,
                &impulse_core,
                &impulse_world,
                &mut self.translation_speed_change[1],
                &mut self.rotation_speed_change[1],
            );
            self.rotation_speed[1] += self.rotation_speed_change[1];
            self.translation_speed[1] += self.translation_speed_change[1];
        }
    }

    fn calculate_virtual_masses(&mut self, world_direction_normal: &Vec3) {
        let mut core_index: i32;
        let mut direction_world = *world_direction_normal;
        core_index = 1;
        while core_index >= 0 {
            let direction_core =
                self.world_from_core(core_index).matrix3.transpose() * direction_world;
            self.virtual_mass[core_index as usize] = self.cores[core_index as usize]
                .calculate_correct_virtual_mass(
                    &self.object_point(core_index),
                    &direction_core,
                    &direction_world,
                );
            direction_world = -direction_world;
            core_index -= 1;
        }

        if self.cores[0].physically_unmovable.get() {
            self.virtual_mass[0] = self.virtual_mass[1] * 100000.0;
        }
        if self.cores[1].physically_unmovable.get() {
            self.virtual_mass[1] = self.virtual_mass[0] * 100000.0;
        }
    }

    fn estimate_push_impulse(&mut self) -> f32 {
        let surface_normal = self.surface_normal;
        self.calculate_virtual_masses(&surface_normal);

        let first_normal_speed: f32 = 0.0;

        let second_normal_speed: f32 = -self.relative_world_speed.dot(self.surface_normal);

        let mut first_speed_after_push: f32;
        let inverse_mass_sum = 1.0 / (self.virtual_mass[0] + self.virtual_mass[1]);

        first_speed_after_push = 2.0 * self.virtual_mass[1] * second_normal_speed
            + first_normal_speed * (self.virtual_mass[0] - self.virtual_mass[1]);
        first_speed_after_push *= inverse_mass_sum;

        let first_speed_change = first_speed_after_push - first_normal_speed;

        first_speed_change * self.virtual_mass[0]
    }

    pub fn get_cos_sin_for_impact(
        friction_factor: f32,
        percent_energy_conservation: f32,
        cos_friction: &mut f32,
        sin_friction: &mut f32,
    ) {
        let impact_friction_factor = friction_factor * (1.0 + percent_energy_conservation.sqrt());
        let friction_angle = impact_friction_factor.atan();
        let friction_cosine = FloatMath::approximate_cos(friction_angle);
        *cos_friction = friction_cosine;
        *sin_friction = friction_cosine * impact_friction_factor;
    }
}
