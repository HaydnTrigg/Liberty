use std::rc::Rc;

use crate::collisions::{CompactEdge, CompactLedgeSolver, LedgePointCache};
use crate::utility::{FixedArray2, FloatPoint, NumericLimits};

pub struct EdgeEdgeInput {
    pub second_edge_points: FixedArray2<FloatPoint>,
    pub first_edge_points_in_second_space: FixedArray2<FloatPoint>,
    pub first_edge_direction_in_second_space: FloatPoint,
    pub second_edge_direction: FloatPoint,
    pub first_edge: Rc<CompactEdge>,
    pub second_edge: Rc<CompactEdge>,
    pub first_edge_cache: Rc<LedgePointCache>,
    pub second_edge_cache: Rc<LedgePointCache>,
    pub edge_directions_cross_product: FloatPoint,
}

impl EdgeEdgeInput {
    pub fn new(
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        first_edge_cache: &Rc<LedgePointCache>,
        second_edge_cache: &Rc<LedgePointCache>,
    ) -> EdgeEdgeInput {
        let mut input = EdgeEdgeInput {
            second_edge_points: Default::default(),
            first_edge_points_in_second_space: Default::default(),
            first_edge_direction_in_second_space: FloatPoint::default(),
            second_edge_direction: FloatPoint::default(),
            first_edge: first_edge.clone(),
            second_edge: second_edge.clone(),
            first_edge_cache: first_edge_cache.clone(),
            second_edge_cache: second_edge_cache.clone(),
            edge_directions_cross_product: FloatPoint::default(),
        };
        let first_edge_start =
            CompactLedgeSolver::get_object_coordinates_cache(&input.first_edge, first_edge_cache);
        let first_edge_end = CompactLedgeSolver::get_object_coordinates_cache(
            &input.first_edge.next(),
            first_edge_cache,
        );
        let first_edge_direction = first_edge_end - first_edge_start;
        CompactLedgeSolver::transform_direction_to_other_space(
            &first_edge_direction,
            first_edge_cache,
            second_edge_cache,
            &mut input.first_edge_direction_in_second_space,
        );

        CompactLedgeSolver::calculate_position_in_other_space(
            &input.first_edge,
            first_edge_cache,
            second_edge_cache,
            &mut input.first_edge_points_in_second_space[0],
        );
        CompactLedgeSolver::calculate_position_in_other_space(
            &input.first_edge.next(),
            first_edge_cache,
            second_edge_cache,
            &mut input.first_edge_points_in_second_space[1],
        );

        let second_edge_start =
            CompactLedgeSolver::get_object_coordinates_cache(&input.second_edge, second_edge_cache);
        let second_edge_end = CompactLedgeSolver::get_object_coordinates_cache(
            &input.second_edge.next(),
            second_edge_cache,
        );
        input.second_edge_points[0] = second_edge_start;
        input.second_edge_points[1] = second_edge_end;
        input
            .second_edge_direction
            .subtract(&second_edge_end, &second_edge_start);

        let first_edge_direction_in_second_space = input.first_edge_direction_in_second_space;
        let second_edge_direction = input.second_edge_direction;
        input.edge_directions_cross_product.calculate_cross_product(
            &first_edge_direction_in_second_space,
            &second_edge_direction,
        );
        input
    }

    pub fn calculate_squared_distance(&self) -> f32 {
        let cross_product_squared_length = self.edge_directions_cross_product.squared_length();
        if cross_product_squared_length
            > (NumericLimits::DOUBLE_RESOLUTION * NumericLimits::DOUBLE_RESOLUTION)
        {
            let first_edge_height = self
                .edge_directions_cross_product
                .dot_product(&self.first_edge_points_in_second_space[0]);
            let second_edge_height = self
                .edge_directions_cross_product
                .dot_product(&self.second_edge_points[0]);
            return (first_edge_height - second_edge_height)
                * (first_edge_height - second_edge_height)
                / cross_product_squared_length;
        }
        CompactLedgeSolver::calculate_point_edge_squared_distance(
            &self.first_edge_points_in_second_space[0],
            &self.second_edge.compact_ledge(),
            &self.second_edge,
        )
    }
}
