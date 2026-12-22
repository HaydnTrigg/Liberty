use crate::collisions::{Solver3D, Solver3DBase};
use crate::utility::{FloatPoint, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct EdgeEdgeParallelSolver {
    pub base: Solver3DBase,
    pub first_edge_direction_object: FloatPoint,
    pub second_edge_direction_object: FloatPoint,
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
        first_world_from_object: &mut TransformMatrix,
        second_world_from_object: &mut TransformMatrix,
    ) -> f32 {
        let mut first_edge_direction_world = FloatPoint::default();
        let mut second_edge_direction_world = FloatPoint::default();

        first_world_from_object.transform_vector(
            &self.first_edge_direction_object,
            &mut first_edge_direction_world,
        );
        second_world_from_object.transform_vector(
            &self.second_edge_direction_object,
            &mut second_edge_direction_world,
        );

        let mut unscaled_normal = FloatPoint::default();
        unscaled_normal
            .calculate_cross_product(&first_edge_direction_world, &second_edge_direction_world);
        unscaled_normal.squared_length()
    }
}
