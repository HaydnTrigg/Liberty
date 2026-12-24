use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct VectorParallelAreaSolver {
    pub base: Solver3DBase,
    pub edge_direction_object: Vec3,
    pub hesse_of_area_object: Vec3,
}

impl Solver3D for VectorParallelAreaSolver {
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
        let edge_direction_world =
            first_world_from_object.transform_vector3(solver.edge_direction_object);
        let hesse_of_area_world =
            second_world_from_object.transform_vector3(solver.hesse_of_area_object);

        edge_direction_world.dot(hesse_of_area_world)
    }
}
