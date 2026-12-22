use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatMath, FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct EdgeEdgeCollisionSolver {
    pub base: Solver3DBase,
    pub first_edge_point_object: FloatPoint,
    pub first_edge_direction_object: FloatPoint,
    pub second_edge_point_object: FloatPoint,
    pub second_edge_direction_object: FloatPoint,
    pub distance_sign: f32,
}

impl Solver3D for EdgeEdgeCollisionSolver {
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
        let mut first_edge_direction_world = FloatPoint::default();
        let mut second_edge_direction_world = FloatPoint::default();

        let mut first_edge_point_world = FloatPoint::default();
        let mut second_edge_point_world = FloatPoint::default();

        first_world_from_object.transform_vector(
            &self.first_edge_direction_object,
            &mut first_edge_direction_world,
        );
        first_world_from_object
            .transform_point(&self.first_edge_point_object, &mut first_edge_point_world);

        second_world_from_object.transform_vector(
            &self.second_edge_direction_object,
            &mut second_edge_direction_world,
        );
        second_world_from_object
            .transform_point(&self.second_edge_point_object, &mut second_edge_point_world);

        let mut unscaled_normal = FloatPoint::default();
        unscaled_normal
            .calculate_cross_product(&first_edge_direction_world, &second_edge_direction_world);

        let mut distance = unscaled_normal.dot_product(&first_edge_point_world)
            - unscaled_normal.dot_product(&second_edge_point_world);
        let inverse_normal_length = FloatMath::inverse_sqrt(unscaled_normal.squared_length());
        distance *= inverse_normal_length;
        distance * self.distance_sign
    }
}
