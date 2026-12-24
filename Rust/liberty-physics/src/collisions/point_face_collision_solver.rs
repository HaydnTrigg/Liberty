use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointFaceCollisionSolver {
    pub base: Solver3DBase,
    pub point_object: Vec3,
    pub hesse_of_area_object: Vec3,
    pub point_of_area_object: Vec3,
}

impl Solver3D for PointFaceCollisionSolver {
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
        let point_of_area_world =
            second_world_from_object.transform_point3(solver.point_of_area_object);
        let hesse_of_area_world =
            second_world_from_object.transform_vector3(solver.hesse_of_area_object);

        (point_world - point_of_area_world).dot(hesse_of_area_world)
    }
}
