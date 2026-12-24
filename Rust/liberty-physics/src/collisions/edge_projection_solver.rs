use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct EdgeProjectionSolver {
    pub base: Solver3DBase,
    pub point_object: Vec3,
    pub edge_start_object: Vec3,
    pub edge_direction_object: Vec3,
}

impl Solver3D for EdgeProjectionSolver {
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

        let point_to_edge_start = edge_start_world - point_world;
        point_to_edge_start.dot(edge_direction_world)
    }
}
