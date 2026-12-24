use glam::Vec3;

pub struct ShortestDistanceUtility;

impl ShortestDistanceUtility {
    pub fn find_closest_point_on_edge(
        point: &Vec3,
        edge_start: &Vec3,
        edge_end: &Vec3,
        closest: &mut Vec3,
    ) {
        let point_to_start = *edge_start - *point;
        let edge_direction = *edge_end - *edge_start;

        let fraction = (-(point_to_start.dot(edge_direction) / edge_direction.dot(edge_direction)))
            .clamp(0.0, 1.0);

        *closest = *edge_start + edge_direction * fraction;
    }

    pub fn find_closest_point_on_triangle(
        point: &Vec3,
        first_vertex: &Vec3,
        second_vertex: &Vec3,
        third_vertex: &Vec3,
        closest: &mut Vec3,
    ) {
        let first_edge = *second_vertex - *first_vertex;
        let second_edge = *third_vertex - *first_vertex;

        {
            let ray_direction = second_edge.cross(first_edge).normalize_or_zero();

            let direction_cross_second_edge = ray_direction.cross(second_edge);
            let determinant = first_edge.dot(direction_cross_second_edge);

            if determinant > -0.00001 && determinant < 0.00001 {
                return;
            }

            let inverse_determinant = 1.0 / determinant;
            let vertex_to_point = *point - *first_vertex;
            let second_vertex_weight =
                inverse_determinant * vertex_to_point.dot(direction_cross_second_edge);

            let vertex_to_point_cross_first_edge = vertex_to_point.cross(first_edge);
            let third_vertex_weight =
                inverse_determinant * ray_direction.dot(vertex_to_point_cross_first_edge);

            *closest = *first_vertex * (1.0 - second_vertex_weight - third_vertex_weight)
                + *second_vertex * second_vertex_weight
                + *third_vertex * third_vertex_weight;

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
            let mut closest_on_first_edge = Vec3::ZERO;
            let mut closest_on_second_edge = Vec3::ZERO;
            let mut closest_on_third_edge = Vec3::ZERO;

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

            let squared_distance_to_first_edge = closest.distance_squared(closest_on_first_edge);
            let squared_distance_to_second_edge = closest.distance_squared(closest_on_second_edge);
            let squared_distance_to_third_edge = closest.distance_squared(closest_on_third_edge);

            if squared_distance_to_first_edge <= squared_distance_to_second_edge
                && squared_distance_to_first_edge <= squared_distance_to_third_edge
            {
                *closest = closest_on_first_edge;
            } else if squared_distance_to_second_edge <= squared_distance_to_first_edge
                && squared_distance_to_second_edge <= squared_distance_to_third_edge
            {
                *closest = closest_on_second_edge;
            } else if squared_distance_to_third_edge <= squared_distance_to_first_edge {
                *closest = closest_on_third_edge;
            } else {
                unreachable!();
            }
        }
    }
}
