use std::rc::Rc;

use crate::collisions::{
    CollisionType, CompactEdge, CompactLedgeSolver, EdgeEdgeCollisionSolver,
    EdgeEdgeParallelSolver, EdgeProjectionSolver, LedgePointCache, MatrixCache, MinDistance,
    MinDistanceSettings, PointEdgeCollisionSolver, PointEdgeToEdgeEdgeSolver,
    PointFaceCollisionSolver, PointFaceToNeighborSolver, RealSynapse, Solver3D,
    SynapsePolygonStatus, TwoPointDistanceSolver, VectorParallelAreaSolver,
};
use crate::simulation::{Ball, ObjectCache};
use crate::utility::{FloatMath, NumericLimits, PhysicsTime};
use glam::Vec3;

pub struct MinDistanceEventSolver {
    pub sum_max_surface_rotation_speed: f32,
    pub projected_center_speed: f32,
    pub max_collision_speed: f32,
    pub worst_case_speed: f32,
    pub target_min_distance: Rc<MinDistance>,
    pub current_time: PhysicsTime,
    pub max_time: PhysicsTime,
    pub event_type_out: CollisionType,
    pub event_time_out: PhysicsTime,
}

impl MinDistanceEventSolver {
    pub fn new(target_min_distance: Rc<MinDistance>) -> MinDistanceEventSolver {
        MinDistanceEventSolver {
            sum_max_surface_rotation_speed: 0.0,
            projected_center_speed: 0.0,
            max_collision_speed: 0.0,
            worst_case_speed: 0.0,
            target_min_distance,
            current_time: PhysicsTime::default(),
            max_time: PhysicsTime::default(),
            event_type_out: CollisionType::None,
            event_time_out: PhysicsTime::default(),
        }
    }

    pub fn calculate_time_of_next_event(&mut self) {
        match (
            self.target_min_distance.get_sorted_synapse(0).status.get(),
            self.target_min_distance.get_sorted_synapse(1).status.get(),
        ) {
            (
                SynapsePolygonStatus::Point,
                SynapsePolygonStatus::Point
                | SynapsePolygonStatus::Edge
                | SynapsePolygonStatus::Triangle,
            )
            | (SynapsePolygonStatus::Edge, SynapsePolygonStatus::Edge) => {
                Self::next_event_polygon_polygon(self);
            }

            (
                SynapsePolygonStatus::Ball,
                SynapsePolygonStatus::Point
                | SynapsePolygonStatus::Edge
                | SynapsePolygonStatus::Triangle,
            ) => {
                Self::next_event_ball_polygon(self);
            }

            (SynapsePolygonStatus::Ball, SynapsePolygonStatus::Ball) => {
                Self::next_event_ball_ball(self);
            }

            _ => unreachable!(),
        }
    }

    pub fn calculate_next_event_point_face(
        &mut self,
        point: &Rc<CompactEdge>,
        face: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        face_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut point_matrix_cache = MatrixCache::new(&point_ledge_cache.cache_object);
        let mut face_matrix_cache = MatrixCache::new(&face_ledge_cache.cache_object);

        let max_rotation_speed = point_matrix_cache.core.absolute_omega.get()
            + face_matrix_cache.core.absolute_omega.get();
        self.event_time_out = self.max_time;

        let mut collision_solver = PointFaceCollisionSolver {
            point_object: CompactLedgeSolver::get_object_coordinates_cache(
                point,
                point_ledge_cache,
            ),
            point_of_area_object: CompactLedgeSolver::get_object_coordinates_cache(
                face,
                face_ledge_cache,
            ),
            ..Default::default()
        };

        CompactLedgeSolver::calculate_object_hesse_not_normalized(
            face,
            &face_ledge_cache.compact_ledge,
            &mut collision_solver.hesse_of_area_object,
        );
        collision_solver.hesse_of_area_object = collision_solver.hesse_of_area_object.normalize();

        collision_solver.set_max_deviation(self.max_collision_speed);

        let radius = self.target_min_distance.sum_extra_radius.get();
        let security_distance = self.target_min_distance.collision_distance() + radius;
        let real_collision_distance = MinDistanceSettings::instance()
            .real_collision_distance
            .get()
            + 0.5f32 * radius;
        let current_length = self.target_min_distance.length.get() + radius;
        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            security_distance,
            real_collision_distance,
            self.current_time,
            self.event_time_out,
            [&mut point_matrix_cache, &mut face_matrix_cache],
            Some(current_length),
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointFaceCollision;
        }

        let mut neighbor_solver = PointFaceToNeighborSolver {
            hesse_of_area_object: collision_solver.hesse_of_area_object,
            ..Default::default()
        };
        let mut sector_change_threshold: f32;
        let mut real_distance = if self.target_min_distance.collision_distance()
            < self.target_min_distance.length.get()
        {
            self.target_min_distance.collision_distance()
        } else {
            self.target_min_distance.length.get()
        };
        real_distance += self.target_min_distance.sum_extra_radius.get() * 0.1f32;
        sector_change_threshold = -MinDistanceSettings::instance()
            .min_distance_change_force_distance
            .get()
            * face_ledge_cache
                .owner_object
                .physical_core
                .get()
                .inverse_object_diameter
                .get();
        sector_change_threshold *= real_distance;
        sector_change_threshold /= self.target_min_distance.collision_distance();
        let face_hesse_world = face_ledge_cache
            .cache_object
            .world_from_object
            .get()
            .transform_vector3(neighbor_solver.hesse_of_area_object);
        let face_hesse_in_point_object = point_ledge_cache
            .cache_object
            .world_from_object
            .get()
            .matrix3
            .transpose()
            * face_hesse_world;

        neighbor_solver.set_max_deviation(max_rotation_speed + NumericLimits::DOUBLE_EPSILON);
        let max_gradient_change =
            neighbor_solver.base.max_deviation * (self.event_time_out - self.current_time);

        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(point, point_ledge_cache);
        let mut neighbor_edge = point.previous().opposite();
        loop {
            let neighbor_point_object = CompactLedgeSolver::get_object_coordinates_cache(
                &neighbor_edge.next(),
                point_ledge_cache,
            );
            let neighbor_direction_object = neighbor_point_object - point_object;
            let mut gradient = face_hesse_in_point_object.dot(neighbor_direction_object);
            let squared_length = neighbor_direction_object.length_squared();
            let inverse_length = FloatMath::inverse_sqrt(squared_length);
            gradient *= inverse_length;
            if gradient < max_gradient_change {
                neighbor_solver.neighbor_direction_object =
                    neighbor_direction_object * inverse_length;
                if let Some(time) = neighbor_solver.find_first_time_for_value(
                    sector_change_threshold,
                    self.current_time,
                    self.event_time_out,
                    0,
                    [&mut point_matrix_cache, &mut face_matrix_cache],
                    Some(gradient),
                ) {
                    self.event_time_out = time;
                    self.event_type_out = CollisionType::PointFaceToNeighbor;
                }
            }
            if Rc::ptr_eq(&neighbor_edge, point) {
                break;
            }
            neighbor_edge = neighbor_edge.previous().opposite();
        }
    }

    pub fn calculate_next_event_ball_face(
        &mut self,
        face: &Rc<CompactEdge>,
        ball_object_cache: &Rc<ObjectCache>,
        face_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut ball_matrix_cache = MatrixCache::new(ball_object_cache);
        let mut face_matrix_cache = MatrixCache::new(&face_ledge_cache.cache_object);

        let mut collision_solver = PointFaceCollisionSolver {
            point_object: Vec3::ZERO,
            point_of_area_object: CompactLedgeSolver::get_object_coordinates_cache(
                face,
                face_ledge_cache,
            ),
            ..Default::default()
        };

        CompactLedgeSolver::calculate_object_hesse_not_normalized(
            face,
            &face_ledge_cache.compact_ledge,
            &mut collision_solver.hesse_of_area_object,
        );
        collision_solver.hesse_of_area_object = collision_solver.hesse_of_area_object.normalize();
        collision_solver.set_max_deviation(self.max_collision_speed);

        let radius = self.target_min_distance.sum_extra_radius.get();
        let security_distance = self.target_min_distance.collision_distance() + radius;
        let real_collision_distance = MinDistanceSettings::instance()
            .real_collision_distance
            .get()
            + 0.5f32 * radius;
        let current_length = self.target_min_distance.length.get() + radius;

        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            security_distance,
            real_collision_distance,
            self.current_time,
            self.max_time,
            [&mut ball_matrix_cache, &mut face_matrix_cache],
            Some(current_length),
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointFaceCollision;
        }
    }

    pub fn calculate_next_event_edge_edge(
        &mut self,
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        first_ledge_cache: &Rc<LedgePointCache>,
        second_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut first_matrix_cache = MatrixCache::new(&first_ledge_cache.cache_object);
        let mut second_matrix_cache = MatrixCache::new(&second_ledge_cache.cache_object);

        let mut collision_solver = EdgeEdgeCollisionSolver::default();
        let first_core = first_ledge_cache.owner_object.physical_core.get();
        let second_core = second_ledge_cache.owner_object.physical_core.get();
        let sum_absolute_omega: f32 =
            first_core.absolute_omega.get() + second_core.absolute_omega.get();

        self.event_time_out = self.max_time;
        let side: i32;

        let first_edge_start =
            CompactLedgeSolver::get_object_coordinates_cache(first_edge, first_ledge_cache);
        let first_edge_end =
            CompactLedgeSolver::get_object_coordinates_cache(&first_edge.next(), first_ledge_cache);
        let second_edge_start =
            CompactLedgeSolver::get_object_coordinates_cache(second_edge, second_ledge_cache);
        let second_edge_end = CompactLedgeSolver::get_object_coordinates_cache(
            &second_edge.next(),
            second_ledge_cache,
        );

        collision_solver.first_edge_direction_object =
            (first_edge_end - first_edge_start).normalize();
        collision_solver.second_edge_direction_object =
            (second_edge_end - second_edge_start).normalize();

        collision_solver.first_edge_point_object = first_edge_start;
        collision_solver.second_edge_point_object = second_edge_start;
        collision_solver.set_max_deviation(self.max_collision_speed);

        let first_direction_world_now = first_ledge_cache
            .cache_object
            .world_from_object
            .get()
            .transform_vector3(collision_solver.first_edge_direction_object);
        let second_direction_world_now = second_ledge_cache
            .cache_object
            .world_from_object
            .get()
            .transform_vector3(collision_solver.second_edge_direction_object);

        let cross_product = first_direction_world_now.cross(second_direction_world_now);
        let side_value = -cross_product.dot(self.target_min_distance.contact_plane.get());

        if side_value > 0.0f32 {
            side = 0;
            collision_solver.distance_sign = -1.0f32;
        } else {
            side = 1;
            collision_solver.distance_sign = 1.0f32;
        }

        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance(),
            MinDistanceSettings::instance()
                .real_collision_distance
                .get(),
            self.current_time,
            self.event_time_out,
            [&mut first_matrix_cache, &mut second_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::EdgeEdgeCollision;
        }

        let mut parallel_solver = EdgeEdgeParallelSolver {
            first_edge_direction_object: collision_solver.first_edge_direction_object,
            second_edge_direction_object: collision_solver.second_edge_direction_object,
            ..Default::default()
        };
        let deviation = sum_absolute_omega + sum_absolute_omega;
        parallel_solver.set_max_deviation(deviation + NumericLimits::DOUBLE_EPSILON);
        if let Some(time) = parallel_solver.find_first_time_for_value(
            NumericLimits::DOUBLE_EPSILON,
            self.current_time,
            self.event_time_out,
            0,
            [&mut first_matrix_cache, &mut second_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::EdgeEdgeParallel;
        }

        let faces: [Rc<CompactEdge>; 4] = [
            first_edge.opposite(),
            first_edge.clone(),
            second_edge.opposite(),
            second_edge.clone(),
        ];

        let edge_direction_object = |edge_index: i32| -> Vec3 {
            if edge_index < 2 {
                return collision_solver.second_edge_direction_object;
            }
            collision_solver.first_edge_direction_object
        };

        let mut reversed: [i32; 4] = [0; 4];
        reversed[0] = side;
        reversed[1] = 1 - side;
        reversed[2] = side;
        reversed[3] = 1 - side;

        let ledge_caches: [&Rc<LedgePointCache>; 4] = [
            second_ledge_cache,
            second_ledge_cache,
            first_ledge_cache,
            first_ledge_cache,
        ];

        let mut edge_face_solver = VectorParallelAreaSolver::default();
        edge_face_solver.set_max_deviation(sum_absolute_omega + NumericLimits::DOUBLE_EPSILON);

        let mut case_index: i32 = 0;
        while case_index <= 3 {
            if reversed[case_index as usize] == 0 {
                edge_face_solver.edge_direction_object = -edge_direction_object(case_index);
            } else {
                edge_face_solver.edge_direction_object = edge_direction_object(case_index);
            }
            let face = &faces[case_index as usize];
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                face,
                &ledge_caches[(3 - case_index) as usize].compact_ledge,
                &mut edge_face_solver.hesse_of_area_object,
            );
            edge_face_solver.hesse_of_area_object =
                edge_face_solver.hesse_of_area_object.normalize();

            let (edge_matrix_cache, face_matrix_cache) = if case_index < 2 {
                (&mut second_matrix_cache, &mut first_matrix_cache)
            } else {
                (&mut first_matrix_cache, &mut second_matrix_cache)
            };

            let sector_change_threshold = -MinDistanceSettings::instance()
                .min_distance_change_force_distance
                .get()
                * edge_matrix_cache.core.inverse_object_diameter.get();
            if let Some(time) = edge_face_solver.find_first_time_for_value(
                sector_change_threshold,
                self.current_time,
                self.event_time_out,
                0,
                [edge_matrix_cache, face_matrix_cache],
                None,
            ) {
                self.event_time_out = time;
                self.event_type_out = CollisionType::EdgeEdgeToPointFace;
            }
            case_index += 1;
        }
    }

    pub fn calculate_next_event_point_point(
        &mut self,
        first_point: &Rc<CompactEdge>,
        second_point: &Rc<CompactEdge>,
        first_ledge_cache: &Rc<LedgePointCache>,
        second_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut first_matrix_cache = MatrixCache::new(&first_ledge_cache.cache_object);
        let mut second_matrix_cache = MatrixCache::new(&second_ledge_cache.cache_object);

        let first_core = first_ledge_cache.owner_object.physical_core.get();
        let second_core = second_ledge_cache.owner_object.physical_core.get();

        self.event_time_out = self.max_time;
        let mut points_object: [Vec3; 2] = [Vec3::ZERO; 2];
        let first_point_object =
            CompactLedgeSolver::get_object_coordinates_cache(first_point, first_ledge_cache);
        let second_point_object =
            CompactLedgeSolver::get_object_coordinates_cache(second_point, second_ledge_cache);
        points_object[0] = first_point_object;
        points_object[1] = second_point_object;
        let mut collision_solver = TwoPointDistanceSolver {
            first_point_object,
            second_point_object,
            normalized_direction_world_at_start: -self.target_min_distance.contact_plane.get(),
            ..Default::default()
        };
        collision_solver.set_max_deviation(self.max_collision_speed);
        let radius = self.target_min_distance.sum_extra_radius.get();
        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance() + radius,
            MinDistanceSettings::instance()
                .real_collision_distance
                .get()
                + radius * 0.5f32,
            self.current_time,
            self.max_time,
            [&mut first_matrix_cache, &mut second_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointPointCollision;
        }
        let mut deviation: [f32; 2] = [0.0; 2];
        let mut max_point_distance = self.target_min_distance.length.get();
        max_point_distance += self.worst_case_speed * (self.event_time_out - self.current_time);

        let first_speed = first_point_object.length() * first_core.absolute_omega.get()
            + first_core.current_speed.get();
        let second_speed = second_point_object.length() * second_core.absolute_omega.get()
            + second_core.current_speed.get();
        deviation[0] =
            first_speed + second_speed + max_point_distance * second_core.absolute_omega.get();
        deviation[1] =
            first_speed + second_speed + max_point_distance * first_core.absolute_omega.get();

        let first_upper_limit_radius = first_ledge_cache
            .owner_object
            .physical_core
            .get()
            .upper_limit_radius
            .get();
        let second_upper_limit_radius = second_ledge_cache
            .owner_object
            .physical_core
            .get()
            .upper_limit_radius
            .get();
        let object_radius = if first_upper_limit_radius > second_upper_limit_radius {
            first_upper_limit_radius
        } else {
            second_upper_limit_radius
        };
        let mut squared_collision_distance = self.target_min_distance.collision_distance();
        squared_collision_distance *= squared_collision_distance;
        let negative_max_safe_s_value: f32 =
            -(if max_point_distance * max_point_distance < squared_collision_distance {
                max_point_distance * max_point_distance
            } else {
                squared_collision_distance
            }) * 0.5f32
                / object_radius;

        let ledge_caches: [&Rc<LedgePointCache>; 2] = [first_ledge_cache, second_ledge_cache];

        let points: [&Rc<CompactEdge>; 2] = [first_point, second_point];

        let mut point_index: i32 = 0;
        while point_index < 2 {
            let other_point = points[(1 - point_index) as usize];

            let point_object = points_object[point_index as usize];
            let other_point_object = points_object[(1 - point_index) as usize];

            let mut projection_solver = EdgeProjectionSolver {
                point_object,
                edge_start_object: other_point_object,
                ..Default::default()
            };
            projection_solver.set_max_deviation(deviation[point_index as usize]);

            let mut neighbor_edge = other_point.previous().opposite();
            loop {
                let neighbor_end_object = CompactLedgeSolver::get_object_coordinates_cache(
                    &neighbor_edge.next(),
                    ledge_caches[(1 - point_index) as usize],
                );

                let edge_direction = neighbor_end_object - other_point_object;
                let squared_length = edge_direction.length_squared();
                let inverse_length = FloatMath::inverse_sqrt(squared_length);
                projection_solver.edge_direction_object = edge_direction * inverse_length;

                let sector_change_threshold =
                    negative_max_safe_s_value * squared_length * inverse_length;

                let (point_matrix_cache, other_matrix_cache) = if point_index == 0 {
                    (&mut first_matrix_cache, &mut second_matrix_cache)
                } else {
                    (&mut second_matrix_cache, &mut first_matrix_cache)
                };
                if let Some(time) = projection_solver.find_first_time_for_value(
                    sector_change_threshold,
                    self.current_time,
                    self.event_time_out,
                    0,
                    [point_matrix_cache, other_matrix_cache],
                    None,
                ) {
                    self.event_time_out = time;
                    self.event_type_out = CollisionType::PointPointToPointEdge;
                }
                if Rc::ptr_eq(&neighbor_edge, other_point) {
                    break;
                }
                neighbor_edge = neighbor_edge.previous().opposite();
            }
            point_index += 1;
        }
    }

    pub fn calculate_next_event_ball_point(
        &mut self,
        ball: &Rc<Ball>,
        point: &Rc<CompactEdge>,
        ball_object_cache: &Rc<ObjectCache>,
        point_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut ball_matrix_cache = MatrixCache::new(ball_object_cache);
        let mut point_matrix_cache = MatrixCache::new(&point_ledge_cache.cache_object);

        let ball_core = ball.physical_core.get();
        let point_core = point_ledge_cache.owner_object.physical_core.get();

        self.event_time_out = self.max_time;

        let ball_center_object = Vec3::ZERO;
        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(point, point_ledge_cache);

        let mut collision_solver = TwoPointDistanceSolver {
            first_point_object: ball_center_object,
            second_point_object: point_object,
            normalized_direction_world_at_start: -self.target_min_distance.contact_plane.get(),
            ..Default::default()
        };

        collision_solver.set_max_deviation(self.max_collision_speed);
        let radius = self.target_min_distance.sum_extra_radius.get();
        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance() + radius,
            MinDistanceSettings::instance()
                .real_collision_distance
                .get()
                + radius * 0.5f32,
            self.current_time,
            self.max_time,
            [&mut ball_matrix_cache, &mut point_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointPointCollision;
        }

        let mut max_point_distance = self.target_min_distance.length.get();
        max_point_distance += self.worst_case_speed * (self.event_time_out - self.current_time);

        let ball_speed = ball_core.current_speed.get();
        let point_speed = point_object.length() * point_core.absolute_omega.get()
            + point_core.current_speed.get();
        let deviation: f32 =
            ball_speed + point_speed + max_point_distance * point_core.absolute_omega.get();

        let inverse_object_diameter = point_ledge_cache
            .owner_object
            .physical_core
            .get()
            .inverse_object_diameter
            .get();
        let mut squared_collision_distance = self.target_min_distance.collision_distance();
        squared_collision_distance *= squared_collision_distance;
        let negative_max_safe_s_value: f32 =
            -(if max_point_distance * max_point_distance < squared_collision_distance {
                max_point_distance * max_point_distance
            } else {
                squared_collision_distance
            }) * inverse_object_diameter;

        let mut projection_solver = EdgeProjectionSolver {
            point_object: ball_center_object,
            edge_start_object: point_object,
            ..Default::default()
        };
        projection_solver.set_max_deviation(deviation);

        let mut neighbor_edge = point.previous().opposite();
        loop {
            let neighbor_end_object = CompactLedgeSolver::get_object_coordinates_cache(
                &neighbor_edge.next(),
                point_ledge_cache,
            );

            let edge_direction = neighbor_end_object - point_object;
            let squared_length = edge_direction.length_squared();
            let inverse_length = FloatMath::inverse_sqrt(squared_length);
            projection_solver.edge_direction_object = edge_direction * inverse_length;
            let sector_change_threshold =
                negative_max_safe_s_value * squared_length * inverse_length;

            if let Some(time) = projection_solver.find_first_time_for_value(
                sector_change_threshold,
                self.current_time,
                self.event_time_out,
                0,
                [&mut ball_matrix_cache, &mut point_matrix_cache],
                None,
            ) {
                self.event_time_out = time;
                self.event_type_out = CollisionType::PointPointToPointEdge;
            }
            if Rc::ptr_eq(&neighbor_edge, point) {
                break;
            }
            neighbor_edge = neighbor_edge.previous().opposite();
        }
    }

    pub fn calculate_next_event_ball_ball(
        &mut self,
        first_object_cache: &Rc<ObjectCache>,
        second_object_cache: &Rc<ObjectCache>,
    ) {
        let mut first_matrix_cache = MatrixCache::new(first_object_cache);
        let mut second_matrix_cache = MatrixCache::new(second_object_cache);

        self.event_time_out = self.max_time;

        let first_center_world = first_object_cache.world_from_object.get().translation;
        let second_center_world = second_object_cache.world_from_object.get().translation;

        let mut collision_solver = TwoPointDistanceSolver {
            first_point_object: Vec3::ZERO,
            second_point_object: Vec3::ZERO,
            normalized_direction_world_at_start: (second_center_world - first_center_world)
                .normalize(),
            ..Default::default()
        };

        collision_solver.set_max_deviation(self.max_collision_speed);
        let radius = self.target_min_distance.sum_extra_radius.get();
        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance() + radius,
            MinDistanceSettings::instance()
                .real_collision_distance
                .get()
                + radius * 0.5f32,
            self.current_time,
            self.max_time,
            [&mut first_matrix_cache, &mut second_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointPointCollision;
        }
    }

    pub fn calculate_next_event_point_edge(
        &mut self,
        point: &Rc<CompactEdge>,
        edge: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut point_matrix_cache = MatrixCache::new(&point_ledge_cache.cache_object);
        let mut edge_matrix_cache = MatrixCache::new(&edge_ledge_cache.cache_object);

        let point_core = point_ledge_cache.owner_object.physical_core.get();
        let edge_core = edge_ledge_cache.owner_object.physical_core.get();
        let sum_absolute_omega: f32 =
            point_core.absolute_omega.get() + edge_core.absolute_omega.get();

        self.event_time_out = self.max_time;

        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(point, point_ledge_cache);

        let mut collision_solver = PointEdgeCollisionSolver::default();
        let edge_start_object =
            CompactLedgeSolver::get_object_coordinates_cache(edge, edge_ledge_cache);
        let edge_end_object =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.next(), edge_ledge_cache);

        collision_solver.point_object = point_object;
        collision_solver.edge_start_object = edge_start_object;
        collision_solver.edge_direction_object = (edge_end_object - edge_start_object).normalize();
        collision_solver.set_max_deviation(self.max_collision_speed);
        let radius = self.target_min_distance.sum_extra_radius.get();
        collision_solver.plane_offset =
            0.5f32 * (self.target_min_distance.collision_distance() + radius);

        let point_world = point_ledge_cache
            .cache_object
            .world_from_object
            .get()
            .transform_point3(collision_solver.point_object);
        let edge_to_world = edge_ledge_cache.cache_object.world_from_object.get();
        let edge_start_world = edge_to_world.transform_point3(collision_solver.edge_start_object);
        let edge_direction_world =
            edge_to_world.transform_vector3(collision_solver.edge_direction_object);

        let point_to_edge_start = edge_start_world - point_world;
        let cross_product = point_to_edge_start.cross(edge_direction_world);
        collision_solver.edge_perpendicular_object =
            (edge_to_world.matrix3.transpose() * cross_product).normalize();

        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance() + radius,
            MinDistanceSettings::instance()
                .real_collision_distance
                .get()
                + radius * 0.9f32,
            self.current_time,
            self.max_time,
            [&mut point_matrix_cache, &mut edge_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointEdgeCollision;
        }

        let mut point_face_solver = PointFaceCollisionSolver::default();
        point_face_solver.set_max_deviation(self.worst_case_speed);

        point_face_solver.point_object = point_object;

        let faces: [Rc<CompactEdge>; 2] = [edge.clone(), edge.opposite()];

        let mut face_index: i32 = 0;
        while face_index <= 1 {
            let face = &faces[face_index as usize];
            let face_start_object =
                CompactLedgeSolver::get_object_coordinates_cache(face, edge_ledge_cache);
            let face_next_object =
                CompactLedgeSolver::get_object_coordinates_cache(&face.next(), edge_ledge_cache);
            let face_previous_object = CompactLedgeSolver::get_object_coordinates_cache(
                &face.previous(),
                edge_ledge_cache,
            );
            let face_edge_direction = face_next_object - face_start_object;
            let face_hesse = face_edge_direction.cross(face_previous_object - face_start_object);
            point_face_solver.hesse_of_area_object =
                face_edge_direction.cross(face_hesse).normalize();

            point_face_solver.point_of_area_object = face_start_object;

            if let Some(time) = point_face_solver.find_first_time_for_value(
                -MinDistanceSettings::instance()
                    .min_distance_change_force_distance
                    .get(),
                self.current_time,
                self.event_time_out,
                0,
                [&mut point_matrix_cache, &mut edge_matrix_cache],
                None,
            ) {
                self.event_time_out = time;
                self.event_type_out = CollisionType::PointEdgeToPointFace;
            }
            face_index += 1;
        }

        let current_distance = self.target_min_distance.length.get();
        let mut min_possible_distance =
            current_distance - self.worst_case_speed * (self.event_time_out - self.current_time);
        if min_possible_distance < NumericLimits::WORLD_RESOLUTION {
            min_possible_distance = NumericLimits::WORLD_RESOLUTION;
        }

        let point_radius_vector = point_object;
        let point_speed = point_radius_vector.length() * point_core.absolute_omega.get()
            + point_ledge_cache
                .owner_object
                .physical_core
                .get()
                .current_speed
                .get();
        let edge_speed = edge_ledge_cache
            .owner_object
            .physical_core
            .get()
            .max_surface_rotation_speed
            .get()
            * edge_core.absolute_omega.get()
            + edge_ledge_cache
                .owner_object
                .physical_core
                .get()
                .current_speed
                .get();
        let max_deviation: f32 =
            (point_speed + edge_speed) / min_possible_distance + sum_absolute_omega;

        let mut edge_edge_solver = PointEdgeToEdgeEdgeSolver {
            point_object,
            edge_start_object,
            edge_direction_object: (edge_end_object - edge_start_object).normalize(),
            ..Default::default()
        };
        edge_edge_solver.set_max_deviation(max_deviation);
        let collision_distance = self.target_min_distance.collision_distance();
        let distance: f32 = if current_distance < collision_distance {
            current_distance
        } else {
            collision_distance
        };
        let sector_change_threshold = -0.3f32
            * distance
            * (edge_ledge_cache
                .owner_object
                .physical_core
                .get()
                .inverse_object_diameter
                .get()
                * 2.0f32);

        let mut neighbor_edge = point.previous().opposite();
        loop {
            let neighbor_end_object = CompactLedgeSolver::get_object_coordinates_cache(
                &neighbor_edge.next(),
                point_ledge_cache,
            );

            edge_edge_solver.neighbor_edge_direction_object =
                (neighbor_end_object - point_object).normalize();

            if let Some(time) = edge_edge_solver.find_first_time_for_value(
                sector_change_threshold,
                self.current_time,
                self.event_time_out,
                0,
                [&mut point_matrix_cache, &mut edge_matrix_cache],
                None,
            ) {
                self.event_time_out = time;
                self.event_type_out = CollisionType::PointEdgeToEdgeEdge;
            }
            if Rc::ptr_eq(&neighbor_edge, point) {
                break;
            }
            neighbor_edge = neighbor_edge.previous().opposite();
        }
    }

    pub fn calculate_next_event_ball_edge(
        &mut self,
        edge: &Rc<CompactEdge>,
        ball_object_cache: &Rc<ObjectCache>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) {
        let mut ball_matrix_cache = MatrixCache::new(ball_object_cache);
        let mut edge_matrix_cache = MatrixCache::new(&edge_ledge_cache.cache_object);

        self.event_time_out = self.max_time;

        let ball_center_object = Vec3::ZERO;

        let mut collision_solver = PointEdgeCollisionSolver::default();
        let edge_start_object =
            CompactLedgeSolver::get_object_coordinates_cache(edge, edge_ledge_cache);
        let edge_end_object =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.next(), edge_ledge_cache);

        collision_solver.point_object = ball_center_object;
        collision_solver.edge_start_object = edge_start_object;
        collision_solver.edge_direction_object = (edge_end_object - edge_start_object).normalize();
        collision_solver.set_max_deviation(self.max_collision_speed);
        let radius = self.target_min_distance.sum_extra_radius.get();
        collision_solver.plane_offset =
            0.5f32 * (self.target_min_distance.collision_distance() + radius);

        let ball_center_world = ball_object_cache.world_from_object.get().translation;
        let edge_to_world = edge_ledge_cache.cache_object.world_from_object.get();
        let edge_start_world = edge_to_world.transform_point3(collision_solver.edge_start_object);
        let edge_direction_world =
            edge_to_world.transform_vector3(collision_solver.edge_direction_object);

        let ball_to_edge_start = edge_start_world - ball_center_world;
        let cross_product = ball_to_edge_start.cross(edge_direction_world);
        collision_solver.edge_perpendicular_object =
            (edge_to_world.matrix3.transpose() * cross_product).normalize();

        if let Some(time) = collision_solver.find_first_time_for_collision_value(
            self.target_min_distance.collision_distance() + radius,
            MinDistanceSettings::instance()
                .real_collision_distance
                .get()
                + radius * 0.9f32,
            self.current_time,
            self.max_time,
            [&mut ball_matrix_cache, &mut edge_matrix_cache],
            None,
        ) {
            self.event_time_out = time;
            self.event_type_out = CollisionType::PointEdgeCollision;
        }

        let mut point_face_solver = PointFaceCollisionSolver::default();
        point_face_solver.set_max_deviation(self.worst_case_speed);

        point_face_solver.point_object = ball_center_object;

        let faces: [Rc<CompactEdge>; 2] = [edge.clone(), edge.opposite()];

        let mut face_index: i32 = 0;
        while face_index <= 1 {
            let face = &faces[face_index as usize];
            let face_start_object =
                CompactLedgeSolver::get_object_coordinates_cache(face, edge_ledge_cache);
            let face_next_object =
                CompactLedgeSolver::get_object_coordinates_cache(&face.next(), edge_ledge_cache);
            let face_previous_object = CompactLedgeSolver::get_object_coordinates_cache(
                &face.previous(),
                edge_ledge_cache,
            );
            let face_edge_direction = face_next_object - face_start_object;
            let face_hesse = face_edge_direction.cross(face_previous_object - face_start_object);
            point_face_solver.hesse_of_area_object =
                face_edge_direction.cross(face_hesse).normalize();

            point_face_solver.point_of_area_object = face_start_object;

            if let Some(time) = point_face_solver.find_first_time_for_value(
                -MinDistanceSettings::instance()
                    .min_distance_change_force_distance
                    .get(),
                self.current_time,
                self.event_time_out,
                0,
                [&mut ball_matrix_cache, &mut edge_matrix_cache],
                None,
            ) {
                self.event_time_out = time;
                self.event_type_out = CollisionType::PointEdgeToPointFace;
            }
            face_index += 1;
        }
    }

    pub fn next_event_ball_polygon(event_solver: &mut MinDistanceEventSolver) {
        let ball_synapse: Rc<RealSynapse> = event_solver.target_min_distance.get_synapse(0);
        let polygon_synapse: Rc<RealSynapse> = event_solver.target_min_distance.get_synapse(1);

        let edge = polygon_synapse.edge();
        let ball = ball_synapse.linked_object().to_ball();
        let ball_object_cache = ball.get_cache_object();
        let polygon_ledge_cache = LedgePointCache::new(
            &polygon_synapse.linked_object().to_polygon(),
            &edge.compact_ledge(),
        );

        event_solver.event_type_out = CollisionType::None;

        match polygon_synapse.status.get() {
            SynapsePolygonStatus::Point => {
                event_solver.calculate_next_event_ball_point(
                    &ball,
                    &edge,
                    &ball_object_cache,
                    &polygon_ledge_cache,
                );
            }
            SynapsePolygonStatus::Edge => {
                event_solver.calculate_next_event_ball_edge(
                    &edge,
                    &ball_object_cache,
                    &polygon_ledge_cache,
                );
            }
            SynapsePolygonStatus::Triangle => {
                event_solver.calculate_next_event_ball_face(
                    &edge,
                    &ball_object_cache,
                    &polygon_ledge_cache,
                );
            }
            _ => unreachable!(),
        }

        ball_object_cache.remove_reference();
        polygon_ledge_cache.remove_reference();
    }

    pub fn next_event_ball_ball(event_solver: &mut MinDistanceEventSolver) {
        let first_synapse: Rc<RealSynapse> = event_solver.target_min_distance.get_synapse(0);
        let second_synapse: Rc<RealSynapse> = event_solver.target_min_distance.get_synapse(1);

        let first_ball = first_synapse.linked_object().to_ball();
        let second_ball = second_synapse.linked_object().to_ball();
        let first_object_cache = first_ball.get_cache_object();
        let second_object_cache = second_ball.get_cache_object();

        event_solver.event_type_out = CollisionType::None;

        event_solver.calculate_next_event_ball_ball(&first_object_cache, &second_object_cache);

        first_object_cache.remove_reference();
        second_object_cache.remove_reference();
    }

    pub fn next_event_polygon_polygon(event_solver: &mut MinDistanceEventSolver) {
        let first_synapse: Rc<RealSynapse> = event_solver.target_min_distance.get_sorted_synapse(0);
        let second_synapse: Rc<RealSynapse> =
            event_solver.target_min_distance.get_sorted_synapse(1);

        let first_edge = first_synapse.edge();
        let second_edge = second_synapse.edge();

        let first_ledge_cache = LedgePointCache::new(
            &first_synapse.linked_object().to_polygon(),
            &first_edge.compact_ledge(),
        );
        let second_ledge_cache = LedgePointCache::new(
            &second_synapse.linked_object().to_polygon(),
            &second_edge.compact_ledge(),
        );

        event_solver.event_type_out = CollisionType::None;

        match (first_synapse.status.get(), second_synapse.status.get()) {
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Point) => {
                event_solver.calculate_next_event_point_point(
                    &first_edge,
                    &second_edge,
                    &first_ledge_cache,
                    &second_ledge_cache,
                );
            }

            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Edge) => {
                event_solver.calculate_next_event_point_edge(
                    &first_edge,
                    &second_edge,
                    &first_ledge_cache,
                    &second_ledge_cache,
                );
            }

            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Triangle) => {
                event_solver.calculate_next_event_point_face(
                    &first_edge,
                    &second_edge,
                    &first_ledge_cache,
                    &second_ledge_cache,
                );
            }

            (SynapsePolygonStatus::Edge, SynapsePolygonStatus::Edge) => {
                event_solver.calculate_next_event_edge_edge(
                    &first_edge,
                    &second_edge,
                    &first_ledge_cache,
                    &second_ledge_cache,
                );
            }

            _ => unreachable!(),
        }

        first_ledge_cache.remove_reference();
        second_ledge_cache.remove_reference();
    }
}
