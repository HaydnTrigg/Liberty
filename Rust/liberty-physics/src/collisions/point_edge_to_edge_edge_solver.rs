use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointEdgeToEdgeEdgeSolver {
    pub base: Solver3DBase,
    pub point_object: FloatPoint,
    pub neighbor_edge_direction_object: FloatPoint,
    pub edge_start_object: FloatPoint,
    pub edge_direction_object: FloatPoint,
}

impl Solver3D for PointEdgeToEdgeEdgeSolver {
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

        let mut point_world = FloatPoint::default();
        let mut neighbor_edge_direction_world = FloatPoint::default();
        let mut edge_start_world = FloatPoint::default();
        let mut edge_direction_world = FloatPoint::default();
        first_world_from_object.transform_point(&solver.point_object, &mut point_world);
        first_world_from_object.transform_vector(
            &solver.neighbor_edge_direction_object,
            &mut neighbor_edge_direction_world,
        );
        second_world_from_object.transform_point(&solver.edge_start_object, &mut edge_start_world);
        second_world_from_object
            .transform_vector(&solver.edge_direction_object, &mut edge_direction_world);

        let edge_start_to_point = point_world - edge_start_world;

        let mut perpendicular = FloatPoint::default();
        perpendicular.calculate_cross_product(&edge_direction_world, &edge_start_to_point);
        let perpendicular_input = perpendicular;
        perpendicular
            .calculate_cross_product_and_normalize(&perpendicular_input, &edge_direction_world);

        perpendicular.dot_product(&neighbor_edge_direction_world)
    }
}
