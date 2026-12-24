use crate::collisions::{Solver3D, Solver3DBase};
use glam::{Affine3, Vec3};

#[derive(Clone, Copy, Debug, Default)]
pub struct EdgeEdgeCollisionSolver {
    pub base: Solver3DBase,
    pub first_edge_point_object: Vec3,
    pub first_edge_direction_object: Vec3,
    pub second_edge_point_object: Vec3,
    pub second_edge_direction_object: Vec3,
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
        first_world_from_object: &mut Affine3,
        second_world_from_object: &mut Affine3,
    ) -> f32 {
        let first_edge_direction_world =
            first_world_from_object.transform_vector3(self.first_edge_direction_object);
        let first_edge_point_world =
            first_world_from_object.transform_point3(self.first_edge_point_object);
        let second_edge_direction_world =
            second_world_from_object.transform_vector3(self.second_edge_direction_object);
        let second_edge_point_world =
            second_world_from_object.transform_point3(self.second_edge_point_object);

        let unscaled_normal = first_edge_direction_world.cross(second_edge_direction_world);
        let distance = unscaled_normal.dot(first_edge_point_world - second_edge_point_world)
            * unscaled_normal.length_squared().sqrt().recip();
        distance * self.distance_sign
    }
}
