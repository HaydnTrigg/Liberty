use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointEdgeCollisionSolver {
    pub base: Solver3DBase,
    pub plane_offset: f32,
    pub point_object: Vec3,
    pub edge_start_object: Vec3,
    pub edge_direction_object: Vec3,
    pub edge_perpendicular_object: Vec3,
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
        first_world_from_object: &mut Affine3,
        second_world_from_object: &mut Affine3,
    ) -> f32 {
        let solver = self;

        let point_world = first_world_from_object.transform_point3(solver.point_object);
        let edge_start_world = second_world_from_object.transform_point3(solver.edge_start_object);
        let edge_direction_world =
            second_world_from_object.transform_vector3(solver.edge_direction_object);
        let edge_perpendicular_world =
            second_world_from_object.transform_vector3(solver.edge_perpendicular_object);

        let point_to_edge_start = edge_start_world - point_world;
        let cross_product = point_to_edge_start.cross(edge_direction_world);
        let edge_distance = cross_product.length();

        let plane_distance = cross_product.dot(edge_perpendicular_world) + solver.plane_offset;
        if plane_distance < edge_distance {
            return plane_distance;
        }
        edge_distance
    }
}
