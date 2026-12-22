use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointEdgeCollisionSolver {
    pub base: Solver3DBase,
    pub plane_offset: f32,
    pub point_object: FloatPoint,
    pub edge_start_object: FloatPoint,
    pub edge_direction_object: FloatPoint,
    pub edge_perpendicular_object: FloatPoint,
}

impl Solver3D for PointEdgeCollisionSolver {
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
        let mut edge_start_world = FloatPoint::default();
        let mut edge_direction_world = FloatPoint::default();
        let mut edge_perpendicular_world = FloatPoint::default();
        first_world_from_object.transform_point(&solver.point_object, &mut point_world);
        second_world_from_object.transform_point(&solver.edge_start_object, &mut edge_start_world);
        second_world_from_object
            .transform_vector(&solver.edge_direction_object, &mut edge_direction_world);
        second_world_from_object.transform_vector(
            &solver.edge_perpendicular_object,
            &mut edge_perpendicular_world,
        );

        let point_to_edge_start = edge_start_world - point_world;
        let mut cross_product = FloatPoint::default();
        cross_product.calculate_cross_product(&point_to_edge_start, &edge_direction_world);
        let edge_distance = cross_product.length();

        let plane_distance =
            cross_product.dot_product(&edge_perpendicular_world) + solver.plane_offset;
        if plane_distance < edge_distance {
            return plane_distance;
        }
        edge_distance
    }
}
