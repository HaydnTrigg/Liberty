use std::rc::Rc;

use liberty_platform::FloatConversion;

use crate::collisions::MatrixCache;
use crate::simulation::{RealObject, TimeManager};
use crate::utility::{NumericLimits, PhysicsTime, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct Solver3DBase {
    pub max_deviation: f32,
    pub inverse_max_deviation: f32,
}

impl Solver3DBase {
    pub const ROOT_EPSILON: f32 = 3e-3;
    pub const MAX_STEPS_PER_PSI: i32 = 20;
    pub const PSIS_PER_SECOND: i32 = (1.0f32 / TimeManager::MAX_DELTA_PSI_TIME) as i32;
}

pub trait Solver3D {
    fn base(&self) -> &Solver3DBase;

    fn base_mut(&mut self) -> &mut Solver3DBase;

    fn get_value(
        &mut self,
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32;

    fn set_max_deviation(&mut self, max_deviation: f32) {
        let base = self.base_mut();
        base.max_deviation = max_deviation;
        base.inverse_max_deviation = 1.0f32 / base.max_deviation;
    }

    fn calculate_root(
        &mut self,
        start_time: PhysicsTime,
        end_time: PhysicsTime,
        value: f32,
        start_value: f32,
        end_value: f32,
        [first_object, second_object]: [&Rc<RealObject>; 2],
    ) -> PhysicsTime {
        let mut start_time = start_time;
        let mut end_time = end_time;
        let mut start_value = start_value;
        let mut end_value = end_value;
        let mut first_world_from_object = TransformMatrix::default();
        let mut second_world_from_object = TransformMatrix::default();

        let mut iteration_count: i32 = 0;
        loop {
            let value_delta = end_value - start_value;
            let mut probe_time: PhysicsTime;

            probe_time = start_time;
            probe_time += (value - start_value) * (end_time - start_time) / value_delta;

            if (iteration_count & 0x3) == 3 {
                const MAX_ITERATIONS: i32 = 64;
                if iteration_count > MAX_ITERATIONS {
                    return start_time;
                }
                const SECANT_WEIGHT: f32 = 0.25f32;
                const MIDPOINT_WEIGHT: f32 = 1.0f32 - SECANT_WEIGHT;
                let start_offset = start_time - probe_time;
                let end_offset = end_time - probe_time;

                let twice_midpoint_offset = start_offset + end_offset;

                probe_time += twice_midpoint_offset * (MIDPOINT_WEIGHT * 0.5f32);
            }

            first_object.calculate_at_matrix(probe_time, &mut first_world_from_object);
            second_object.calculate_at_matrix(probe_time, &mut second_world_from_object);
            let probe_value =
                self.get_value(&mut first_world_from_object, &mut second_world_from_object);

            if (probe_value - value).abs() < Solver3DBase::ROOT_EPSILON {
                return probe_time;
            }
            iteration_count += 1;

            if probe_value >= value {
                start_value = probe_value;
                start_time = probe_time;
            } else {
                end_value = probe_value;
                end_time = probe_time;
            }
        }
    }

    fn find_first_time_for_value(
        &mut self,
        value: f32,
        current_time: PhysicsTime,
        max_time: PhysicsTime,
        current_time_cache_index: i32,
        [first_matrix_cache, second_matrix_cache]: [&mut MatrixCache; 2],
        value_at_current_time: Option<f32>,
    ) -> Option<PhysicsTime> {
        let mut start_value: f32;

        if let Some(known_value) = value_at_current_time {
            start_value = known_value;
        } else {
            let mut first_world_from_object = first_matrix_cache.get_matrix_at_now();
            let mut second_world_from_object = second_matrix_cache.get_matrix_at_now();
            start_value =
                self.get_value(&mut first_world_from_object, &mut second_world_from_object);
        }

        if start_value <= value {
            return Some(current_time);
        }

        let mut start_time = current_time;
        let mut step_cache_index = current_time_cache_index;

        loop {
            let mut time_step = (start_value - value) * self.base().inverse_max_deviation;
            if start_time - max_time + time_step > 0.0f32 {
                return None;
            }

            time_step += time_step;

            if start_time - max_time + time_step > 0.0f32 {
                time_step = max_time - start_time + NumericLimits::WORLD_RESOLUTION;
            } else if time_step < 0.0 {
                time_step = 0.0f32;
            }

            let mut raster_steps = FloatConversion::float_to_int(
                time_step
                    * (Solver3DBase::MAX_STEPS_PER_PSI * Solver3DBase::PSIS_PER_SECOND) as f32,
            );

            if raster_steps < 1 {
                raster_steps = 1;
            }
            step_cache_index += raster_steps;

            let rasterized_time_step = raster_steps as f32
                * (1.0f32
                    / (Solver3DBase::MAX_STEPS_PER_PSI * Solver3DBase::PSIS_PER_SECOND) as f32);
            let mut end_time = start_time;
            end_time += rasterized_time_step;
            let mut first_world_from_object =
                first_matrix_cache.calculate_matrix_at(end_time, step_cache_index);
            let mut second_world_from_object =
                second_matrix_cache.calculate_matrix_at(end_time, step_cache_index);
            let end_value =
                self.get_value(&mut first_world_from_object, &mut second_world_from_object);

            if end_value <= value {
                let root_time = self.calculate_root(
                    start_time,
                    end_time,
                    value,
                    start_value,
                    end_value,
                    [&first_matrix_cache.object, &second_matrix_cache.object],
                );
                if root_time - max_time > 0.0f32 {
                    return None;
                }
                return Some(root_time);
            }
            if step_cache_index == Solver3DBase::MAX_STEPS_PER_PSI {
                return None;
            }
            start_time = end_time;
            start_value = end_value;
        }
    }

    fn find_first_time_for_collision_value(
        &mut self,
        value: f32,
        real_surface_value: f32,
        current_time: PhysicsTime,
        max_time: PhysicsTime,
        [first_matrix_cache, second_matrix_cache]: [&mut MatrixCache; 2],
        value_at_current_time: Option<f32>,
    ) -> Option<PhysicsTime> {
        let current_value: f32;
        let mut first_world_from_object_now = first_matrix_cache.get_matrix_at_now();
        let mut second_world_from_object_now = second_matrix_cache.get_matrix_at_now();
        if let Some(known_value) = value_at_current_time {
            current_value = known_value;
        } else {
            current_value = self.get_value(
                &mut first_world_from_object_now,
                &mut second_world_from_object_now,
            );
        }

        if current_value > value {
            return self.find_first_time_for_value(
                value,
                current_time,
                max_time,
                0,
                [first_matrix_cache, second_matrix_cache],
                Some(current_value),
            );
        }

        let inverse_max_deviation = 1.0f32 / self.base().max_deviation;

        let mut start_value = current_value;
        let mut start_time = current_time;
        let mut step_cache_index: i32 = 0;

        while start_time - max_time < 0.0f32 {
            let mut time_step = (start_value - real_surface_value) * inverse_max_deviation;

            if start_time - max_time + time_step > 0.0f32 {
                time_step = max_time - start_time + NumericLimits::WORLD_RESOLUTION;
            } else if time_step < 0.0f32 {
                time_step = 0.0f32;
            }

            let mut raster_steps = FloatConversion::float_to_int(
                time_step
                    * (Solver3DBase::MAX_STEPS_PER_PSI * Solver3DBase::PSIS_PER_SECOND) as f32,
            );
            if raster_steps < 1 {
                raster_steps = 1;
            }

            let rasterized_time_step = raster_steps as f32
                * (1.0f32
                    / (Solver3DBase::MAX_STEPS_PER_PSI * Solver3DBase::PSIS_PER_SECOND) as f32);
            let end_time: PhysicsTime = start_time + rasterized_time_step;
            step_cache_index += raster_steps;
            let mut first_world_from_object =
                first_matrix_cache.calculate_matrix_at(end_time, step_cache_index);
            let mut second_world_from_object =
                second_matrix_cache.calculate_matrix_at(end_time, step_cache_index);

            let end_value =
                self.get_value(&mut first_world_from_object, &mut second_world_from_object);

            if end_value > value {
                if end_time - max_time > 0.0f32 {
                    return None;
                }

                let value_at_end_time = end_value;
                return self.find_first_time_for_value(
                    value,
                    end_time,
                    max_time,
                    step_cache_index,
                    [first_matrix_cache, second_matrix_cache],
                    Some(value_at_end_time),
                );
            }
            if end_value <= current_value {
                return Some(start_time);
            }

            start_time = end_time;
            start_value = end_value;
        }

        None
    }
}
