use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointFaceToNeighborSolver {
    pub base: Solver3DBase,
    pub neighbor_direction_object: Vec3,
    pub hesse_of_area_object: Vec3,
}

impl Solver3D for PointFaceToNeighborSolver {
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
        let hesse_world = second_world_from_object.matrix3 * self.hesse_of_area_object;
        let hesse_in_point_object = first_world_from_object.matrix3.transpose() * hesse_world;

        hesse_in_point_object.dot(self.neighbor_direction_object)
    }
}
