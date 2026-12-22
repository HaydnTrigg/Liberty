use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct PointFaceCollisionSolver {
    pub base: Solver3DBase,
    pub point_object: FloatPoint,
    pub hesse_of_area_object: FloatPoint,
    pub point_of_area_object: FloatPoint,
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
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32 {
        let solver = self;
        let mut point_world = FloatPoint::default();
        first_world_from_object.transform_point(&solver.point_object, &mut point_world);

        let mut hesse_of_area_world = FloatPoint::default();
        let mut point_of_area_world = FloatPoint::default();
        second_world_from_object
            .transform_point(&solver.point_of_area_object, &mut point_of_area_world);
        second_world_from_object
            .transform_vector(&solver.hesse_of_area_object, &mut hesse_of_area_world);

        let point_minus_area_world = point_world - point_of_area_world;
        point_minus_area_world.dot_product(&hesse_of_area_world)
    }
}
