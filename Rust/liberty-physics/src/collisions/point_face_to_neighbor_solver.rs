use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointFaceToNeighborSolver {
    pub base: Solver3DBase,
    pub neighbor_direction_object: FloatPoint,
    pub hesse_of_area_object: FloatPoint,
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
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32 {
        let mut hesse_world = FloatPoint::default();
        let mut hesse_in_point_object = FloatPoint::default();

        second_world_from_object.transform_vector(&self.hesse_of_area_object, &mut hesse_world);
        first_world_from_object.inverse_transform_vector(&hesse_world, &mut hesse_in_point_object);

        hesse_in_point_object.dot_product(&self.neighbor_direction_object)
    }
}
