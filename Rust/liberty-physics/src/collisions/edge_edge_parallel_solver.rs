use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct EdgeEdgeParallelSolver {
    pub base: Solver3DBase,
    pub first_edge_direction_object: Vec3,
    pub second_edge_direction_object: Vec3,
}

impl Solver3D for EdgeEdgeParallelSolver {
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
        let first_edge_direction_world =
            first_world_from_object.transform_vector3(self.first_edge_direction_object);
        let second_edge_direction_world =
            second_world_from_object.transform_vector3(self.second_edge_direction_object);

        first_edge_direction_world
            .cross(second_edge_direction_world)
            .length_squared()
    }
}
