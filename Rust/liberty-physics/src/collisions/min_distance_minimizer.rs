use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

use crate::collisions::{
    BallCache, CompactEdge, CompactLedgeSolver, EdgeEdgeInput, LeaveEdgeEdgeCase, LedgePointCache,
    MinDistance, MinDistanceRecalculationType, MinDistanceSettings, MinimizerLoopEntry, Synapse,
    SynapsePolygonStatus, UnscaledEdgeEdgeResult, UnscaledQrResult, UnscaledSValueResult,
};
use crate::utility::{FixedArray2, FixedArray4, FloatMath, FloatPoint, NumericLimits, ResultCode};

thread_local! {
    static LOOP_ENTRIES: RefCell<Vec<MinimizerLoopEntry>> =
        RefCell::new(vec![MinimizerLoopEntry::default(); MinDistanceMinimizer::MAX_LOOP_ENTRIES as usize]);
}

pub struct MinDistanceMinimizer {
    pub target_min_distance: Rc<MinDistance>,
    pub steps_before_loop_check: i32,
    pub opposite_position_in_backside_space: FloatPoint,
    pub loop_entry_count: i32,
}

impl MinDistanceMinimizer {
    pub const MAX_LOOP_ENTRIES: i32 = 256;

    pub fn swap_synapses(&self) {
        let synapses_swapped = &self.target_min_distance.synapses_swapped;
        synapses_swapped.set(!synapses_swapped.get());
    }

    pub fn sort_synapses(&self, first_synapse: &Rc<Synapse>) {
        if !Rc::ptr_eq(
            first_synapse,
            &self.target_min_distance.get_sorted_synapse(0),
        ) {
            self.swap_synapses();
        }
    }

    pub fn new(min_distance: &Rc<MinDistance>) -> MinDistanceMinimizer {
        MinDistanceMinimizer {
            target_min_distance: min_distance.clone(),
            steps_before_loop_check: MinDistanceSettings::MAX_MINIMIZE_STEPS_BEFORE_LOOP_CHECK,
            opposite_position_in_backside_space: FloatPoint::default(),
            loop_entry_count: 0,
        }
    }

    pub fn minimize(&mut self) -> MinDistanceRecalculationType {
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
            | (SynapsePolygonStatus::Edge, SynapsePolygonStatus::Edge)
            | (SynapsePolygonStatus::Triangle, SynapsePolygonStatus::Triangle) => {
                Self::minimize_polygon_polygon(self)
            }
            (
                SynapsePolygonStatus::Edge | SynapsePolygonStatus::Triangle,
                SynapsePolygonStatus::Point,
            ) => Self::minimize_swapped_polygon_polygon(self),
            (
                SynapsePolygonStatus::Ball,
                SynapsePolygonStatus::Point
                | SynapsePolygonStatus::Edge
                | SynapsePolygonStatus::Triangle,
            ) => Self::minimize_ball_polygon(self),
            (SynapsePolygonStatus::Ball, SynapsePolygonStatus::Ball) => {
                Self::minimize_ball_ball(self)
            }
            _ => unreachable!(),
        }
    }

    pub fn check_for_loop(
        &mut self,
        first_status: SynapsePolygonStatus,
        first_edge: Option<&Rc<CompactEdge>>,
        second_status: SynapsePolygonStatus,
        second_edge: &Rc<CompactEdge>,
    ) -> bool {
        fn same_edge(first: Option<&Rc<CompactEdge>>, second: Option<&Rc<CompactEdge>>) -> bool {
            match (first, second) {
                (Some(first), Some(second)) => Rc::ptr_eq(first, second),
                (None, None) => true,
                _ => false,
            }
        }
        let loop_entry_count = self.loop_entry_count;
        LOOP_ENTRIES.with(|loop_entries| {
            let mut loop_entries = loop_entries.borrow_mut();
            let mut entry_index = loop_entry_count - 1;
            while entry_index >= 0 {
                let entry = &loop_entries[entry_index as usize];
                if (same_edge(entry.first_edge.as_ref(), first_edge)
                    && entry.first_status == first_status
                    && same_edge(entry.second_edge.as_ref(), Some(second_edge))
                    && entry.second_status == second_status)
                    || (same_edge(entry.first_edge.as_ref(), Some(second_edge))
                        && entry.first_status == second_status
                        && same_edge(entry.second_edge.as_ref(), first_edge)
                        && entry.second_status == first_status)
                {
                    return true;
                }
                entry_index -= 1;
            }
            if loop_entry_count >= Self::MAX_LOOP_ENTRIES {
                return true;
            }
            let entry = &mut loop_entries[loop_entry_count as usize];
            entry.first_edge = first_edge.cloned();
            entry.first_status = first_status;
            entry.second_edge = Some(second_edge.clone());
            entry.second_status = second_status;
            self.loop_entry_count += 1;
            false
        })
    }

    pub fn pierce_min_distance(&mut self) {
        let other_synapse = self.target_min_distance.get_sorted_synapse(0);
        let (piercing_synapse, _other_synapse) =
            if other_synapse.status.get() != SynapsePolygonStatus::Backside {
                (
                    self.target_min_distance.get_sorted_synapse(1),
                    other_synapse,
                )
            } else {
                (
                    other_synapse,
                    self.target_min_distance.get_sorted_synapse(1),
                )
            };

        let other_position_in_pierced_space = self.opposite_position_in_backside_space;

        let piercing_edge = piercing_synapse.edge();

        let pierced_triangle = CompactLedgeSolver::minimize_on_other_side(
            &piercing_edge,
            &other_position_in_pierced_space,
        );

        piercing_synapse.update_synapse(&pierced_triangle, SynapsePolygonStatus::Triangle);
    }

    pub fn minimize_face_face(
        &mut self,
        first_triangle: &Rc<CompactEdge>,
        second_triangle: &Rc<CompactEdge>,
        first_cache: &Rc<LedgePointCache>,
        second_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let mut min_squared_distance = NumericLimits::DOUBLE_MAX;

        let mut first_point = first_triangle.clone();
        let mut first_point_index = 0;
        while first_point_index < 3 {
            let mut second_point = second_triangle.clone();
            let mut second_point_index = 0;
            while second_point_index < 3 {
                let mut second_point_world = FloatPoint::default();
                CompactLedgeSolver::get_world_coordinates(
                    &second_point,
                    second_cache,
                    &mut second_point_world,
                );
                let mut first_point_world = FloatPoint::default();
                CompactLedgeSolver::get_world_coordinates(
                    &first_point,
                    first_cache,
                    &mut first_point_world,
                );
                let squared_distance = first_point_world.squared_distance_to(&second_point_world);
                if squared_distance < min_squared_distance {
                    first_cache
                        .synapse()
                        .update_synapse(&first_point, SynapsePolygonStatus::Point);
                    second_cache
                        .synapse()
                        .update_synapse(&second_point, SynapsePolygonStatus::Point);
                    min_squared_distance = squared_distance;
                }
                second_point = second_point.next();
                second_point_index += 1;
            }
            first_point = first_point.next();
            first_point_index += 1;
        }

        let caches: FixedArray2<Rc<LedgePointCache>> = [first_cache.clone(), second_cache.clone()];
        let partner_caches: FixedArray2<Rc<LedgePointCache>> =
            [second_cache.clone(), first_cache.clone()];
        let triangles: FixedArray2<Rc<CompactEdge>> =
            [first_triangle.clone(), second_triangle.clone()];
        let partner_triangles: FixedArray2<Rc<CompactEdge>> =
            [second_triangle.clone(), first_triangle.clone()];
        for side_index in 0..2 {
            let face = partner_triangles[side_index].clone();
            let mut face_hesse = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse(
                &face,
                &partner_caches[side_index].compact_ledge,
                &mut face_hesse,
            );

            let mut point = triangles[side_index].clone();
            let mut point_index = 0;
            while point_index < 3 {
                let mut point_in_face_space = FloatPoint::default();
                CompactLedgeSolver::calculate_position_in_other_space(
                    &point,
                    &caches[side_index],
                    &partner_caches[side_index],
                    &mut point_in_face_space,
                );
                let mut qr_result = UnscaledQrResult::default();
                CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
                    &partner_caches[side_index].compact_ledge,
                    &face,
                    &point_in_face_space,
                    &mut qr_result,
                );
                if !qr_result.is_outside() {
                    let mut squared_distance = face_hesse.get_distance(&point_in_face_space);
                    squared_distance *= squared_distance;
                    if squared_distance * (1.0 + NumericLimits::DOUBLE_RESOLUTION)
                        < min_squared_distance
                    {
                        caches[side_index]
                            .synapse()
                            .update_synapse(&point, SynapsePolygonStatus::Point);
                        partner_caches[side_index]
                            .synapse()
                            .update_synapse(&face, SynapsePolygonStatus::Triangle);
                        min_squared_distance = squared_distance;
                    }
                }
                point = point.next();
                point_index += 1;
            }
        }

        for side_index in 0..2 {
            let mut point = partner_triangles[side_index].clone();
            let mut point_index = 0;
            while point_index < 3 {
                let mut point_in_edge_space = FloatPoint::default();
                CompactLedgeSolver::calculate_position_in_other_space(
                    &point,
                    &partner_caches[side_index],
                    &caches[side_index],
                    &mut point_in_edge_space,
                );

                let mut edge = triangles[side_index].clone();
                let mut edge_index = 0;
                while edge_index < 3 {
                    let mut s_value_result = UnscaledSValueResult::default();
                    CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
                        &caches[side_index].compact_ledge,
                        &edge,
                        &point_in_edge_space,
                        &mut s_value_result,
                    );
                    if !s_value_result.is_outside() {
                        let squared_distance =
                            CompactLedgeSolver::calculate_edge_point_squared_distance(
                                &caches[side_index].compact_ledge,
                                &edge,
                                &point_in_edge_space,
                            );
                        if squared_distance * (1.0 + NumericLimits::DOUBLE_RESOLUTION)
                            < min_squared_distance
                        {
                            caches[side_index]
                                .synapse()
                                .update_synapse(&edge, SynapsePolygonStatus::Edge);
                            partner_caches[side_index]
                                .synapse()
                                .update_synapse(&point, SynapsePolygonStatus::Point);
                            min_squared_distance = squared_distance;
                        }
                    }
                    edge = edge.next();
                    edge_index += 1;
                }
                point = point.next();
                point_index += 1;
            }
        }
        let mut first_edge = first_triangle.clone();
        let mut first_edge_index = 0;
        while first_edge_index < 3 {
            let mut second_edge = second_triangle.clone();
            let mut second_edge_index = 0;
            while second_edge_index < 3 {
                let edge_edge_input =
                    EdgeEdgeInput::new(&first_edge, &second_edge, first_cache, second_cache);
                let mut edge_edge_result = UnscaledEdgeEdgeResult::default();
                CompactLedgeSolver::calculate_unscaled_edge_edge_values(
                    &edge_edge_input,
                    &mut edge_edge_result,
                );
                if !edge_edge_result.is_outside_first_edge()
                    && !edge_edge_result.is_outside_second_edge()
                {
                    let squared_distance = edge_edge_input.calculate_squared_distance();
                    if squared_distance * (1.0 + NumericLimits::DOUBLE_RESOLUTION)
                        < min_squared_distance
                    {
                        first_cache
                            .synapse()
                            .update_synapse(&first_edge, SynapsePolygonStatus::Edge);
                        second_cache
                            .synapse()
                            .update_synapse(&second_edge, SynapsePolygonStatus::Edge);
                        min_squared_distance = squared_distance;
                    }
                }
                second_edge = second_edge.next();
                second_edge_index += 1;
            }
            first_edge = first_edge.next();
            first_edge_index += 1;
        }

        let mut first_synapse = first_cache.synapse();
        let mut second_synapse = second_cache.synapse();

        let mut ordered_first_cache = first_cache.clone();
        let mut ordered_second_cache = second_cache.clone();

        if (second_synapse.status.get() == SynapsePolygonStatus::Point)
            && (first_synapse.status.get() != SynapsePolygonStatus::Point)
        {
            std::mem::swap(&mut first_synapse, &mut second_synapse);
            ordered_first_cache = second_cache.clone();
            ordered_second_cache = first_cache.clone();
        }

        self.sort_synapses(&ordered_first_cache.synapse());

        let first_synapse_edge = first_synapse.edge();
        let second_synapse_edge = second_synapse.edge();

        match (first_synapse.status.get(), second_synapse.status.get()) {
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Point) => self
                .minimize_point_point(
                    &first_synapse_edge,
                    &second_synapse_edge,
                    &ordered_first_cache,
                    &ordered_second_cache,
                ),
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Edge) => self.minimize_point_edge(
                &first_synapse_edge,
                &second_synapse_edge,
                &ordered_first_cache,
                &ordered_second_cache,
            ),
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Triangle) => self
                .minimize_point_face(
                    &first_synapse_edge,
                    &second_synapse_edge,
                    &ordered_first_cache,
                    &ordered_second_cache,
                ),
            (SynapsePolygonStatus::Edge, SynapsePolygonStatus::Edge) => self.minimize_edge_edge(
                &first_synapse_edge,
                &second_synapse_edge,
                &ordered_first_cache,
                &ordered_second_cache,
            ),
            _ => unreachable!(),
        }
    }

    pub fn minimize_polygon_polygon(
        minimizer: &mut MinDistanceMinimizer,
    ) -> MinDistanceRecalculationType {
        let first_synapse = minimizer.target_min_distance.get_sorted_synapse(0);
        let second_synapse = minimizer.target_min_distance.get_sorted_synapse(1);

        let first_polygon = first_synapse.linked_object().to_polygon();
        let second_polygon = second_synapse.linked_object().to_polygon();

        let first_edge = first_synapse.edge();
        let second_edge = second_synapse.edge();

        let first_cache = LedgePointCache::new(&first_polygon, &first_edge.compact_ledge());
        let second_cache = LedgePointCache::new(&second_polygon, &second_edge.compact_ledge());

        first_cache.set_synapse(first_synapse.clone());
        second_cache.set_synapse(second_synapse.clone());

        let result = match (first_synapse.status.get(), second_synapse.status.get()) {
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Point) => minimizer
                .minimize_point_point(&first_edge, &second_edge, &first_cache, &second_cache),
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Edge) => minimizer
                .minimize_point_edge(&first_edge, &second_edge, &first_cache, &second_cache),
            (SynapsePolygonStatus::Point, SynapsePolygonStatus::Triangle) => minimizer
                .minimize_point_face(&first_edge, &second_edge, &first_cache, &second_cache),
            (SynapsePolygonStatus::Edge, SynapsePolygonStatus::Edge) => {
                minimizer.minimize_edge_edge(&first_edge, &second_edge, &first_cache, &second_cache)
            }
            _ => {
                minimizer.minimize_face_face(&first_edge, &second_edge, &first_cache, &second_cache)
            }
        };

        first_cache.remove_reference();
        second_cache.remove_reference();

        result
    }

    pub fn minimize_ball_polygon(
        minimizer: &mut MinDistanceMinimizer,
    ) -> MinDistanceRecalculationType {
        let ball_synapse = minimizer.target_min_distance.get_synapse(0);
        let ball = ball_synapse.linked_object().to_ball();
        let ball_cache = BallCache {
            cache_object: ball.get_cache_object(),
        };

        let polygon_synapse = minimizer.target_min_distance.get_synapse(1);
        let polygon = polygon_synapse.linked_object().to_polygon();
        let polygon_edge = polygon_synapse.edge();

        let polygon_cache = LedgePointCache::new(&polygon, &polygon_edge.compact_ledge());
        polygon_cache.set_synapse(polygon_synapse.clone());

        let result = match polygon_synapse.status.get() {
            SynapsePolygonStatus::Point => {
                minimizer.minimize_ball_point(&ball_cache, &polygon_edge, &polygon_cache)
            }
            SynapsePolygonStatus::Edge => {
                minimizer.minimize_ball_edge(&ball_cache, &polygon_edge, &polygon_cache)
            }
            SynapsePolygonStatus::Triangle => {
                minimizer.minimize_ball_face(&ball_cache, &polygon_edge, &polygon_cache)
            }
            _ => unreachable!(),
        };
        polygon_cache.remove_reference();
        ball_cache.cache_object.remove_reference();

        result
    }

    pub fn minimize_swapped_polygon_polygon(
        minimizer: &mut MinDistanceMinimizer,
    ) -> MinDistanceRecalculationType {
        minimizer.swap_synapses();
        Self::minimize_polygon_polygon(minimizer)
    }

    pub fn minimize_ball_ball(
        minimizer: &mut MinDistanceMinimizer,
    ) -> MinDistanceRecalculationType {
        let first_synapse = minimizer.target_min_distance.get_synapse(0);
        let first_ball = first_synapse.linked_object().to_ball();
        let first_cache = first_ball.get_cache_object();

        let second_synapse = minimizer.target_min_distance.get_synapse(1);
        let second_ball = second_synapse.linked_object().to_ball();
        let second_cache = second_ball.get_cache_object();

        let first_position = first_cache.world_from_object.get().translation;
        let second_position = second_cache.world_from_object.get().translation;

        let target_min_distance = &minimizer.target_min_distance;
        let mut contact_plane = target_min_distance.contact_plane.get();
        contact_plane.subtract(&first_position, &second_position);
        target_min_distance.contact_plane.set(contact_plane);
        let squared_length = target_min_distance.contact_plane.get().squared_length();
        let inverse_length = if squared_length.abs() > NumericLimits::DOUBLE_EPSILON {
            FloatMath::inverse_sqrt(squared_length)
        } else {
            1.0
        };
        target_min_distance
            .length
            .set(squared_length * inverse_length - target_min_distance.sum_extra_radius.get());
        let mut contact_plane = target_min_distance.contact_plane.get();
        contact_plane.multiply(inverse_length);
        target_min_distance.contact_plane.set(contact_plane);

        let center_difference = first_cache.core_position.get() - second_cache.core_position.get();
        target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&target_min_distance.contact_plane.get()));

        first_cache.remove_reference();
        second_cache.remove_reference();
        MinDistanceRecalculationType::Success
    }

    pub fn minimize_point_face(
        &mut self,
        point: &Rc<CompactEdge>,
        face: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        face_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let mut point_in_face_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            point,
            point_ledge_cache,
            face_ledge_cache,
            &mut point_in_face_space,
        );

        let mut qr_values = UnscaledQrResult::default();
        let compact_ledge = face_ledge_cache.compact_ledge.clone();
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &compact_ledge,
            face,
            &point_in_face_space,
            &mut qr_values,
        );

        if !qr_values.is_outside() {
            return self.minimize_leave_point_face(
                point,
                &point_in_face_space,
                face,
                point_ledge_cache,
                face_ledge_cache,
            );
        }

        let mut smallest_squared_distance = NumericLimits::DOUBLE_MAX;
        let mut nearest_edge: Option<Rc<CompactEdge>> = None;
        let mut edge = face.clone();
        let mut edge_index = 0;
        while edge_index < 3 {
            let squared_distance = CompactLedgeSolver::calculate_point_edge_squared_distance(
                &point_in_face_space,
                &face_ledge_cache.compact_ledge,
                &edge,
            );
            if squared_distance < smallest_squared_distance {
                smallest_squared_distance = squared_distance;
                nearest_edge = Some(edge.clone());
            }
            edge = edge.next();
            edge_index += 1;
        }
        debug_assert!(nearest_edge.is_some());
        let nearest_edge = nearest_edge.unwrap();
        self.minimize_point_edge(point, &nearest_edge, point_ledge_cache, face_ledge_cache)
    }

    pub fn minimize_ball_face(
        &mut self,
        ball_cache: &BallCache,
        face: &Rc<CompactEdge>,
        face_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let mut ball_center_in_face_space = FloatPoint::default();
        let ball_center_world = ball_cache.cache_object.world_from_object.get().translation;
        face_ledge_cache
            .cache_object
            .transform_position_to_object_coords(
                &ball_center_world,
                &mut ball_center_in_face_space,
            );

        let mut qr_values = UnscaledQrResult::default();
        let compact_ledge = face_ledge_cache.compact_ledge.clone();
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &compact_ledge,
            face,
            &ball_center_in_face_space,
            &mut qr_values,
        );

        if !qr_values.is_outside() {
            let face_point_object =
                CompactLedgeSolver::get_object_coordinates_cache(face, face_ledge_cache);

            let mut face_hesse_object = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                face,
                &face_ledge_cache.compact_ledge,
                &mut face_hesse_object,
            );
            face_hesse_object.normalize();
            let mut contact_plane = FloatPoint::default();
            face_ledge_cache
                .cache_object
                .transform_vector_to_world_coords(&face_hesse_object, &mut contact_plane);
            let mut target_contact_plane = self.target_min_distance.contact_plane.get();
            target_contact_plane.set(&contact_plane);
            self.target_min_distance
                .contact_plane
                .set(target_contact_plane);

            let distance_plus_radius = ball_center_in_face_space.dot_product(&face_hesse_object)
                - face_hesse_object.dot_product(&face_point_object);
            face_ledge_cache
                .synapse()
                .update_synapse(face, SynapsePolygonStatus::Triangle);
            if distance_plus_radius < 0.0 {
                face_ledge_cache
                    .synapse()
                    .update_synapse(face, SynapsePolygonStatus::Backside);
                self.opposite_position_in_backside_space
                    .set(&ball_center_in_face_space);
                return MinDistanceRecalculationType::Backside;
            }
            self.target_min_distance
                .length
                .set(distance_plus_radius - self.target_min_distance.sum_extra_radius.get());

            let center_difference = ball_cache.cache_object.core_position.get()
                - face_ledge_cache.cache_object.core_position.get();
            self.target_min_distance
                .contact_dot_center_difference
                .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));
            return MinDistanceRecalculationType::Success;
        }

        let mut smallest_squared_distance = NumericLimits::DOUBLE_MAX;
        let mut nearest_edge: Option<Rc<CompactEdge>> = None;
        let mut edge = face.clone();
        let mut edge_index = 0;
        while edge_index < 3 {
            let squared_distance = CompactLedgeSolver::calculate_point_edge_squared_distance(
                &ball_center_in_face_space,
                &face_ledge_cache.compact_ledge,
                &edge,
            );
            if squared_distance < smallest_squared_distance {
                smallest_squared_distance = squared_distance;
                nearest_edge = Some(edge.clone());
            }
            edge = edge.next();
            edge_index += 1;
        }
        debug_assert!(nearest_edge.is_some());
        let nearest_edge = nearest_edge.unwrap();
        self.minimize_ball_edge(ball_cache, &nearest_edge, face_ledge_cache)
    }

    pub fn minimize_leave_point_face(
        &mut self,
        point: &Rc<CompactEdge>,
        point_in_face_space: &FloatPoint,
        face: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        face_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Point,
                Some(point),
                SynapsePolygonStatus::Triangle,
                face,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let mut hesse_in_point_space = FloatPoint::default();

        let back_side_check_distance = 0.0f32;
        let mut face_hesse_in_face_space = FloatPoint::default();
        CompactLedgeSolver::calculate_object_hesse_not_normalized(
            face,
            &face_ledge_cache.compact_ledge,
            &mut face_hesse_in_face_space,
        );
        face_hesse_in_face_space.normalize();
        let mut face_hesse_world = FloatPoint::default();
        face_ledge_cache
            .cache_object
            .transform_vector_to_world_coords(&face_hesse_in_face_space, &mut face_hesse_world);
        point_ledge_cache
            .cache_object
            .transform_vector_to_object_coords(&face_hesse_world, &mut hesse_in_point_space);

        let face_point_in_face_space =
            CompactLedgeSolver::get_object_coordinates_cache(face, face_ledge_cache);
        self.target_min_distance.length.set(
            face_hesse_in_face_space.dot_product(point_in_face_space)
                - face_hesse_in_face_space.dot_product(&face_point_in_face_space),
        );
        let mut contact_plane = self.target_min_distance.contact_plane.get();
        contact_plane.set(&face_hesse_world);
        self.target_min_distance.contact_plane.set(contact_plane);

        if self.target_min_distance.length.get() < back_side_check_distance {
            hesse_in_point_space.multiply(-1.0);
        }

        self.target_min_distance.length.set(
            self.target_min_distance.length.get() - self.target_min_distance.sum_extra_radius.get(),
        );

        let center_difference = point_ledge_cache.cache_object.core_position.get()
            - face_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));

        let mut min_gradient = 0.0f32;
        let mut nearer_neighbor_edge: Option<Rc<CompactEdge>> = None;
        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(point, point_ledge_cache);

        let previous_edge = point.previous();
        let mut neighbor_edge = previous_edge.opposite().previous();

        loop {
            let neighbor_point_object =
                CompactLedgeSolver::get_object_coordinates_cache(&neighbor_edge, point_ledge_cache);
            let mut neighbor_direction = FloatPoint::default();

            neighbor_direction.subtract(&neighbor_point_object, &point_object);
            let mut gradient = hesse_in_point_space.dot_product(&neighbor_direction);
            if gradient < 0.0 {
                let squared_edge_length = neighbor_direction.squared_length();
                gradient *= FloatMath::inverse_sqrt(squared_edge_length);
                if gradient < min_gradient {
                    nearer_neighbor_edge = Some(neighbor_edge.clone());
                    min_gradient = gradient;
                }
            }
            if Rc::ptr_eq(&neighbor_edge, &previous_edge) {
                break;
            }
            neighbor_edge = neighbor_edge.opposite().previous();
        }
        let Some(nearer_neighbor_edge) = nearer_neighbor_edge else {
            point_ledge_cache
                .synapse()
                .update_synapse(point, SynapsePolygonStatus::Point);
            face_ledge_cache
                .synapse()
                .update_synapse(face, SynapsePolygonStatus::Triangle);

            if self.target_min_distance.length.get()
                + self.target_min_distance.sum_extra_radius.get()
                < back_side_check_distance
            {
                self.opposite_position_in_backside_space
                    .set(point_in_face_space);
                face_ledge_cache
                    .synapse()
                    .update_synapse(face, SynapsePolygonStatus::Backside);
                return MinDistanceRecalculationType::Backside;
            }
            return MinDistanceRecalculationType::Success;
        };

        let nearer_point = nearer_neighbor_edge.clone();

        let mut qr_values = UnscaledQrResult::default();
        let mut nearer_point_in_face_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            &nearer_point,
            point_ledge_cache,
            face_ledge_cache,
            &mut nearer_point_in_face_space,
        );
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &face.compact_ledge(),
            face,
            &nearer_point_in_face_space,
            &mut qr_values,
        );

        if !qr_values.is_outside() {
            return self.minimize_leave_point_face(
                &nearer_point,
                &nearer_point_in_face_space,
                face,
                point_ledge_cache,
                face_ledge_cache,
            );
        }

        let mut violated_qr_count = 0;
        for &check in &qr_values.checks[..3] {
            if check >= 0.0 {
                continue;
            }
            violated_qr_count += 1;
        }

        if violated_qr_count == 1 {
            let mut face_edge = face.clone();
            let mut edge_index = 0;
            while edge_index < 3 {
                if qr_values.checks[edge_index as usize]
                    .partial_cmp(&0.0)
                    .is_none_or(Ordering::is_lt)
                {
                    return self.minimize_edge_edge(
                        &nearer_neighbor_edge,
                        &face_edge,
                        point_ledge_cache,
                        face_ledge_cache,
                    );
                }
                face_edge = face_edge.next();
                edge_index += 1;
            }
        }

        let mut best_edge: Option<Rc<CompactEdge>> = None;
        let mut best_squared_length = NumericLimits::DOUBLE_MAX;
        let mut face_edge = face.clone();
        let mut edge_index = 0;
        while edge_index < 3 {
            if qr_values.checks[edge_index as usize].partial_cmp(&0.0) != Some(Ordering::Greater) {
                let squared_length = CompactLedgeSolver::calculate_edge_edge_squared_distance(
                    &nearer_neighbor_edge,
                    &face_edge,
                    point_ledge_cache,
                    face_ledge_cache,
                );
                if squared_length < best_squared_length {
                    best_squared_length = squared_length;
                    best_edge = Some(face_edge.clone());
                }
            }
            face_edge = face_edge.next();
            edge_index += 1;
        }
        debug_assert!(best_edge.is_some());
        let best_edge = best_edge.unwrap();
        self.minimize_edge_edge(
            &nearer_neighbor_edge,
            &best_edge,
            point_ledge_cache,
            face_ledge_cache,
        )
    }

    pub fn minimize_edge_edge(
        &mut self,
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        first_ledge_cache: &Rc<LedgePointCache>,
        second_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let edge_edge_input = EdgeEdgeInput::new(
            first_edge,
            second_edge,
            first_ledge_cache,
            second_ledge_cache,
        );
        let mut edge_edge_result = UnscaledEdgeEdgeResult::default();
        CompactLedgeSolver::calculate_unscaled_edge_edge_values(
            &edge_edge_input,
            &mut edge_edge_result,
        );

        if !edge_edge_result.is_outside_second_edge() {
            if edge_edge_result.first_edge_checks[0] < 0.0 {
                return self.minimize_point_edge(
                    first_edge,
                    second_edge,
                    first_ledge_cache,
                    second_ledge_cache,
                );
            }
            if edge_edge_result.first_edge_checks[1] < 0.0 {
                return self.minimize_point_edge(
                    &first_edge.next(),
                    second_edge,
                    first_ledge_cache,
                    second_ledge_cache,
                );
            }
            return self.minimize_leave_edge_edge(
                first_edge,
                second_edge,
                &edge_edge_input,
                &edge_edge_result,
                first_ledge_cache,
                second_ledge_cache,
            );
        }

        if !edge_edge_result.is_outside_first_edge() {
            self.sort_synapses(&second_ledge_cache.synapse());

            if edge_edge_result.second_edge_checks[0] < 0.0 {
                return self.minimize_point_edge(
                    second_edge,
                    first_edge,
                    second_ledge_cache,
                    first_ledge_cache,
                );
            } else {
                return self.minimize_point_edge(
                    &second_edge.next(),
                    first_edge,
                    second_ledge_cache,
                    first_ledge_cache,
                );
            }
        }

        let first_near_point;
        let second_near_point;
        let second_far_point;
        let first_far_point;

        if edge_edge_result.first_edge_checks[0] < edge_edge_result.first_edge_checks[1] {
            first_near_point = first_edge.clone();
            first_far_point = first_edge.next();
        } else {
            first_near_point = first_edge.next();
            first_far_point = first_edge.clone();
        }
        if edge_edge_result.second_edge_checks[0] < edge_edge_result.second_edge_checks[1] {
            second_near_point = second_edge.clone();
            second_far_point = second_edge.next();
        } else {
            second_near_point = second_edge.next();
            second_far_point = second_edge.clone();
        }

        let mut first_near_point_in_second_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            &first_near_point,
            first_ledge_cache,
            second_ledge_cache,
            &mut first_near_point_in_second_space,
        );
        let mut first_near_point_s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &second_ledge_cache.compact_ledge,
            second_edge,
            &first_near_point_in_second_space,
            &mut first_near_point_s_values,
        );

        if !first_near_point_s_values.is_outside() {
            return self.minimize_point_edge(
                &first_near_point,
                second_edge,
                first_ledge_cache,
                second_ledge_cache,
            );
        }

        let mut second_near_point_in_first_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            &second_near_point,
            second_ledge_cache,
            first_ledge_cache,
            &mut second_near_point_in_first_space,
        );
        let mut second_near_point_s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &first_ledge_cache.compact_ledge,
            first_edge,
            &second_near_point_in_first_space,
            &mut second_near_point_s_values,
        );

        if !second_near_point_s_values.is_outside() {
            self.sort_synapses(&second_ledge_cache.synapse());
            return self.minimize_point_edge(
                &second_near_point,
                first_edge,
                second_ledge_cache,
                first_ledge_cache,
            );
        }

        if first_near_point_s_values.checks[0] * edge_edge_result.second_edge_checks[0] < 0.0 {
            return self.minimize_point_point(
                &first_near_point,
                &second_far_point,
                first_ledge_cache,
                second_ledge_cache,
            );
        }

        if second_near_point_s_values.checks[0] * edge_edge_result.first_edge_checks[0] < 0.0 {
            self.sort_synapses(&second_ledge_cache.synapse());
            return self.minimize_point_point(
                &second_near_point,
                &first_far_point,
                second_ledge_cache,
                first_ledge_cache,
            );
        }

        self.minimize_point_point(
            &first_near_point,
            &second_near_point,
            first_ledge_cache,
            second_ledge_cache,
        )
    }

    pub fn minimize_leave_edge_edge(
        &mut self,
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        edge_edge_input: &EdgeEdgeInput,
        edge_edge_result: &UnscaledEdgeEdgeResult,
        first_ledge_cache: &Rc<LedgePointCache>,
        second_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Edge,
                Some(first_edge),
                SynapsePolygonStatus::Edge,
                second_edge,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let mut normal_in_first_space = FloatPoint::default();
        let mut normal_in_second_space = FloatPoint::default();
        let mut normal_world = FloatPoint::default();

        let edge_start_difference = edge_edge_input.second_edge_points[0]
            - edge_edge_input.first_edge_points_in_second_space[0];

        let unscaled_distance =
            edge_start_difference.dot_product(&edge_edge_input.edge_directions_cross_product);
        let squared_normal_length = edge_edge_input
            .edge_directions_cross_product
            .squared_length();

        let side = (unscaled_distance.to_bits() >> 31) as i32;

        let inverse_normal_length = FloatMath::inverse_sqrt(squared_normal_length);

        normal_in_second_space.set(&edge_edge_input.edge_directions_cross_product);

        second_ledge_cache
            .cache_object
            .transform_vector_to_world_coords(&normal_in_second_space, &mut normal_world);
        first_ledge_cache
            .cache_object
            .transform_vector_to_object_coords(&normal_world, &mut normal_in_first_space);

        self.target_min_distance
            .length
            .set((unscaled_distance * inverse_normal_length).abs());
        self.target_min_distance.length.set(
            self.target_min_distance.length.get() - self.target_min_distance.sum_extra_radius.get(),
        );
        let mut contact_plane = self.target_min_distance.contact_plane.get();
        contact_plane.set_multiple(
            &normal_world,
            (side as f32 - 0.5) * 2.0 * inverse_normal_length,
        );
        self.target_min_distance.contact_plane.set(contact_plane);

        let center_difference = first_ledge_cache.cache_object.core_position.get()
            - second_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));

        let mut reverse_side_check: FixedArray4<bool> = [false; 4];
        let mut cases: FixedArray4<LeaveEdgeEdgeCase> = Default::default();
        let mut second_points_in_first_space: FixedArray2<FloatPoint> = Default::default();
        CompactLedgeSolver::transform_position_to_other_space(
            &edge_edge_input.second_edge_points[0],
            second_ledge_cache,
            first_ledge_cache,
            &mut second_points_in_first_space[0],
        );
        CompactLedgeSolver::transform_position_to_other_space(
            &edge_edge_input.second_edge_points[1],
            second_ledge_cache,
            first_ledge_cache,
            &mut second_points_in_first_space[1],
        );
        cases[0].face = Some(first_edge.opposite());
        cases[0].point = Some(edge_edge_input.second_edge.clone());
        cases[0].point_in_face_space = second_points_in_first_space[0];
        cases[0].face_cache = Some(first_ledge_cache.clone());
        cases[0].point_cache = Some(second_ledge_cache.clone());
        cases[0].normal_in_face_space = normal_in_first_space;

        cases[1].face = Some(first_edge.clone());
        cases[1].point = Some(edge_edge_input.second_edge.opposite());
        cases[1].point_in_face_space = second_points_in_first_space[1];
        cases[1].face_cache = Some(first_ledge_cache.clone());
        cases[1].point_cache = Some(second_ledge_cache.clone());
        cases[1].normal_in_face_space = normal_in_first_space;

        cases[2].face = Some(second_edge.opposite());
        cases[2].point = Some(edge_edge_input.first_edge.clone());
        cases[2].point_in_face_space = edge_edge_input.first_edge_points_in_second_space[0];
        cases[2].face_cache = Some(second_ledge_cache.clone());
        cases[2].point_cache = Some(first_ledge_cache.clone());
        cases[2].normal_in_face_space = normal_in_second_space;

        cases[3].face = Some(second_edge.clone());
        cases[3].point = Some(edge_edge_input.first_edge.opposite());
        cases[3].point_in_face_space = edge_edge_input.first_edge_points_in_second_space[1];
        cases[3].face_cache = Some(second_ledge_cache.clone());
        cases[3].point_cache = Some(first_ledge_cache.clone());
        cases[3].normal_in_face_space = normal_in_second_space;
        for case_index in 0..=3i32 {
            let leave_case = &mut cases[case_index as usize];
            let face = leave_case.face.clone().unwrap();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                &face,
                &face.compact_ledge(),
                &mut leave_case.hesse_in_face_space,
            );
            let side_check_distance = leave_case
                .normal_in_face_space
                .dot_product(&leave_case.hesse_in_face_space);
            let mut reverse = (side_check_distance.to_bits() >> 31) as i32;
            reverse ^= (case_index >> 1) ^ side;
            reverse_side_check[case_index as usize] = reverse != 0;
        }

        let mut min_gradient = -NumericLimits::DOUBLE_RESOLUTION * 4.0;
        let mut best_edge: Option<Rc<CompactEdge>> = None;
        let mut best_face: Option<Rc<CompactEdge>> = None;
        let mut best_edge_cache: Option<Rc<LedgePointCache>> = None;
        let mut best_face_cache: Option<Rc<LedgePointCache>> = None;
        let mut best_qr_values = UnscaledQrResult::default();
        for case_index in 0..=3i32 {
            let face_case = &cases[case_index as usize];
            let edge_case = &cases[((case_index ^ side)
                ^ (if reverse_side_check[case_index as usize] {
                    1
                } else {
                    0
                })) as usize];
            let mut edge_direction_in_face_space = FloatPoint::default();
            let edge_start_case = &cases[(case_index ^ side) as usize];
            let edge_end_case = &cases[(1 ^ (case_index ^ side)) as usize];

            edge_direction_in_face_space.subtract(
                &edge_start_case.point_in_face_space,
                &edge_end_case.point_in_face_space,
            );
            let height_delta =
                edge_direction_in_face_space.dot_product(&face_case.hesse_in_face_space);

            if height_delta >= 0.0 {
                continue;
            }

            let inverse_hesse_length =
                FloatMath::inverse_sqrt(face_case.hesse_in_face_space.squared_length());
            let mut gradient = height_delta
                * FloatMath::inverse_sqrt(edge_direction_in_face_space.squared_length());
            gradient *= inverse_hesse_length;
            if gradient < min_gradient {
                let mut qr_values = UnscaledQrResult::default();
                let face_case_face = face_case.face.clone().unwrap();
                let face_case_face_cache = face_case.face_cache.clone().unwrap();
                CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
                    &face_case_face_cache.compact_ledge,
                    &face_case_face,
                    &edge_case.point_in_face_space,
                    &mut qr_values,
                );

                if qr_values.checks[0] > 0.0 {
                    min_gradient = gradient;
                    best_edge = edge_case.point.clone();
                    best_edge_cache = edge_case.point_cache.clone();
                    best_face = Some(face_case_face);
                    best_face_cache = Some(face_case_face_cache);
                    best_qr_values = qr_values;
                }
            }
        }
        let Some(best_edge) = best_edge else {
            first_ledge_cache
                .synapse()
                .update_synapse(first_edge, SynapsePolygonStatus::Edge);
            second_ledge_cache
                .synapse()
                .update_synapse(second_edge, SynapsePolygonStatus::Edge);

            if reverse_side_check[0] && reverse_side_check[1] {
                first_ledge_cache
                    .synapse()
                    .update_synapse(first_edge, SynapsePolygonStatus::Backside);
                second_ledge_cache
                    .synapse()
                    .update_synapse(second_edge, SynapsePolygonStatus::Triangle);
                let second_s_value = edge_edge_result.second_edge_checks[0]
                    / (edge_edge_result.second_edge_checks[0]
                        + edge_edge_result.second_edge_checks[1]);
                self.opposite_position_in_backside_space.set_interpolate(
                    &second_points_in_first_space[0],
                    &second_points_in_first_space[1],
                    second_s_value,
                );
                return MinDistanceRecalculationType::Backside;
            }
            if reverse_side_check[2] && reverse_side_check[3] {
                first_ledge_cache
                    .synapse()
                    .update_synapse(first_edge, SynapsePolygonStatus::Triangle);
                let first_s_value = edge_edge_result.first_edge_checks[0]
                    / (edge_edge_result.first_edge_checks[0]
                        + edge_edge_result.first_edge_checks[1]);
                self.opposite_position_in_backside_space.set_interpolate(
                    &edge_edge_input.first_edge_points_in_second_space[0],
                    &edge_edge_input.first_edge_points_in_second_space[1],
                    first_s_value,
                );
                second_ledge_cache
                    .synapse()
                    .update_synapse(second_edge, SynapsePolygonStatus::Backside);
                return MinDistanceRecalculationType::Backside;
            }
            return MinDistanceRecalculationType::Success;
        };

        debug_assert!(
            best_edge_cache.is_some() && best_face.is_some() && best_face_cache.is_some()
        );
        let best_edge_cache = best_edge_cache.unwrap();
        let best_face = best_face.unwrap();
        let best_face_cache = best_face_cache.unwrap();
        self.sort_synapses(&best_edge_cache.synapse());

        if !best_qr_values.is_outside() {
            let mut best_edge_in_face_space = FloatPoint::default();
            CompactLedgeSolver::calculate_position_in_other_space(
                &best_edge,
                &best_edge_cache,
                &best_face_cache,
                &mut best_edge_in_face_space,
            );
            return self.minimize_leave_point_face(
                &best_edge,
                &best_edge_in_face_space,
                &best_face,
                &best_edge_cache,
                &best_face_cache,
            );
        }

        if best_qr_values.checks[2] >= 0.0 {
            return self.minimize_edge_edge(
                &best_edge,
                &best_face.next(),
                &best_edge_cache,
                &best_face_cache,
            );
        }

        if best_qr_values.checks[1] >= 0.0 {
            return self.minimize_edge_edge(
                &best_edge,
                &best_face.previous(),
                &best_edge_cache,
                &best_face_cache,
            );
        }

        let squared_distance_next = CompactLedgeSolver::calculate_edge_edge_squared_distance(
            &best_edge,
            &best_face.next(),
            &best_edge_cache,
            &best_face_cache,
        );
        let squared_distance_previous = CompactLedgeSolver::calculate_edge_edge_squared_distance(
            &best_edge,
            &best_face.previous().opposite(),
            &best_edge_cache,
            &best_face_cache,
        );

        if squared_distance_next > squared_distance_previous {
            self.minimize_edge_edge(
                &best_edge,
                &best_face.previous(),
                &best_edge_cache,
                &best_face_cache,
            )
        } else {
            self.minimize_edge_edge(
                &best_edge,
                &best_face.next(),
                &best_edge_cache,
                &best_face_cache,
            )
        }
    }

    pub fn minimize_ball_point(
        &mut self,
        ball_cache: &BallCache,
        point: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Ball,
                None,
                SynapsePolygonStatus::Point,
                point,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let mut ball_center_in_point_space = FloatPoint::default();

        let mut point_world = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(point, point_ledge_cache, &mut point_world);
        let ball_center_world = ball_cache.cache_object.world_from_object.get().translation;
        point_ledge_cache
            .cache_object
            .transform_position_to_object_coords(
                &ball_center_world,
                &mut ball_center_in_point_space,
            );

        let mut contact_plane = ball_center_world - point_world;
        let distance_plus_radius = contact_plane.get_length_and_normalize();
        let mut target_contact_plane = self.target_min_distance.contact_plane.get();
        target_contact_plane.set(&contact_plane);
        self.target_min_distance
            .contact_plane
            .set(target_contact_plane);

        self.target_min_distance
            .length
            .set(distance_plus_radius - self.target_min_distance.sum_extra_radius.get());

        let center_difference = ball_cache.cache_object.core_position.get()
            - point_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));
        let mut max_gradient = 0.0f32;

        let mut best_edge: Option<Rc<CompactEdge>> = None;

        let mut vertex_edge = point.clone();
        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(&vertex_edge, point_ledge_cache);

        let point_to_ball_center = ball_center_in_point_space - point_object;

        let point_projection = point_to_ball_center.dot_product(&point_object);

        vertex_edge = vertex_edge.previous();
        let mut neighbor_edge = vertex_edge.opposite().previous();

        loop {
            let neighbor_point_object =
                CompactLedgeSolver::get_object_coordinates_cache(&neighbor_edge, point_ledge_cache);
            let mut gradient =
                point_to_ball_center.dot_product(&neighbor_point_object) - point_projection;
            if gradient > 0.0 {
                let inverse_length = FloatMath::inverse_sqrt(
                    neighbor_point_object.squared_distance_to(&point_object),
                );
                gradient *= inverse_length;
                if gradient > max_gradient {
                    max_gradient = gradient;
                    best_edge = Some(neighbor_edge.clone());
                }
            }
            if Rc::ptr_eq(&neighbor_edge, &vertex_edge) {
                break;
            }
            neighbor_edge = neighbor_edge.opposite().previous();
        }

        let Some(best_edge) = best_edge else {
            point_ledge_cache
                .synapse()
                .update_synapse(point, SynapsePolygonStatus::Point);
            return MinDistanceRecalculationType::Success;
        };
        let mut s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &point_ledge_cache.compact_ledge,
            &best_edge,
            &ball_center_in_point_space,
            &mut s_values,
        );
        if s_values.checks[1] <= 0.0 {
            point_ledge_cache
                .synapse()
                .update_synapse(point, SynapsePolygonStatus::Point);
            return MinDistanceRecalculationType::Success;
        }

        if s_values.checks[0] < 0.0 {
            return self.minimize_ball_point(ball_cache, &best_edge, point_ledge_cache);
        }
        self.minimize_ball_edge(ball_cache, &best_edge, point_ledge_cache)
    }

    pub fn minimize_point_point(
        &mut self,
        first_point: &Rc<CompactEdge>,
        second_point: &Rc<CompactEdge>,
        first_ledge_cache: &Rc<LedgePointCache>,
        second_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Point,
                Some(first_point),
                SynapsePolygonStatus::Point,
                second_point,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let points: FixedArray2<Rc<CompactEdge>> = [first_point.clone(), second_point.clone()];

        let mut points_world: FixedArray2<FloatPoint> = Default::default();
        CompactLedgeSolver::get_world_coordinates(
            first_point,
            first_ledge_cache,
            &mut points_world[0],
        );
        CompactLedgeSolver::get_world_coordinates(
            second_point,
            second_ledge_cache,
            &mut points_world[1],
        );

        let mut points_in_other_space: FixedArray2<FloatPoint> = Default::default();
        second_ledge_cache
            .cache_object
            .transform_position_to_object_coords(&points_world[0], &mut points_in_other_space[0]);
        first_ledge_cache
            .cache_object
            .transform_position_to_object_coords(&points_world[1], &mut points_in_other_space[1]);

        let squared_length = points_world[0].squared_distance_to(&points_world[1]);
        if squared_length > NumericLimits::DOUBLE_RESOLUTION {
            let inverse_length = FloatMath::inverse_sqrt(squared_length);
            self.target_min_distance.length.set(
                squared_length * inverse_length - self.target_min_distance.sum_extra_radius.get(),
            );
            let mut contact_plane = self.target_min_distance.contact_plane.get();
            contact_plane.subtract_and_multiply(&points_world[0], &points_world[1], inverse_length);
            self.target_min_distance.contact_plane.set(contact_plane);
        } else {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let center_difference = first_ledge_cache.cache_object.core_position.get()
            - second_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));

        let ledge_caches: FixedArray2<Rc<LedgePointCache>> =
            [first_ledge_cache.clone(), second_ledge_cache.clone()];
        let mut max_gradient = 0.0f32;

        let mut best_point_index = -1i32;
        let mut best_edge: Option<Rc<CompactEdge>> = None;
        let mut best_point: Option<Rc<CompactEdge>> = None;
        let mut best_edge_cache: Option<Rc<LedgePointCache>> = None;
        let mut best_point_cache: Option<Rc<LedgePointCache>> = None;

        let mut point_index = 1i32;
        while point_index >= 0 {
            let other_cache = ledge_caches[(1 - point_index) as usize].clone();

            let point_in_other_space = points_in_other_space[point_index as usize];
            let mut other_edge = points[(1 - point_index) as usize].clone();
            let other_point_object =
                CompactLedgeSolver::get_object_coordinates_cache(&other_edge, &other_cache);
            let other_to_point = point_in_other_space - other_point_object;

            let other_point_projection = other_to_point.dot_product(&other_point_object);

            other_edge = other_edge.previous();

            let mut neighbor_edge = other_edge.opposite().previous();

            loop {
                let neighbor_point_object =
                    CompactLedgeSolver::get_object_coordinates_cache(&neighbor_edge, &other_cache);
                let mut gradient =
                    other_to_point.dot_product(&neighbor_point_object) - other_point_projection;
                if gradient > 0.0 {
                    let inverse_length = FloatMath::inverse_sqrt(
                        neighbor_point_object.squared_distance_to(&other_point_object),
                    );
                    gradient *= inverse_length;
                    if gradient > max_gradient {
                        best_point_index = point_index;
                        max_gradient = gradient;
                        best_edge = Some(neighbor_edge.clone());
                        best_point = Some(points[point_index as usize].clone());
                        best_edge_cache = Some(other_cache.clone());
                        best_point_cache = Some(ledge_caches[point_index as usize].clone());
                    }
                }
                if Rc::ptr_eq(&neighbor_edge, &other_edge) {
                    break;
                }
                neighbor_edge = neighbor_edge.opposite().previous();
            }
            point_index -= 1;
        }

        let Some(best_edge) = best_edge else {
            first_ledge_cache
                .synapse()
                .update_synapse(first_point, SynapsePolygonStatus::Point);
            second_ledge_cache
                .synapse()
                .update_synapse(second_point, SynapsePolygonStatus::Point);

            return MinDistanceRecalculationType::Success;
        };

        debug_assert!(
            best_edge_cache.is_some() && best_point.is_some() && best_point_cache.is_some()
        );
        let best_edge_cache = best_edge_cache.unwrap();
        let best_point = best_point.unwrap();
        let best_point_cache = best_point_cache.unwrap();
        let mut s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &best_edge_cache.compact_ledge,
            &best_edge,
            &points_in_other_space[best_point_index as usize],
            &mut s_values,
        );
        if s_values.checks[1] <= 0.0 {
            first_ledge_cache
                .synapse()
                .update_synapse(first_point, SynapsePolygonStatus::Point);
            second_ledge_cache
                .synapse()
                .update_synapse(second_point, SynapsePolygonStatus::Point);

            return MinDistanceRecalculationType::Success;
        }

        if s_values.checks[0] < 0.0 {
            self.sort_synapses(&best_edge_cache.synapse());
            return self.minimize_point_point(
                &best_edge,
                &best_point,
                &best_edge_cache,
                &best_point_cache,
            );
        }

        self.sort_synapses(&best_point_cache.synapse());
        self.minimize_leave_point_edge(&best_point, &best_edge, &best_point_cache, &best_edge_cache)
    }

    pub fn minimize_ball_edge(
        &mut self,
        ball_cache: &BallCache,
        edge: &Rc<CompactEdge>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let mut ball_center_in_edge_space = FloatPoint::default();
        let ball_center_world = ball_cache.cache_object.world_from_object.get().translation;
        edge_ledge_cache
            .cache_object
            .transform_position_to_object_coords(
                &ball_center_world,
                &mut ball_center_in_edge_space,
            );

        let mut s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &edge_ledge_cache.compact_ledge,
            edge,
            &ball_center_in_edge_space,
            &mut s_values,
        );

        if s_values.checks[0] < 0.0 {
            return self.minimize_ball_point(ball_cache, edge, edge_ledge_cache);
        }

        if s_values.checks[1] < 0.0 {
            return self.minimize_ball_point(ball_cache, &edge.next(), edge_ledge_cache);
        }
        self.minimize_leave_ball_edge(ball_cache, edge, edge_ledge_cache)
    }

    pub fn minimize_leave_ball_edge(
        &mut self,
        ball_cache: &BallCache,
        edge: &Rc<CompactEdge>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Ball,
                None,
                SynapsePolygonStatus::Edge,
                edge,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let mut ball_center_in_edge_space = FloatPoint::default();
        let ball_center_world = ball_cache.cache_object.world_from_object.get().translation;
        edge_ledge_cache
            .cache_object
            .transform_position_to_object_coords(
                &ball_center_world,
                &mut ball_center_in_edge_space,
            );

        let edge_start = CompactLedgeSolver::get_object_coordinates_cache(edge, edge_ledge_cache);
        let edge_end =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.next(), edge_ledge_cache);
        let triangle_other_point =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.previous(), edge_ledge_cache);
        let opposite_triangle_other_point = CompactLedgeSolver::get_object_coordinates_cache(
            &edge.opposite().previous(),
            edge_ledge_cache,
        );

        let edge_direction = edge_end - edge_start;

        let edge_start_to_point = ball_center_in_edge_space - edge_start;

        let edge_start_to_triangle = triangle_other_point - edge_start;
        let edge_start_to_opposite_triangle = opposite_triangle_other_point - edge_start;

        let mut triangle_hesse = FloatPoint::default();
        triangle_hesse.calculate_cross_product(&edge_direction, &edge_start_to_triangle);
        let mut opposite_triangle_hesse = FloatPoint::default();
        opposite_triangle_hesse
            .calculate_cross_product(&edge_start_to_opposite_triangle, &edge_direction);

        let mut height_above_triangles: FixedArray2<f32> = Default::default();
        height_above_triangles[0] = edge_start_to_point.dot_product(&triangle_hesse);
        height_above_triangles[1] = edge_start_to_point.dot_product(&opposite_triangle_hesse);

        let mut triangle_qr_values = UnscaledQrResult::default();
        let mut opposite_triangle_qr_values = UnscaledQrResult::default();
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &edge_ledge_cache.compact_ledge,
            edge,
            &ball_center_in_edge_space,
            &mut triangle_qr_values,
        );
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &edge_ledge_cache.compact_ledge,
            &edge.opposite(),
            &ball_center_in_edge_space,
            &mut opposite_triangle_qr_values,
        );

        if triangle_qr_values.checks[0] > 0.0 {
            if opposite_triangle_qr_values.checks[0] > 0.0 && height_above_triangles[1] > 0.0 {
                return self.minimize_ball_face(ball_cache, &edge.opposite(), edge_ledge_cache);
            }
            return self.minimize_ball_face(ball_cache, edge, edge_ledge_cache);
        }

        if opposite_triangle_qr_values.checks[0] > 0.0 {
            return self.minimize_ball_face(ball_cache, &edge.opposite(), edge_ledge_cache);
        }

        if height_above_triangles[0] < -NumericLimits::DOUBLE_EPSILON
            && height_above_triangles[1] < -NumericLimits::DOUBLE_EPSILON
        {
            self.opposite_position_in_backside_space
                .set(&ball_center_in_edge_space);
            edge_ledge_cache
                .synapse()
                .update_synapse(edge, SynapsePolygonStatus::Backside);
            return MinDistanceRecalculationType::Backside;
        }

        let mut perpendicular = FloatPoint::default();
        perpendicular.calculate_cross_product(&edge_direction, &edge_start_to_point);

        let inverse_squared_edge_length = 1.0 / edge_direction.squared_length();
        let squared_distance = perpendicular.squared_length() * inverse_squared_edge_length;
        let inverse_distance = FloatMath::inverse_sqrt(squared_distance);
        self.target_min_distance.length.set(
            squared_distance * inverse_distance - self.target_min_distance.sum_extra_radius.get(),
        );

        let perpendicular_input = perpendicular;
        perpendicular.calculate_cross_product(&edge_direction, &perpendicular_input);

        let perpendicular_input = perpendicular;
        edge_ledge_cache
            .cache_object
            .transform_vector_to_world_coords(&perpendicular_input, &mut perpendicular);

        let mut contact_plane = self.target_min_distance.contact_plane.get();
        contact_plane.set_multiple(
            &perpendicular,
            -inverse_distance * inverse_squared_edge_length,
        );
        self.target_min_distance.contact_plane.set(contact_plane);

        let center_difference = ball_cache.cache_object.core_position.get()
            - edge_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));

        edge_ledge_cache
            .synapse()
            .update_synapse(edge, SynapsePolygonStatus::Edge);

        MinDistanceRecalculationType::Success
    }

    pub fn minimize_point_edge(
        &mut self,
        point: &Rc<CompactEdge>,
        edge: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        let mut point_in_edge_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            point,
            point_ledge_cache,
            edge_ledge_cache,
            &mut point_in_edge_space,
        );

        let mut s_values = UnscaledSValueResult::default();
        CompactLedgeSolver::calculate_unscaled_s_values_in_edge_space(
            &edge_ledge_cache.compact_ledge,
            edge,
            &point_in_edge_space,
            &mut s_values,
        );

        if s_values.checks[0] < 0.0 {
            return self.minimize_point_point(point, edge, point_ledge_cache, edge_ledge_cache);
        }
        if s_values.checks[1] < 0.0 {
            return self.minimize_point_point(
                point,
                &edge.next(),
                point_ledge_cache,
                edge_ledge_cache,
            );
        }
        self.minimize_leave_point_edge(point, edge, point_ledge_cache, edge_ledge_cache)
    }

    pub fn minimize_leave_point_edge(
        &mut self,
        point: &Rc<CompactEdge>,
        edge: &Rc<CompactEdge>,
        point_ledge_cache: &Rc<LedgePointCache>,
        edge_ledge_cache: &Rc<LedgePointCache>,
    ) -> MinDistanceRecalculationType {
        self.steps_before_loop_check -= 1;
        if self.steps_before_loop_check < 0
            && self.check_for_loop(
                SynapsePolygonStatus::Point,
                Some(point),
                SynapsePolygonStatus::Edge,
                edge,
            )
        {
            return MinDistanceRecalculationType::EndlessLoop;
        }

        let mut point_in_edge_space = FloatPoint::default();
        CompactLedgeSolver::calculate_position_in_other_space(
            point,
            point_ledge_cache,
            edge_ledge_cache,
            &mut point_in_edge_space,
        );

        let edge_start = CompactLedgeSolver::get_object_coordinates_cache(edge, edge_ledge_cache);
        let edge_end =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.next(), edge_ledge_cache);
        let triangle_other_point =
            CompactLedgeSolver::get_object_coordinates_cache(&edge.previous(), edge_ledge_cache);
        let opposite_triangle_other_point = CompactLedgeSolver::get_object_coordinates_cache(
            &edge.opposite().previous(),
            edge_ledge_cache,
        );

        let edge_direction = edge_end - edge_start;

        let edge_start_to_point = point_in_edge_space - edge_start;

        let edge_start_to_triangle = triangle_other_point - edge_start;
        let edge_start_to_opposite_triangle = opposite_triangle_other_point - edge_start;

        let mut triangle_hesse = FloatPoint::default();
        triangle_hesse.calculate_cross_product(&edge_direction, &edge_start_to_triangle);
        let mut opposite_triangle_hesse = FloatPoint::default();
        opposite_triangle_hesse
            .calculate_cross_product(&edge_start_to_opposite_triangle, &edge_direction);

        let mut height_above_triangles: FixedArray2<f32> = Default::default();
        height_above_triangles[0] = edge_start_to_point.dot_product(&triangle_hesse);
        height_above_triangles[1] = edge_start_to_point.dot_product(&opposite_triangle_hesse);

        let mut triangle_qr_values = UnscaledQrResult::default();
        let mut opposite_triangle_qr_values = UnscaledQrResult::default();
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &edge_ledge_cache.compact_ledge,
            edge,
            &point_in_edge_space,
            &mut triangle_qr_values,
        );
        CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
            &edge_ledge_cache.compact_ledge,
            &edge.opposite(),
            &point_in_edge_space,
            &mut opposite_triangle_qr_values,
        );

        if triangle_qr_values.checks[0] > 0.0 {
            if opposite_triangle_qr_values.checks[0] > 0.0 && height_above_triangles[1] > 0.0 {
                return self.minimize_point_face(
                    point,
                    &edge.opposite(),
                    point_ledge_cache,
                    edge_ledge_cache,
                );
            }
            return self.minimize_point_face(point, edge, point_ledge_cache, edge_ledge_cache);
        }

        if opposite_triangle_qr_values.checks[0] > 0.0 {
            return self.minimize_point_face(
                point,
                &edge.opposite(),
                point_ledge_cache,
                edge_ledge_cache,
            );
        }

        if height_above_triangles[0] < 0.0 && height_above_triangles[1] < 0.0 {
            point_ledge_cache
                .synapse()
                .update_synapse(point, SynapsePolygonStatus::Point);
            edge_ledge_cache
                .synapse()
                .update_synapse(edge, SynapsePolygonStatus::Backside);
            self.opposite_position_in_backside_space
                .set(&point_in_edge_space);
            return MinDistanceRecalculationType::Backside;
        }

        let mut perpendicular = FloatPoint::default();
        perpendicular.calculate_cross_product(&edge_direction, &edge_start_to_point);

        let inverse_squared_edge_length = 1.0 / edge_direction.squared_length();
        let squared_distance = perpendicular.squared_length() * inverse_squared_edge_length;
        if squared_distance > NumericLimits::DOUBLE_EPSILON {
            let inverse_distance = FloatMath::inverse_sqrt(squared_distance);
            self.target_min_distance.length.set(
                squared_distance * inverse_distance
                    - self.target_min_distance.sum_extra_radius.get(),
            );
            let perpendicular_input = perpendicular;
            perpendicular.calculate_cross_product(&edge_direction, &perpendicular_input);
            let perpendicular_input = perpendicular;
            edge_ledge_cache
                .cache_object
                .transform_vector_to_world_coords(&perpendicular_input, &mut perpendicular);
            let mut contact_plane = self.target_min_distance.contact_plane.get();
            contact_plane.set_multiple(
                &perpendicular,
                -inverse_distance * inverse_squared_edge_length,
            );
            self.target_min_distance.contact_plane.set(contact_plane);
        } else {
            self.target_min_distance
                .length
                .set(-self.target_min_distance.sum_extra_radius.get());
            let mut orthogonal = FloatPoint::default();
            orthogonal.calculate_orthogonal(&edge_direction);
            orthogonal.normalize();
            let mut contact_plane = self.target_min_distance.contact_plane.get();
            contact_plane.set(&orthogonal);
            self.target_min_distance.contact_plane.set(contact_plane);
        }

        let center_difference = point_ledge_cache.cache_object.core_position.get()
            - edge_ledge_cache.cache_object.core_position.get();
        self.target_min_distance
            .contact_dot_center_difference
            .set(center_difference.dot_product(&self.target_min_distance.contact_plane.get()));

        let perpendicular_input = perpendicular;
        point_ledge_cache
            .cache_object
            .transform_vector_to_object_coords(&perpendicular_input, &mut perpendicular);

        let mut best_neighbor_edge: Option<Rc<CompactEdge>> = None;
        let mut max_s_value = NumericLimits::DOUBLE_RESOLUTION * squared_distance;

        let point_object =
            CompactLedgeSolver::get_object_coordinates_cache(point, point_ledge_cache);

        let previous_edge = point.previous();
        let mut neighbor_edge = previous_edge.opposite().previous();

        loop {
            let neighbor_direction =
                CompactLedgeSolver::get_object_coordinates_cache(&neighbor_edge, point_ledge_cache)
                    - point_object;
            let mut angle = neighbor_direction.dot_product(&perpendicular);
            if angle > 0.0 {
                angle *= FloatMath::inverse_sqrt(neighbor_direction.squared_length());
                if angle > max_s_value {
                    max_s_value = angle;
                    best_neighbor_edge = Some(neighbor_edge.clone());
                }
            }
            if Rc::ptr_eq(&neighbor_edge, &previous_edge) {
                break;
            }
            neighbor_edge = neighbor_edge.opposite().previous();
        }

        if let Some(best_neighbor_edge) = &best_neighbor_edge {
            let rejected = max_s_value < NumericLimits::WORLD_RESOLUTION && {
                let edge_edge_input = EdgeEdgeInput::new(
                    edge,
                    best_neighbor_edge,
                    edge_ledge_cache,
                    point_ledge_cache,
                );
                let mut edge_edge_result = UnscaledEdgeEdgeResult::default();
                let result = CompactLedgeSolver::calculate_unscaled_edge_edge_values(
                    &edge_edge_input,
                    &mut edge_edge_result,
                );
                result == ResultCode::Fault || edge_edge_result.second_edge_checks[0] < 0.0
            };
            if !rejected {
                return self.minimize_edge_edge(
                    best_neighbor_edge,
                    edge,
                    point_ledge_cache,
                    edge_ledge_cache,
                );
            }
        }

        point_ledge_cache
            .synapse()
            .update_synapse(point, SynapsePolygonStatus::Point);
        edge_ledge_cache
            .synapse()
            .update_synapse(edge, SynapsePolygonStatus::Edge);

        MinDistanceRecalculationType::Success
    }
}
