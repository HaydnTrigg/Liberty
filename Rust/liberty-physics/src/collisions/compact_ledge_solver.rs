use std::rc::Rc;

use crate::collisions::{
    CompactEdge, CompactLedge, CompactTriangle, EdgeEdgeInput, LedgePointCache,
    UnscaledEdgeEdgeResult, UnscaledQrResult, UnscaledSValueResult,
};
use crate::utility::{FixedArray2, FloatPoint, NumericLimits, ResultCode};

pub struct CompactLedgeSolver;

impl CompactLedgeSolver {
    pub const QR_CHECK_INDEX_TABLE: [i32; 5] = [0, 2, 1, 0, 2];

    pub const PARALLEL_CHECK_OFFSET: f32 = 0.001;
    pub const PARALLEL_FINE_CHECK_OFFSET: f32 = 0.000001;

    pub fn get_object_coordinates(edge: &Rc<CompactEdge>, ledge: &Rc<CompactLedge>) -> FloatPoint {
        let point_index = edge.start_point_index();
        ledge.get_point(point_index)
    }

    pub fn get_object_coordinates_cache(
        edge: &Rc<CompactEdge>,
        point_cache: &Rc<LedgePointCache>,
    ) -> FloatPoint {
        let point_index = edge.start_point_index();
        point_cache.compact_ledge.get_point(point_index)
    }

    pub fn minimize_on_other_side(
        edge: &Rc<CompactEdge>,
        partner_object_space_position: &FloatPoint,
    ) -> Rc<CompactEdge> {
        let ledge = edge.compact_ledge();

        let triangle_count = ledge.triangle_count();
        let mut visited_triangles = vec![0u8; triangle_count as usize];

        let pierce_index = edge.triangle().pierce_index();
        let pierced_triangle = ledge.get_triangle(pierce_index);

        let mut triangle_edge = pierced_triangle.first_edge();

        loop {
            visited_triangles[triangle_edge.triangle().triangle_index() as usize] = 1;

            let mut qr_result = UnscaledQrResult::default();
            Self::calculate_unscaled_qr_values_in_triangle_space(
                &ledge,
                &triangle_edge,
                partner_object_space_position,
                &mut qr_result,
            );

            let mut candidate_edge = triangle_edge.clone();
            let mut edge_index = 0;
            let mut moved = false;
            while edge_index < 3 {
                if qr_result.checks[edge_index as usize] > 0.0 {
                    candidate_edge = candidate_edge.next();
                    edge_index += 1;
                    continue;
                }
                let neighbor_triangle_index = candidate_edge.opposite().triangle().triangle_index();
                if visited_triangles[neighbor_triangle_index as usize] != 0 {
                    candidate_edge = candidate_edge.next();
                    edge_index += 1;
                    continue;
                }

                triangle_edge = candidate_edge.opposite();
                moved = true;
                break;
            }
            if !moved {
                break;
            }
        }
        triangle_edge
    }

    pub fn calculate_position_in_other_space(
        point_edge: &Rc<CompactEdge>,
        point_cache: &Rc<LedgePointCache>,
        other_space_cache: &Rc<LedgePointCache>,
        result: &mut FloatPoint,
    ) {
        let object_point = Self::get_object_coordinates_cache(point_edge, point_cache);
        let mut world_point = FloatPoint::default();
        point_cache
            .cache_object
            .world_from_object
            .get()
            .transform_point(&object_point, &mut world_point);
        other_space_cache
            .cache_object
            .world_from_object
            .get()
            .inverse_transform_point(&world_point, result);
    }

    pub fn transform_direction_to_other_space(
        direction_in_object_space: &FloatPoint,
        direction_cache: &Rc<LedgePointCache>,
        other_space_cache: &Rc<LedgePointCache>,
        result: &mut FloatPoint,
    ) {
        let mut world_direction = FloatPoint::default();
        direction_cache
            .cache_object
            .world_from_object
            .get()
            .transform_vector(direction_in_object_space, &mut world_direction);
        other_space_cache
            .cache_object
            .world_from_object
            .get()
            .inverse_transform_vector(&world_direction, result);
    }

    pub fn transform_position_to_other_space(
        position_in_object_space: &FloatPoint,
        position_cache: &Rc<LedgePointCache>,
        other_space_cache: &Rc<LedgePointCache>,
        result: &mut FloatPoint,
    ) {
        let mut world_position = FloatPoint::default();
        let mut object_position = FloatPoint::default();
        object_position.set(position_in_object_space);
        position_cache
            .cache_object
            .world_from_object
            .get()
            .transform_point(&object_position, &mut world_position);
        other_space_cache
            .cache_object
            .world_from_object
            .get()
            .inverse_transform_point(&world_position, result);
    }

    pub fn calculate_unscaled_s_values_in_edge_space(
        ledge: &Rc<CompactLedge>,
        edge: &Rc<CompactEdge>,
        object_point: &FloatPoint,
        result: &mut UnscaledSValueResult,
    ) {
        let edge_start = Self::get_object_coordinates(edge, ledge);
        let edge_end = Self::get_object_coordinates(&edge.next(), ledge);
        let edge_direction = edge_end - edge_start;
        let start_offset = edge_start - *object_point;
        let end_offset = edge_end - *object_point;
        let start_check = -edge_direction.dot_product(&start_offset);
        let end_check = edge_direction.dot_product(&end_offset);
        result.checks[0] = start_check;
        result.checks[1] = end_check;
    }

    pub fn calculate_unscaled_qr_values_in_triangle_space(
        ledge: &Rc<CompactLedge>,
        triangle_edge: &Rc<CompactEdge>,
        object_point: &FloatPoint,
        result: &mut UnscaledQrResult,
    ) {
        let this_edge_index = triangle_edge.edge_index();

        let triangle = triangle_edge.triangle();

        let corner = Self::get_object_coordinates(&triangle.get_edge(0), ledge);
        let next_corner = Self::get_object_coordinates(&triangle.get_edge(1), ledge);
        let previous_corner = Self::get_object_coordinates(&triangle.get_edge(2), ledge);

        let mut second_edge = FloatPoint::default();
        let mut first_edge = FloatPoint::default();
        let mut point_offset = FloatPoint::default();
        first_edge.subtract(&corner, &next_corner);
        second_edge.subtract(&previous_corner, &next_corner);

        let first_edge_squared_length = first_edge.squared_length();
        let second_edge_squared_length = second_edge.squared_length();

        point_offset.subtract(object_point, &next_corner);

        let edges_dot_product = second_edge.dot_product(&first_edge);

        let squared_lengths_product = first_edge_squared_length * second_edge_squared_length;
        let squared_dot_product = edges_dot_product * edges_dot_product;
        let determinant = squared_lengths_product - squared_dot_product;

        let offset_dot_first_edge = point_offset.dot_product(&first_edge);
        let offset_dot_second_edge = point_offset.dot_product(&second_edge);

        let first_edge_coordinate = second_edge_squared_length * offset_dot_first_edge
            - offset_dot_second_edge * edges_dot_product;
        let second_edge_coordinate = first_edge_squared_length * offset_dot_second_edge
            - offset_dot_first_edge * edges_dot_product;

        result.checks[Self::QR_CHECK_INDEX_TABLE[this_edge_index as usize] as usize] =
            second_edge_coordinate;
        result.checks[Self::QR_CHECK_INDEX_TABLE[(this_edge_index + 1) as usize] as usize] =
            determinant - first_edge_coordinate - second_edge_coordinate;
        result.checks[Self::QR_CHECK_INDEX_TABLE[(this_edge_index + 2) as usize] as usize] =
            first_edge_coordinate;
    }

    pub fn calculate_unscaled_edge_edge_values(
        input: &EdgeEdgeInput,
        result: &mut UnscaledEdgeEdgeResult,
    ) -> ResultCode {
        let normal = &input.edge_directions_cross_product;
        let normal_squared_length = normal.squared_length();

        if normal_squared_length
            > (NumericLimits::DOUBLE_RESOLUTION
                * NumericLimits::DOUBLE_RESOLUTION
                * NumericLimits::MAX_OBJECT_SIZE
                * NumericLimits::MAX_OBJECT_SIZE)
        {
            let mut first_edge_plane = FloatPoint::default();
            let mut second_edge_plane = FloatPoint::default();
            first_edge_plane
                .calculate_cross_product(&input.first_edge_direction_in_second_space, normal);
            second_edge_plane.calculate_cross_product(&input.second_edge_direction, normal);

            let mut start_height = first_edge_plane.dot_product(&input.second_edge_points[0]);
            let mut end_height = first_edge_plane.dot_product(&input.second_edge_points[1]);
            let mut other_plane_height =
                first_edge_plane.dot_product(&input.first_edge_points_in_second_space[0]);
            let mut height_difference = start_height - end_height;
            result.second_edge_checks[0] = (start_height - other_plane_height) * height_difference;
            result.second_edge_checks[1] = (other_plane_height - end_height) * height_difference;

            start_height =
                second_edge_plane.dot_product(&input.first_edge_points_in_second_space[0]);
            end_height = second_edge_plane.dot_product(&input.first_edge_points_in_second_space[1]);
            other_plane_height = second_edge_plane.dot_product(&input.second_edge_points[0]);
            height_difference = start_height - end_height;
            result.first_edge_checks[0] = (start_height - other_plane_height) * height_difference;
            result.first_edge_checks[1] = (other_plane_height - end_height) * height_difference;

            return ResultCode::Success;
        }

        let mut min_squared_distance = NumericLimits::DOUBLE_MAX;
        let check_positions: [f32; 13] = [
            -1.0,
            0.5,
            2.0,
            0.0,
            1.0,
            0.0 - Self::PARALLEL_CHECK_OFFSET,
            0.0 + Self::PARALLEL_CHECK_OFFSET,
            1.0 - Self::PARALLEL_CHECK_OFFSET,
            1.0 + Self::PARALLEL_CHECK_OFFSET,
            0.0 - Self::PARALLEL_FINE_CHECK_OFFSET,
            0.0 + Self::PARALLEL_FINE_CHECK_OFFSET,
            1.0 - Self::PARALLEL_FINE_CHECK_OFFSET,
            1.0 + Self::PARALLEL_FINE_CHECK_OFFSET,
        ];

        let second_ledge = input.second_edge_cache.compact_ledge.clone();
        for &position in &check_positions[..11] {
            let mut first_edge_point = FloatPoint::default();
            first_edge_point.set_interpolate(
                &input.first_edge_points_in_second_space[0],
                &input.first_edge_points_in_second_space[1],
                position,
            );
            let squared_distance = Self::calculate_edge_point_squared_distance(
                &second_ledge,
                &input.second_edge,
                &first_edge_point,
            );
            if squared_distance < min_squared_distance {
                min_squared_distance = squared_distance;
                result.first_edge_checks[0] = position;
                result.first_edge_checks[1] = 1.0 - position;

                let mut s_values = UnscaledSValueResult::default();
                Self::calculate_unscaled_s_values_in_edge_space(
                    &second_ledge,
                    &input.second_edge,
                    &first_edge_point,
                    &mut s_values,
                );
                result.second_edge_checks[0] = s_values.checks[0];
                result.second_edge_checks[1] = s_values.checks[1];
            }
        }
        let mut second_edge_points_in_first_space: FixedArray2<FloatPoint> = Default::default();
        Self::transform_position_to_other_space(
            &input.second_edge_points[0],
            &input.second_edge_cache,
            &input.first_edge_cache,
            &mut second_edge_points_in_first_space[0],
        );
        Self::transform_position_to_other_space(
            &input.second_edge_points[1],
            &input.second_edge_cache,
            &input.first_edge_cache,
            &mut second_edge_points_in_first_space[1],
        );

        let first_ledge = input.first_edge_cache.compact_ledge.clone();
        for &position in &check_positions[..9] {
            let mut second_edge_point = FloatPoint::default();
            second_edge_point.set_interpolate(
                &second_edge_points_in_first_space[0],
                &second_edge_points_in_first_space[1],
                position,
            );
            let squared_distance = Self::calculate_edge_point_squared_distance(
                &first_ledge,
                &input.first_edge,
                &second_edge_point,
            );
            if squared_distance < min_squared_distance {
                min_squared_distance = squared_distance;
                result.second_edge_checks[0] = position;
                result.second_edge_checks[1] = 1.0 - position;

                let mut s_values = UnscaledSValueResult::default();
                Self::calculate_unscaled_s_values_in_edge_space(
                    &first_ledge,
                    &input.first_edge,
                    &second_edge_point,
                    &mut s_values,
                );
                result.first_edge_checks[0] = s_values.checks[0];
                result.first_edge_checks[1] = s_values.checks[1];
            }
        }
        ResultCode::Fault
    }

    pub fn calculate_object_hesse(
        edge: &Rc<CompactEdge>,
        ledge: &Rc<CompactLedge>,
        hesse_out: &mut FloatPoint,
    ) {
        let start_point = Self::get_object_coordinates(edge, ledge);
        let next_point = Self::get_object_coordinates(&edge.next(), ledge);
        let previous_point = Self::get_object_coordinates(&edge.previous(), ledge);
        hesse_out.calculate_hesse(&start_point, &previous_point, &next_point);
        hesse_out.normalize_hesse();
    }

    pub fn calculate_object_hesse_not_normalized(
        edge: &Rc<CompactEdge>,
        ledge: &Rc<CompactLedge>,
        normal_out: &mut FloatPoint,
    ) {
        let start_point = Self::get_object_coordinates(edge, ledge);
        let next_point = Self::get_object_coordinates(&edge.next(), ledge);
        let previous_point = Self::get_object_coordinates(&edge.previous(), ledge);
        normal_out.set_perpendicular_to_three_points(&start_point, &previous_point, &next_point);
    }

    pub fn calculate_edge_point_squared_distance(
        edge_ledge: &Rc<CompactLedge>,
        edge: &Rc<CompactEdge>,
        object_point: &FloatPoint,
    ) -> f32 {
        let edge_start = Self::get_object_coordinates(edge, edge_ledge);
        let edge_end = Self::get_object_coordinates(&edge.next(), edge_ledge);
        let mut area_normal = FloatPoint::default();
        area_normal.set_perpendicular_to_three_points(&edge_start, &edge_end, object_point);

        let inverse_edge_squared_length = 1.0 / edge_start.squared_distance_to(&edge_end);
        area_normal.squared_length() * inverse_edge_squared_length
    }

    pub fn calculate_point_face_squared_distance(
        ledge: &Rc<CompactLedge>,
        triangle: &Rc<CompactTriangle>,
        object_point: &FloatPoint,
    ) -> f32 {
        let mut edge = triangle.first_edge();
        let mut qr_result = UnscaledQrResult::default();
        Self::calculate_unscaled_qr_values_in_triangle_space(
            ledge,
            &edge,
            object_point,
            &mut qr_result,
        );

        if !qr_result.is_outside() {
            let mut normal = FloatPoint::default();
            let start_point = Self::get_object_coordinates(&edge, ledge);
            Self::calculate_object_hesse_not_normalized(&edge, ledge, &mut normal);
            let inverse_normal_squared_length = 1.0 / normal.squared_length();
            let plane_distance =
                normal.dot_product(object_point) - normal.dot_product(&start_point);
            return plane_distance * plane_distance * inverse_normal_squared_length;
        }
        let mut min_squared_distance = NumericLimits::DOUBLE_MAX;
        let mut edge_index = 2;
        while edge_index >= 0 {
            edge = triangle.get_edge(edge_index);
            let mut s_values = UnscaledSValueResult::default();
            Self::calculate_unscaled_s_values_in_edge_space(
                ledge,
                &edge,
                object_point,
                &mut s_values,
            );
            if s_values.checks[0] < 0.0 {
                let edge_start = Self::get_object_coordinates(&edge, ledge);
                let corner_squared_distance = object_point.squared_distance_to(&edge_start);
                if corner_squared_distance < min_squared_distance {
                    min_squared_distance = corner_squared_distance;
                }
                edge_index -= 1;
                continue;
            }
            if s_values.checks[1] < 0.0 {
                edge_index -= 1;
                continue;
            }
            let edge_squared_distance =
                Self::calculate_edge_point_squared_distance(ledge, &edge, object_point);
            if edge_squared_distance < min_squared_distance {
                min_squared_distance = edge_squared_distance;
            }
            edge_index -= 1;
        }
        min_squared_distance
    }

    pub fn calculate_point_point_squared_distance(
        point_ledge: &Rc<CompactLedge>,
        point_edge: &Rc<CompactEdge>,
        other_point: &FloatPoint,
    ) -> f32 {
        let object_point = Self::get_object_coordinates(point_edge, point_ledge);
        other_point.squared_distance_to(&object_point)
    }

    pub fn calculate_point_edge_squared_distance(
        point_in_edge_space: &FloatPoint,
        edge_ledge: &Rc<CompactLedge>,
        edge: &Rc<CompactEdge>,
    ) -> f32 {
        let mut s_values = UnscaledSValueResult::default();
        Self::calculate_unscaled_s_values_in_edge_space(
            edge_ledge,
            edge,
            point_in_edge_space,
            &mut s_values,
        );

        if !s_values.is_outside() {
            return Self::calculate_edge_point_squared_distance(
                edge_ledge,
                edge,
                point_in_edge_space,
            );
        }

        if s_values.checks[0] < 0.0 {
            return Self::calculate_point_point_squared_distance(
                edge_ledge,
                edge,
                point_in_edge_space,
            );
        }
        Self::calculate_point_point_squared_distance(edge_ledge, &edge.next(), point_in_edge_space)
    }

    pub fn get_world_coordinates(
        edge: &Rc<CompactEdge>,
        point_cache: &Rc<LedgePointCache>,
        world_point_out: &mut FloatPoint,
    ) {
        let object_point = Self::get_object_coordinates_cache(edge, point_cache);
        point_cache
            .cache_object
            .transform_position_to_world_coords(&object_point, world_point_out);
    }

    pub fn calculate_edge_edge_squared_distance(
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        first_edge_cache: &Rc<LedgePointCache>,
        second_edge_cache: &Rc<LedgePointCache>,
    ) -> f32 {
        let edge_edge_input =
            EdgeEdgeInput::new(first_edge, second_edge, first_edge_cache, second_edge_cache);
        let mut edge_edge_result = UnscaledEdgeEdgeResult::default();
        Self::calculate_unscaled_edge_edge_values(&edge_edge_input, &mut edge_edge_result);

        if !edge_edge_result.is_outside_second_edge() {
            if edge_edge_result.first_edge_checks[0] <= 0.0 {
                return Self::calculate_point_edge_squared_distance(
                    &edge_edge_input.first_edge_points_in_second_space[0],
                    &second_edge_cache.compact_ledge,
                    second_edge,
                );
            }
            if edge_edge_result.first_edge_checks[1] <= 0.0 {
                return Self::calculate_point_edge_squared_distance(
                    &edge_edge_input.first_edge_points_in_second_space[1],
                    &second_edge_cache.compact_ledge,
                    second_edge,
                );
            }
            return edge_edge_input.calculate_squared_distance();
        }
        if !edge_edge_result.is_outside_first_edge() {
            if edge_edge_result.second_edge_checks[0] <= 0.0 {
                let mut second_point_in_first_space = FloatPoint::default();
                Self::calculate_position_in_other_space(
                    second_edge,
                    second_edge_cache,
                    first_edge_cache,
                    &mut second_point_in_first_space,
                );
                return Self::calculate_point_edge_squared_distance(
                    &second_point_in_first_space,
                    &first_edge_cache.compact_ledge,
                    first_edge,
                );
            }
            if edge_edge_result.second_edge_checks[1] <= 0.0 {
                let mut second_point_in_first_space = FloatPoint::default();
                Self::calculate_position_in_other_space(
                    &second_edge.next(),
                    second_edge_cache,
                    first_edge_cache,
                    &mut second_point_in_first_space,
                );
                return Self::calculate_point_edge_squared_distance(
                    &second_point_in_first_space,
                    &first_edge_cache.compact_ledge,
                    first_edge,
                );
            }
            unreachable!();
        }

        let second_edge_points: FixedArray2<Rc<CompactEdge>> =
            [second_edge.clone(), second_edge.next()];

        let mut min_squared_distance = NumericLimits::DOUBLE_MAX;
        let mut point_index = 0;
        while point_index <= 1 {
            let mut second_point_in_first_space = FloatPoint::default();
            Self::calculate_position_in_other_space(
                &second_edge_points[point_index],
                second_edge_cache,
                first_edge_cache,
                &mut second_point_in_first_space,
            );
            let second_point_squared_distance = Self::calculate_point_edge_squared_distance(
                &second_point_in_first_space,
                &first_edge_cache.compact_ledge,
                first_edge,
            );
            if second_point_squared_distance < min_squared_distance {
                min_squared_distance = second_point_squared_distance;
            }
            let first_point_squared_distance = Self::calculate_point_edge_squared_distance(
                &edge_edge_input.first_edge_points_in_second_space[point_index],
                &second_edge_cache.compact_ledge,
                second_edge,
            );
            if first_point_squared_distance < min_squared_distance {
                min_squared_distance = first_point_squared_distance;
            }
            point_index += 1;
        }
        min_squared_distance
    }
}
