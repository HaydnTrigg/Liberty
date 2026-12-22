use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct TwoPointDistanceSolver {
    pub base: Solver3DBase,
    pub first_point_object: FloatPoint,
    pub second_point_object: FloatPoint,
    pub normalized_direction_world_at_start: FloatPoint,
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
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32 {
        let solver = self;

        let mut first_point_world = FloatPoint::default();
        let mut second_point_world = FloatPoint::default();
        first_world_from_object.transform_point(&solver.first_point_object, &mut first_point_world);
        second_world_from_object
            .transform_point(&solver.second_point_object, &mut second_point_world);
        let direction_world = second_point_world - first_point_world;
        let squared_distance = direction_world.squared_length();

        const LINEAR_FACTOR: f32 = 1.2f32;

        let linear_distance = direction_world
            .dot_product(&solver.normalized_direction_world_at_start)
            * LINEAR_FACTOR;

        if linear_distance * linear_distance.abs() < squared_distance {
            return linear_distance;
        }

        squared_distance.sqrt()
    }
}
