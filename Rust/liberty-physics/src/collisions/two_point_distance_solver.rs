use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct TwoPointDistanceSolver {
    pub base: Solver3DBase,
    pub first_point_object: Vec3,
    pub second_point_object: Vec3,
    pub normalized_direction_world_at_start: Vec3,
}

impl Solver3D for TwoPointDistanceSolver {
    fn base(&self) -> &Solver3DBase {
        &self.base
    }

    fn base_mut(&mut self) -> &mut Solver3DBase {
        &mut self.base
    }

    fn get_value(
        &mut self,
        first_world_from_object: &mut Affine3,
        second_world_from_object: &mut Affine3,
    ) -> f32 {
        let solver = self;

        let first_point_world = first_world_from_object.transform_point3(solver.first_point_object);
        let second_point_world =
            second_world_from_object.transform_point3(solver.second_point_object);
        let direction_world = second_point_world - first_point_world;
        let squared_distance = direction_world.length_squared();

        const LINEAR_FACTOR: f32 = 1.2f32;

        let linear_distance =
            direction_world.dot(solver.normalized_direction_world_at_start) * LINEAR_FACTOR;

        if linear_distance * linear_distance.abs() < squared_distance {
            return linear_distance;
        }

        squared_distance.sqrt()
    }
}
