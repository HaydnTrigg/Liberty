use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointEdgeToEdgeEdgeSolver {
    pub base: Solver3DBase,
    pub point_object: Vec3,
    pub neighbor_edge_direction_object: Vec3,
    pub edge_start_object: Vec3,
    pub edge_direction_object: Vec3,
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
        first_world_from_object: &mut Affine3,
        second_world_from_object: &mut Affine3,
    ) -> f32 {
        let solver = self;

        let point_world = first_world_from_object.transform_point3(solver.point_object);
        let neighbor_edge_direction_world =
            first_world_from_object.transform_vector3(solver.neighbor_edge_direction_object);
        let edge_start_world = second_world_from_object.transform_point3(solver.edge_start_object);
        let edge_direction_world =
            second_world_from_object.transform_vector3(solver.edge_direction_object);

        let edge_start_to_point = point_world - edge_start_world;

        let perpendicular_input = edge_direction_world.cross(edge_start_to_point);
        let perpendicular = perpendicular_input
            .cross(edge_direction_world)
            .normalize_or_zero();

        perpendicular.dot(neighbor_edge_direction_world)
    }
}
