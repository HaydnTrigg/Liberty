use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct VectorParallelAreaSolver {
    pub base: Solver3DBase,
    pub edge_direction_object: FloatPoint,
    pub hesse_of_area_object: FloatPoint,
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
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32 {
        let solver = self;
        let mut edge_direction_world = FloatPoint::default();
        first_world_from_object
            .transform_vector(&solver.edge_direction_object, &mut edge_direction_world);

        let mut hesse_of_area_world = FloatPoint::default();
        second_world_from_object
            .transform_vector(&solver.hesse_of_area_object, &mut hesse_of_area_world);

        edge_direction_world.dot_product(&hesse_of_area_world)
    }
}
