use super::FloatPoint;

pub struct ShortestDistanceUtility;

impl ShortestDistanceUtility {
    pub fn find_closest_point_on_edge(
        point: &FloatPoint,
        edge_start: &FloatPoint,
        edge_end: &FloatPoint,
        closest: &mut FloatPoint,
    ) {
        let mut point_to_start = FloatPoint::default();
        point_to_start.set(edge_start);
        let mut edge_direction = FloatPoint::default();
        point_to_start.subtract_in_place(point);
        edge_direction.subtract(edge_end, edge_start);

        let mut fraction = -(point_to_start.dot_product(&edge_direction)
            / edge_direction.dot_product(&edge_direction));

        if fraction < 0.0 || fraction > 1.0 {
            if fraction < 0.0 {
                fraction = 0.0;
            } else {
                fraction = 1.0;
            }
        }

        closest.add_multiple(edge_start, &edge_direction, fraction);
    }

    pub fn find_closest_point_on_triangle(
        point: &FloatPoint,
        first_vertex: &FloatPoint,
        second_vertex: &FloatPoint,
        third_vertex: &FloatPoint,
        closest: &mut FloatPoint,
    ) {
        let mut first_edge = FloatPoint::default();
        let mut second_edge = FloatPoint::default();
        let mut third_edge = FloatPoint::default();
        first_edge.add_multiple(second_vertex, first_vertex, -1.0);
        second_edge.add_multiple(third_vertex, first_vertex, -1.0);
        third_edge.add_multiple(third_vertex, second_vertex, -1.0);

        {
            let mut ray_direction = FloatPoint::default();
            ray_direction.calculate_cross_product_and_normalize(&second_edge, &first_edge);

            let mut direction_cross_second_edge = FloatPoint::default();
            direction_cross_second_edge.calculate_cross_product(&ray_direction, &second_edge);
            let determinant = first_edge.dot_product(&direction_cross_second_edge);

            if determinant > -0.00001 && determinant < 0.00001 {
                return;
            }

            let inverse_determinant = 1.0 / determinant;
            let vertex_to_point = *point + *first_vertex * -1.0;
            let second_vertex_weight =
                inverse_determinant * vertex_to_point.dot_product(&direction_cross_second_edge);

            let mut vertex_to_point_cross_first_edge = FloatPoint::default();
            vertex_to_point_cross_first_edge.calculate_cross_product(&vertex_to_point, &first_edge);
            let third_vertex_weight =
                inverse_determinant * ray_direction.dot_product(&vertex_to_point_cross_first_edge);

            closest.set_multiple(
                first_vertex,
                1.0 - second_vertex_weight - third_vertex_weight,
            );
            closest.add_multiple_in_place(second_vertex, second_vertex_weight);
            closest.add_multiple_in_place(third_vertex, third_vertex_weight);

            let outside = second_vertex_weight < 0.0
                || second_vertex_weight > 1.0
                || third_vertex_weight < 0.0
                || third_vertex_weight > 1.0
                || second_vertex_weight + third_vertex_weight > 1.0;
            if !outside {
                return;
            }
        }

        {
            let mut closest_on_first_edge = FloatPoint::default();
            let mut closest_on_second_edge = FloatPoint::default();
            let mut closest_on_third_edge = FloatPoint::default();

            let current = *closest;
            Self::find_closest_point_on_edge(
                &current,
                first_vertex,
                second_vertex,
                &mut closest_on_first_edge,
            );
            Self::find_closest_point_on_edge(
                &current,
                first_vertex,
                third_vertex,
                &mut closest_on_second_edge,
            );
            Self::find_closest_point_on_edge(
                &current,
                second_vertex,
                third_vertex,
                &mut closest_on_third_edge,
            );

            let offset_from_first_edge = *closest + closest_on_first_edge * -1.0;
            let offset_from_second_edge = *closest + closest_on_second_edge * -1.0;
            let offset_from_third_edge = *closest + closest_on_third_edge * -1.0;

            let squared_distance_to_first_edge = offset_from_first_edge.squared_length();
            let squared_distance_to_second_edge = offset_from_second_edge.squared_length();
            let squared_distance_to_third_edge = offset_from_third_edge.squared_length();

            if squared_distance_to_first_edge <= squared_distance_to_second_edge
                && squared_distance_to_first_edge <= squared_distance_to_third_edge
            {
                closest.set(&closest_on_first_edge);
            } else if squared_distance_to_second_edge <= squared_distance_to_first_edge
                && squared_distance_to_second_edge <= squared_distance_to_third_edge
            {
                closest.set(&closest_on_second_edge);
            } else if squared_distance_to_third_edge <= squared_distance_to_first_edge {
                closest.set(&closest_on_third_edge);
            } else {
                unreachable!();
            }
        }
    }
}
