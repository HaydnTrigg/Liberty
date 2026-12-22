use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct ContactPoint {
    this: Weak<ContactPoint>,
    pub next_in_friction_system: OptLink<ContactPoint>,
    pub previous_in_friction_system: OptWeakLink<ContactPoint>,
    pub synapses: [Link<FrictionSynapse>; 2],
    pub inverse_worst_case_virtual_mass: Cell<f32>,
    pub friction_span_coordinates: Cell<[f32; 2]>,
    pub contact_info: OptLink<LongTermImpactSolver>,
    pub real_friction_factor: Cell<f32>,
    pub inverse_triangle_determinant: Cell<f32>,
    pub old_dynamic_friction_energy: Cell<f32>,
    pub now_friction_pressure: Cell<f32>,
    pub last_gap_length: Cell<f32>,
    pub break_status: Cell<ContactPointBreakStatus>,
    pub has_negative_pull_since: Cell<i32>,
    pub last_friction_values_recalculation_time: Cell<PhysicsTime>,
    pub friction_system: OptLink<FrictionSystem>,
}

impl ContactPoint {
    pub const MAX_ROTATION_UNCERTAINTY: f32 = 0.5;
    pub const COLLISION_DETECTION_MIN_INVERSE_TIME: f32 = 200.0;

    pub fn new(min_distance: &MinDistance) -> Rc<ContactPoint> {
        let contact_point = Rc::new_cyclic(|this| ContactPoint {
            this: this.clone(),
            next_in_friction_system: OptLink::none(),
            previous_in_friction_system: OptWeakLink::none(),
            synapses: [Link::empty(), Link::empty()],
            inverse_worst_case_virtual_mass: Cell::new(0.0),
            friction_span_coordinates: Cell::new([0.0; 2]),
            contact_info: OptLink::none(),
            real_friction_factor: Cell::new(0.0),
            inverse_triangle_determinant: Cell::new(0.0),
            old_dynamic_friction_energy: Cell::new(0.0),
            now_friction_pressure: Cell::new(0.0),
            last_gap_length: Cell::new(0.0),
            break_status: Cell::new(ContactPointBreakStatus::default()),
            has_negative_pull_since: Cell::new(0),
            last_friction_values_recalculation_time: Cell::new(PhysicsTime::default()),
            friction_system: OptLink::none(),
        });

        let first_synapse = min_distance.get_sorted_synapse(0);
        contact_point.synapses[0].set(FrictionSynapse::new(
            &contact_point,
            &first_synapse.linked_object(),
            &first_synapse.edge(),
            first_synapse.status.get(),
        ));
        let second_synapse = min_distance.get_sorted_synapse(1);
        contact_point.synapses[1].set(FrictionSynapse::new(
            &contact_point,
            &second_synapse.linked_object(),
            &second_synapse.edge(),
            second_synapse.status.get(),
        ));

        let environment = min_distance.environment();
        contact_point
            .last_friction_values_recalculation_time
            .set(environment.current_time.get());

        if second_synapse.status.get() == SynapsePolygonStatus::Triangle {
            let triangle_edge = second_synapse.edge();
            let mut triangle_hesse_in_face_space = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                &triangle_edge,
                &triangle_edge.compact_ledge(),
                &mut triangle_hesse_in_face_space,
            );
            contact_point
                .inverse_triangle_determinant
                .set(1.0 / triangle_hesse_in_face_space.length());
        }

        contact_point.old_dynamic_friction_energy.set(0.0);
        contact_point.now_friction_pressure.set(0.0);
        contact_point
            .break_status
            .set(ContactPointBreakStatus::NeedsRecheck);

        let mut friction_span_coordinates = contact_point.friction_span_coordinates.get();
        friction_span_coordinates[0] = 0.0;
        friction_span_coordinates[1] = 0.0;
        contact_point
            .friction_span_coordinates
            .set(friction_span_coordinates);

        contact_point
            .last_gap_length
            .set(MinDistanceSettings::instance().friction_distance.get());
        contact_point.has_negative_pull_since.set(0);
        contact_point
    }

    pub fn rc(&self) -> Rc<ContactPoint> {
        self.this.upgrade().unwrap()
    }

    pub fn friction_system(&self) -> Rc<FrictionSystem> {
        self.friction_system
            .require("The contact point is in no friction system.")
    }

    pub fn contact_info(&self) -> Rc<LongTermImpactSolver> {
        self.contact_info
            .require("The contact point has no contact data yet.")
    }

    pub fn get_synapse(&self, index: i32) -> Rc<FrictionSynapse> {
        self.synapses[index as usize].get()
    }

    fn calculate_point_face_friction(
        &self,
        point: &FloatPoint,
        triangle_edge: &Rc<CompactEdge>,
        face_cache: &Rc<LedgePointCache>,
        info: &LongTermImpactSolver,
        _contact_difference: &mut FloatPoint,
    ) {
        let mut contact_point_world_space = info.situation.contact_point_world_space.get();
        contact_point_world_space.set(point);
        info.situation
            .contact_point_world_space
            .set(contact_point_world_space);

        let mut point_in_face_space = FloatPoint::default();
        face_cache
            .cache_object
            .transform_position_to_object_coords(point, &mut point_in_face_space);

        if self.break_status.get() == ContactPointBreakStatus::NeedsRecheck {
            self.break_status.set(ContactPointBreakStatus::Normal);
            let mut qr_result = UnscaledQrResult::default();
            CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
                &face_cache.compact_ledge,
                triangle_edge,
                &point_in_face_space,
                &mut qr_result,
            );
            if qr_result.is_outside() {
                info.friction_is_broken.set(true);
            }
        }
        let mut face_hesse_in_face_space = FloatPoint::default();
        CompactLedgeSolver::calculate_object_hesse_not_normalized(
            triangle_edge,
            &face_cache.compact_ledge,
            &mut face_hesse_in_face_space,
        );
        face_hesse_in_face_space.multiply(self.inverse_triangle_determinant.get());

        let mut face_hesse_world_space = FloatPoint::default();
        face_cache.cache_object.transform_vector_to_world_coords(
            &face_hesse_in_face_space,
            &mut face_hesse_world_space,
        );

        let face_start_in_face_space =
            CompactLedgeSolver::get_object_coordinates_cache(triangle_edge, face_cache);
        let face_next_in_face_space =
            CompactLedgeSolver::get_object_coordinates_cache(&triangle_edge.next(), face_cache);
        self.last_gap_length.set(
            face_hesse_in_face_space.dot_product(&point_in_face_space)
                - face_hesse_in_face_space.dot_product(&face_start_in_face_space),
        );
        let mut surface_normal = info.situation.surface_normal.get();
        surface_normal.set_multiple(&face_hesse_world_space, -1.0);
        info.situation.surface_normal.set(surface_normal);

        let face_edge_in_face_space = face_next_in_face_space - face_start_in_face_space;
        let mut friction_span_vectors = info.friction_span_vectors.get();
        face_cache.cache_object.transform_vector_to_world_coords(
            &face_edge_in_face_space,
            &mut friction_span_vectors[0],
        );
        info.friction_span_vectors.set(friction_span_vectors);
    }

    fn calculate_point_point_friction(
        &self,
        first_point: &FloatPoint,
        second_point: &FloatPoint,
        info: &LongTermImpactSolver,
        _contact_difference: &mut FloatPoint,
    ) {
        let mut connection = *second_point - *first_point;
        self.last_gap_length
            .set(connection.get_length_and_normalize());
        let mut surface_normal = info.situation.surface_normal.get();
        surface_normal.set(&connection);
        info.situation.surface_normal.set(surface_normal);

        let mut arbitrary_axis = FloatPoint::default();

        if surface_normal.coordinates[0] * surface_normal.coordinates[0] < 0.9 {
            arbitrary_axis.set_xyz(1.0, 0.0, 0.0);
        } else {
            arbitrary_axis.set_xyz(0.0, 0.0, 1.0);
        }
        let mut friction_span_vectors = info.friction_span_vectors.get();
        friction_span_vectors[0]
            .calculate_cross_product_and_normalize(&surface_normal, &arbitrary_axis);
        info.friction_span_vectors.set(friction_span_vectors);
        let mut contact_point_world_space = info.situation.contact_point_world_space.get();
        contact_point_world_space.set(first_point);
        info.situation
            .contact_point_world_space
            .set(contact_point_world_space);
    }

    fn calculate_point_edge_friction(
        &self,
        point: &FloatPoint,
        edge: &Rc<CompactEdge>,
        edge_cache: &Rc<LedgePointCache>,
        info: &LongTermImpactSolver,
        _contact_difference: &mut FloatPoint,
    ) {
        let mut edge_start = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(edge, edge_cache, &mut edge_start);
        let mut edge_end = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(&edge.next(), edge_cache, &mut edge_end);

        let mut edge_direction = FloatPoint::default();
        let mut start_to_point = FloatPoint::default();
        edge_direction.subtract(&edge_end, &edge_start);
        start_to_point.subtract(point, &edge_start);
        let inverse_edge_length = FloatMath::inverse_sqrt(edge_direction.squared_length());

        let mut perpendicular = FloatPoint::default();
        perpendicular.calculate_cross_product(&edge_direction, &start_to_point);
        let distance = perpendicular.length() * inverse_edge_length;
        self.last_gap_length.set(distance);

        if distance * distance > NumericLimits::DOUBLE_EPSILON {
            let source = perpendicular;
            perpendicular.set_multiple(&source, inverse_edge_length / distance);
        } else {
            perpendicular.set_xyz(1.0, 0.0, 0.0);
        }
        let mut surface_normal = info.situation.surface_normal.get();
        surface_normal.calculate_cross_product_and_normalize(&edge_direction, &perpendicular);
        info.situation.surface_normal.set(surface_normal);
        let mut contact_point_world_space = info.situation.contact_point_world_space.get();
        contact_point_world_space.set(point);
        info.situation
            .contact_point_world_space
            .set(contact_point_world_space);

        let mut friction_span_vectors = info.friction_span_vectors.get();
        friction_span_vectors[0].set(&perpendicular);
        info.friction_span_vectors.set(friction_span_vectors);

        if self.break_status.get() == ContactPointBreakStatus::NeedsRecheck {
            self.break_status.set(ContactPointBreakStatus::Normal);
            let inverse_squared_edge_length = inverse_edge_length * inverse_edge_length;
            let edge_parameter =
                edge_direction.dot_product(&start_to_point) * inverse_squared_edge_length;
            if edge_parameter < 0.0 || edge_parameter > 1.0 {
                info.friction_is_broken.set(true);
            }
        }
    }

    fn calculate_edge_edge_friction(
        &self,
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
        first_edge_cache: &Rc<LedgePointCache>,
        second_edge_cache: &Rc<LedgePointCache>,
        info: &LongTermImpactSolver,
        contact_difference: &mut FloatPoint,
    ) {
        let second_edge_parameter: f32;
        let first_edge_parameter: f32;

        let mut common_normal = FloatPoint::default();
        let mut first_edge_direction = FloatPoint::default();
        let mut second_edge_direction = FloatPoint::default();
        let mut first_edge_start = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(
            first_edge,
            first_edge_cache,
            &mut first_edge_start,
        );
        let mut first_edge_end = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(
            &first_edge.next(),
            first_edge_cache,
            &mut first_edge_end,
        );
        let mut second_edge_start = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(
            second_edge,
            second_edge_cache,
            &mut second_edge_start,
        );
        let mut second_edge_end = FloatPoint::default();
        CompactLedgeSolver::get_world_coordinates(
            &second_edge.next(),
            second_edge_cache,
            &mut second_edge_end,
        );

        second_edge_direction.subtract(&second_edge_end, &second_edge_start);
        second_edge_direction.normalize();
        first_edge_direction.subtract(&first_edge_end, &first_edge_start);
        first_edge_direction.normalize();

        common_normal.calculate_cross_product(&first_edge_direction, &second_edge_direction);

        let squared_normal_length = common_normal.squared_length();

        if squared_normal_length
            > (NumericLimits::DOUBLE_RESOLUTION * NumericLimits::DOUBLE_RESOLUTION)
        {
            let mut first_edge_plane_normal = FloatPoint::default();
            let mut second_edge_plane_normal = FloatPoint::default();
            first_edge_plane_normal.calculate_cross_product(&first_edge_direction, &common_normal);
            second_edge_plane_normal
                .calculate_cross_product(&second_edge_direction, &common_normal);

            let mut start_offset: f32;
            let mut end_offset: f32;
            let mut plane_offset: f32;
            start_offset = first_edge_plane_normal.dot_product(&second_edge_start);
            end_offset = first_edge_plane_normal.dot_product(&second_edge_end);
            let mut inverse_offset_difference = 1.0 / (start_offset - end_offset);
            plane_offset = first_edge_plane_normal.dot_product(&first_edge_start);
            second_edge_parameter = (start_offset - plane_offset) * inverse_offset_difference;

            start_offset = second_edge_plane_normal.dot_product(&first_edge_start);
            end_offset = second_edge_plane_normal.dot_product(&first_edge_end);
            inverse_offset_difference = 1.0 / (start_offset - end_offset);
            plane_offset = second_edge_plane_normal.dot_product(&second_edge_start);
            first_edge_parameter = (start_offset - plane_offset) * inverse_offset_difference;

            let mut first_edge_vector = FloatPoint::default();
            let mut second_edge_vector = FloatPoint::default();
            first_edge_vector.subtract(&first_edge_end, &first_edge_start);
            second_edge_vector.subtract(&second_edge_end, &second_edge_start);

            let mut first_closest_point = FloatPoint::default();
            let mut second_closest_point = FloatPoint::default();
            first_closest_point.set_interpolate(
                &first_edge_start,
                &first_edge_end,
                first_edge_parameter,
            );
            second_closest_point.set_interpolate(
                &second_edge_start,
                &second_edge_end,
                second_edge_parameter,
            );

            let closest_points_connection = second_closest_point - first_closest_point;

            let length = closest_points_connection.length();

            let mut surface_normal = info.situation.surface_normal.get();
            if length > NumericLimits::DOUBLE_EPSILON {
                self.last_gap_length.set(length);
                surface_normal.set_multiple(&closest_points_connection, 1.0 / length);
            } else {
                self.last_gap_length.set(0.0);
                surface_normal.set_multiple(&common_normal, 1.0 / squared_normal_length.sqrt());
            }
            info.situation.surface_normal.set(surface_normal);

            let mut friction_span_vectors = info.friction_span_vectors.get();
            friction_span_vectors[0].set(&first_edge_direction);
            info.friction_span_vectors.set(friction_span_vectors);
            let mut contact_point_world_space = info.situation.contact_point_world_space.get();
            contact_point_world_space.set(&first_closest_point);
            info.situation
                .contact_point_world_space
                .set(contact_point_world_space);

            if self.break_status.get() == ContactPointBreakStatus::NeedsRecheck {
                self.break_status.set(ContactPointBreakStatus::Normal);
                if second_edge_parameter < 0.0
                    || second_edge_parameter > 1.0
                    || first_edge_parameter < 0.0
                    || first_edge_parameter > 1.0
                {
                    info.friction_is_broken.set(true);
                }
            }
        } else {
            info.friction_is_broken.set(true);
            contact_difference.set_to_zero();
            self.last_gap_length
                .set(MinDistanceSettings::instance().keeper_distance.get());
            let mut contact_point_world_space = info.situation.contact_point_world_space.get();
            contact_point_world_space.set(&first_edge_start);
            info.situation
                .contact_point_world_space
                .set(contact_point_world_space);
            let mut surface_normal = info.situation.surface_normal.get();
            surface_normal.set_xyz(1.0, 0.0, 0.0);
            info.situation.surface_normal.set(surface_normal);
            let mut friction_span_vectors = info.friction_span_vectors.get();
            friction_span_vectors[0].set_xyz(0.0, 1.0, 0.0);
            info.friction_span_vectors.set(friction_span_vectors);
        }
    }

    pub fn recalculate_friction_values(&self) {
        let info = LongTermImpactSolver::new();
        info.initialize_temporary_contact_info();
        self.contact_info.set(Some(info.clone()));

        let first_synapse = self.get_synapse(0);
        let second_synapse = self.get_synapse(1);

        let first_status = first_synapse.status;
        let second_status = second_synapse.status;

        let mut contact_difference = FloatPoint::default();
        contact_difference.set_to_zero();
        let second_edge = second_synapse.edge.clone();
        let second_cache =
            LedgePointCache::new(&second_synapse.owner_object, &second_edge.compact_ledge());

        let first_edge = first_synapse.edge.clone();
        let first_cache =
            LedgePointCache::new(&first_synapse.owner_object, &first_edge.compact_ledge());

        let mut first_point_world_space = FloatPoint::default();

        match first_status {
            SynapsePolygonStatus::Ball => {
                first_point_world_space
                    .set(&first_cache.cache_object.world_from_object.get().translation);
                self.break_status.set(ContactPointBreakStatus::NeedsRecheck);
            }
            SynapsePolygonStatus::Point => {
                CompactLedgeSolver::get_world_coordinates(
                    &first_edge,
                    &first_cache,
                    &mut first_point_world_space,
                );
            }
            SynapsePolygonStatus::Edge => {
                self.calculate_edge_edge_friction(
                    &first_edge,
                    &second_edge,
                    &first_cache,
                    &second_cache,
                    &info,
                    &mut contact_difference,
                );
            }
            _ => unreachable!(),
        }
        if first_status != SynapsePolygonStatus::Edge {
            match second_status {
                SynapsePolygonStatus::Ball => {
                    let second_point_world_space = second_cache
                        .cache_object
                        .world_from_object
                        .get()
                        .translation;
                    self.calculate_point_point_friction(
                        &first_point_world_space,
                        &second_point_world_space,
                        &info,
                        &mut contact_difference,
                    );
                }
                SynapsePolygonStatus::Point => {
                    let mut second_point_world_space = FloatPoint::default();
                    CompactLedgeSolver::get_world_coordinates(
                        &second_edge,
                        &second_cache,
                        &mut second_point_world_space,
                    );
                    self.calculate_point_point_friction(
                        &first_point_world_space,
                        &second_point_world_space,
                        &info,
                        &mut contact_difference,
                    );
                }
                SynapsePolygonStatus::Edge => {
                    self.calculate_point_edge_friction(
                        &first_point_world_space,
                        &second_edge,
                        &second_cache,
                        &info,
                        &mut contact_difference,
                    );
                }
                SynapsePolygonStatus::Triangle => {
                    self.calculate_point_face_friction(
                        &first_point_world_space,
                        &second_edge,
                        &second_cache,
                        &info,
                        &mut contact_difference,
                    );
                }
                _ => unreachable!(),
            }
        }

        let first_radius = first_synapse.owner_object.extra_radius.get();
        let mut contact_point_world_space = info.situation.contact_point_world_space.get();
        contact_point_world_space
            .add_multiple_in_place(&info.situation.surface_normal.get(), first_radius);
        info.situation
            .contact_point_world_space
            .set(contact_point_world_space);
        self.last_gap_length.set(
            self.last_gap_length.get()
                - (first_radius + second_synapse.owner_object.extra_radius.get()),
        );

        if self.last_gap_length.get() < 0.0 {
            self.last_gap_length.set(0.0);
        }
        first_cache.remove_reference();
        second_cache.remove_reference();
        let mut friction_span_vectors = info.friction_span_vectors.get();
        friction_span_vectors[0].normalize();
        let first_span_vector = friction_span_vectors[0];
        friction_span_vectors[1]
            .calculate_cross_product(&info.situation.surface_normal.get(), &first_span_vector);
        info.friction_span_vectors.set(friction_span_vectors);

        let mut delta_velocity_world_space = FloatPoint::default();
        let first_physical_core = first_synapse.owner_object.physical_core.get();

        let first_core = if !first_physical_core.physically_unmovable.get() {
            let mut surface_normal_core_space = FloatPoint::default();

            let world_from_core = first_physical_core.world_from_core_last_psi.get();
            let mut contact_point_core_space = info.contact_point_core_space.get();
            world_from_core.inverse_transform_point(
                &info.situation.contact_point_world_space.get(),
                &mut contact_point_core_space[0],
            );
            info.contact_point_core_space.set(contact_point_core_space);
            world_from_core.inverse_transform_vector(
                &info.situation.surface_normal.get(),
                &mut surface_normal_core_space,
            );

            let mut contact_cross_normal_core_space = info.contact_cross_normal_core_space.get();
            contact_cross_normal_core_space[0]
                .calculate_cross_product(&contact_point_core_space[0], &surface_normal_core_space);
            info.contact_cross_normal_core_space
                .set(contact_cross_normal_core_space);
            first_physical_core.get_surface_speed_on_test(
                &contact_point_core_space[0],
                &first_physical_core.speed.get(),
                &first_physical_core.rotation_speed.get(),
                &mut delta_velocity_world_space,
            );

            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &contact_cross_normal_core_space[0],
                &first_physical_core.inverse_rotation_inertia.get(),
            );
            info.inverse_virtual_mass.set(
                contact_cross_normal_core_space[0].dot_product(&rotation_response)
                    + first_physical_core.inverse_mass(),
            );
            Some(first_physical_core)
        } else {
            delta_velocity_world_space.set_to_zero();
            info.inverse_virtual_mass.set(0.0);
            let mut contact_point_core_space = info.contact_point_core_space.get();
            contact_point_core_space[0].set_to_zero();
            info.contact_point_core_space.set(contact_point_core_space);
            let mut contact_cross_normal_core_space = info.contact_cross_normal_core_space.get();
            contact_cross_normal_core_space[0].set_to_zero();
            info.contact_cross_normal_core_space
                .set(contact_cross_normal_core_space);
            None
        };
        info.contact_cores[0].set(first_core);
        let second_physical_core = second_synapse.owner_object.physical_core.get();
        let second_core = if !second_physical_core.physically_unmovable.get() {
            let mut surface_normal_core_space = FloatPoint::default();

            let world_from_core = second_physical_core.world_from_core_last_psi.get();
            let mut contact_point_core_space = info.contact_point_core_space.get();
            world_from_core.inverse_transform_point(
                &info.situation.contact_point_world_space.get(),
                &mut contact_point_core_space[1],
            );
            info.contact_point_core_space.set(contact_point_core_space);
            world_from_core.inverse_transform_vector(
                &info.situation.surface_normal.get(),
                &mut surface_normal_core_space,
            );

            let mut contact_cross_normal_core_space = info.contact_cross_normal_core_space.get();
            contact_cross_normal_core_space[1]
                .calculate_cross_product(&contact_point_core_space[1], &surface_normal_core_space);
            info.contact_cross_normal_core_space
                .set(contact_cross_normal_core_space);

            let mut second_surface_speed_world_space = FloatPoint::default();
            second_physical_core.get_surface_speed_on_test(
                &contact_point_core_space[1],
                &second_physical_core.speed.get(),
                &second_physical_core.rotation_speed.get(),
                &mut second_surface_speed_world_space,
            );
            delta_velocity_world_space.subtract_in_place(&second_surface_speed_world_space);

            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &contact_cross_normal_core_space[1],
                &second_physical_core.inverse_rotation_inertia.get(),
            );
            info.inverse_virtual_mass.set(
                info.inverse_virtual_mass.get()
                    + (contact_cross_normal_core_space[1].dot_product(&rotation_response)
                        + second_physical_core.inverse_mass()),
            );
            Some(second_physical_core)
        } else {
            let mut contact_point_core_space = info.contact_point_core_space.get();
            contact_point_core_space[1].set_to_zero();
            info.contact_point_core_space.set(contact_point_core_space);
            let mut contact_cross_normal_core_space = info.contact_cross_normal_core_space.get();
            contact_cross_normal_core_space[1].set_to_zero();
            info.contact_cross_normal_core_space
                .set(contact_cross_normal_core_space);
            None
        };
        info.contact_cores[1].set(second_core);
        info.virtual_mass.set(1.0 / info.inverse_virtual_mass.get());
        let current_time = first_synapse
            .owner_object
            .environment
            .get()
            .current_time
            .get();
        let delta_time = current_time - self.last_friction_values_recalculation_time.get();
        self.last_friction_values_recalculation_time
            .set(current_time);

        let friction_span_vectors = info.friction_span_vectors.get();
        let mut friction_span_coordinates = self.friction_span_coordinates.get();
        friction_span_coordinates[0] -=
            delta_velocity_world_space.dot_product(&friction_span_vectors[0]) * delta_time;
        friction_span_coordinates[1] -=
            delta_velocity_world_space.dot_product(&friction_span_vectors[1]) * delta_time;
        self.friction_span_coordinates
            .set(friction_span_coordinates);
    }

    pub fn static_friction_single(
        &self,
        simulation_event: &SimulationEvent,
        desired_gap: f32,
        speedup_factor: f32,
    ) {
        let info = self.contact_info();
        let closing_speed = info.get_closing_speed();
        let gap_difference = desired_gap - self.last_gap_length.get();
        let desired_gap_speed = FrictionSolver::calculate_desired_gap_speed(
            closing_speed,
            gap_difference,
            speedup_factor,
        );
        let virtual_mass = info.virtual_mass.get();
        let impulse = desired_gap_speed * virtual_mass;

        if impulse > 0.0 {
            self.now_friction_pressure
                .set(impulse * simulation_event.inverse_delta_time);
            FrictionSolver::apply_impulse(&info, impulse);
        } else {
            self.now_friction_pressure.set(0.0);
        }
    }

    pub fn apply_friction_local_constraint2d(&self, simulation_event: &SimulationEvent) -> f32 {
        let info = self.contact_info();
        let maximum_impulse_force = self.real_friction_factor.get()
            * self.now_friction_pressure.get()
            * simulation_event.delta_time;
        if maximum_impulse_force < NumericLimits::FLOAT_RESOLUTION {
            return 0.0;
        }

        let mut reaction_solver = CoreReactionSolver::new();
        let mut impulses = FloatPoint::default();
        let first_core = info.contact_cores[0].get();
        let second_core = info.contact_cores[1].get();

        let friction_span_vectors = info.friction_span_vectors.get();
        reaction_solver.initialize_translation_world_space(
            first_core.as_ref(),
            second_core.as_ref(),
            &info.situation.contact_point_world_space.get(),
            &friction_span_vectors[0],
            &friction_span_vectors[1],
        );

        let friction_span_coordinates = self.friction_span_coordinates.get();
        let desired_velocity_x = friction_span_coordinates[0] * simulation_event.inverse_delta_time
            - reaction_solver.delta_velocity_direction_space.coordinates[0];
        let desired_velocity_y = friction_span_coordinates[1] * simulation_event.inverse_delta_time
            - reaction_solver.delta_velocity_direction_space.coordinates[1];

        let velocity_from_impulse = &reaction_solver.velocity_from_impulse_direction_space;

        let mut inverse_xx = 0.0f32;
        let mut inverse_xy = 0.0f32;
        let mut inverse_yx = 0.0f32;
        let mut inverse_yy = 0.0f32;

        let response_xx = velocity_from_impulse.get_element(0, 0);
        let response_xy = velocity_from_impulse.get_element(0, 1);
        let response_yy = velocity_from_impulse.get_element(1, 1);

        let invert_result = FloatMath::invert_2x2_matrix(
            response_xx,
            response_xy,
            response_xy,
            response_yy,
            &mut inverse_xx,
            &mut inverse_xy,
            &mut inverse_yx,
            &mut inverse_yy,
        );
        if invert_result != ResultCode::Success {
            return 0.0;
        }

        impulses.coordinates[0] = inverse_xx * desired_velocity_x + inverse_xy * desired_velocity_y;
        impulses.coordinates[1] = inverse_yx * desired_velocity_x + inverse_yy * desired_velocity_y;

        let squared_impulse: f32 = impulses.coordinates[0] * impulses.coordinates[0]
            + impulses.coordinates[1] * impulses.coordinates[1];

        if squared_impulse > maximum_impulse_force * maximum_impulse_force {
            let inverse_impulse_length = FloatMath::inverse_sqrt(squared_impulse);
            let clip_factor = maximum_impulse_force * inverse_impulse_length;
            impulses.coordinates[0] *= clip_factor;
            impulses.coordinates[1] *= clip_factor;
        }

        reaction_solver.exert_two_dimensional_impulse(
            first_core.as_ref(),
            second_core.as_ref(),
            &mut impulses,
        );

        let friction_span_coordinates = self.friction_span_coordinates.get();
        let mut energy =
            squared_impulse * simulation_event.delta_time * simulation_event.delta_time;
        energy *= friction_span_coordinates[0] * friction_span_coordinates[0]
            + friction_span_coordinates[1] * friction_span_coordinates[1];
        energy = 0.5 * energy.sqrt();
        let energy_difference = energy - self.old_dynamic_friction_energy.get();
        self.old_dynamic_friction_energy.set(energy);
        energy_difference
    }

    pub fn get_possible_friction_slide_way(&self) -> f32 {
        self.now_friction_pressure.get()
            * self.real_friction_factor.get()
            * self.inverse_worst_case_virtual_mass.get()
    }

    pub fn clip_pretension(&self, max_length: f32) {
        let mut friction_span_coordinates = self.friction_span_coordinates.get();
        let squared_spring_length = friction_span_coordinates[0] * friction_span_coordinates[0]
            + friction_span_coordinates[1] * friction_span_coordinates[1];
        if squared_spring_length > max_length * max_length + NumericLimits::FLOAT_RESOLUTION {
            let inverse_spring_length = FloatMath::inverse_sqrt(squared_spring_length);
            let shrink_factor = max_length * inverse_spring_length;
            friction_span_coordinates[0] *= shrink_factor;
            friction_span_coordinates[1] *= shrink_factor;
            self.friction_span_coordinates
                .set(friction_span_coordinates);
            self.break_status.set(ContactPointBreakStatus::NeedsRecheck);
        }
    }

    pub fn ease_the_friction_force(&self, ease_difference: &mut FloatPoint) {
        let info = self.contact_info();
        let friction_span_vectors = info.friction_span_vectors.get();
        let mut friction_span_coordinates = self.friction_span_coordinates.get();
        friction_span_coordinates[0] += ease_difference.dot_product(&friction_span_vectors[0]);
        friction_span_coordinates[1] += ease_difference.dot_product(&friction_span_vectors[1]);
        self.friction_span_coordinates
            .set(friction_span_coordinates);
    }

    pub fn delete(&self) {
        let first_synapse = self.get_synapse(0);
        first_synapse
            .owner_object
            .surface_manager
            .remove_reference_to_ledge();
        let second_synapse = self.get_synapse(1);
        second_synapse
            .owner_object
            .surface_manager
            .remove_reference_to_ledge();
        self.get_synapse(0).remove_from_object();
        self.get_synapse(1).remove_from_object();
    }

    pub fn calculate_worst_case_virtual_mass(&self) {
        let cores: [Rc<Core>; 2] = std::array::from_fn(|side_index| {
            self.get_synapse(side_index as i32)
                .owner_object
                .physical_core
                .get()
        });
        let worst_case_virtual_mass: f32 = if cores[0].physically_unmovable.get() {
            cores[1].calculate_worst_case_virtual_mass(
                &self.contact_info().contact_point_core_space.get()[1],
            )
        } else if cores[1].physically_unmovable.get() {
            cores[0].calculate_worst_case_virtual_mass(
                &self.contact_info().contact_point_core_space.get()[0],
            )
        } else {
            let mut core_virtual_masses = [0.0f32; 2];
            for side_index in 0..2 {
                core_virtual_masses[side_index] = cores[side_index]
                    .calculate_worst_case_virtual_mass(
                        &self.contact_info().contact_point_core_space.get()[side_index],
                    );
            }
            (core_virtual_masses[0] * core_virtual_masses[1])
                / (core_virtual_masses[0] + core_virtual_masses[1])
        };
        self.inverse_worst_case_virtual_mass
            .set(1.0 / worst_case_virtual_mass);
    }

    pub fn is_same_as(&self, min_distance: &MinDistance) -> bool {
        let own_first_synapse = self.get_synapse(0);
        let own_second_synapse = self.get_synapse(1);
        let other_first_synapse = min_distance.get_synapse(0);
        let other_second_synapse = min_distance.get_synapse(1);

        if Rc::ptr_eq(
            &own_first_synapse.owner_object,
            &other_first_synapse.linked_object(),
        ) && Rc::ptr_eq(
            &own_second_synapse.owner_object,
            &other_second_synapse.linked_object(),
        ) && own_first_synapse.is_same_as(&other_first_synapse)
            && own_second_synapse.is_same_as(&other_second_synapse)
        {
            return true;
        }
        if Rc::ptr_eq(
            &own_second_synapse.owner_object,
            &other_first_synapse.linked_object(),
        ) && Rc::ptr_eq(
            &own_first_synapse.owner_object,
            &other_second_synapse.linked_object(),
        ) && own_second_synapse.is_same_as(&other_first_synapse)
            && own_first_synapse.is_same_as(&other_second_synapse)
        {
            return true;
        }
        false
    }

    pub fn get_material_info(&self) -> [Rc<Material>; 2] {
        std::array::from_fn(|synapse_index| {
            let synapse = self.get_synapse(synapse_index as i32);
            if synapse.material_index() == 0 {
                synapse.owner_object.default_material()
            } else {
                Material::default_material()
            }
        })
    }

    pub fn read_materials_for_contact_situation(&self, info: &LongTermImpactSolver) {
        let first_object = self.get_synapse(0).owner_object.clone();
        let second_object = self.get_synapse(1).owner_object.clone();

        let materials = self.get_material_info();
        info.situation.materials[0].set(Some(materials[0].clone()));
        info.situation.materials[1].set(Some(materials[1].clone()));

        info.situation.objects[0].set(Some(first_object));
        info.situation.objects[1].set(Some(second_object));

        info.situation.compact_edges[0].set(Some(self.get_synapse(0).edge.clone()));
        info.situation.compact_edges[1].set(Some(self.get_synapse(1).edge.clone()));

        let mut impact = info.impact.get();
        impact.percent_energy_conservation = materials[0].elasticity * materials[1].elasticity;
        info.impact.set(impact);
        self.real_friction_factor
            .set(materials[0].friction * materials[1].friction);
    }

    fn get_rotation_speed_uncertainty(&self) -> f32 {
        let mut rotation_uncertainty = 0.0f32;
        for synapse_index in 0..2 {
            let core = self.contact_info().contact_cores[synapse_index].get();
            if let Some(core) = core {
                let synapse = self.get_synapse(synapse_index as i32);
                if synapse.status != SynapsePolygonStatus::Ball {
                    let mut squared_tangent = core.rotation_speed.get().squared_length() * 1.0
                        / Self::COLLISION_DETECTION_MIN_INVERSE_TIME
                        * 1.0
                        / Self::COLLISION_DETECTION_MIN_INVERSE_TIME;

                    let max_squared_tangent =
                        Self::MAX_ROTATION_UNCERTAINTY * Self::MAX_ROTATION_UNCERTAINTY;
                    if squared_tangent > max_squared_tangent {
                        squared_tangent = max_squared_tangent;
                    }
                    let angle = squared_tangent.sqrt();
                    let uncertain_distance = (1.0 - angle.cos()) * core.upper_limit_radius.get();

                    let uncertain_speed =
                        uncertain_distance * core.environment.get().inverse_delta_psi_time();

                    rotation_uncertainty += uncertain_speed;
                }
            }
        }
        rotation_uncertainty
    }

    pub fn get_rescue_speed_impact(&self, environment: &PhysicsEnvironment) -> f32 {
        let mut rescue_speed = 0.0f32;
        let gap_length = self.last_gap_length.get();
        if gap_length < MinDistanceSettings::instance().min_collision_distance.get() {
            rescue_speed = (MinDistanceSettings::instance().min_collision_distance.get()
                - gap_length)
                * environment.inverse_delta_psi_time();
        } else {
            let info = self.contact_info();
            let mut impact = info.impact.get();
            impact.rescue_speed_addon = 0.0;
            info.impact.set(impact);
        }
        let rotation_uncertainty = self.get_rotation_speed_uncertainty();
        rescue_speed += rotation_uncertainty;

        2.0 * rescue_speed
    }

    pub fn calculate_collision_distance(&self) {
        let info = self.contact_info();

        info.collision_time_is_valid.set(true);

        if self.last_gap_length.get()
            > MinDistanceSettings::instance()
                .max_distance_for_impact_system
                .get()
        {
            let mut impact = info.impact.get();
            impact.distance_reached_in_time = 1E20;
            info.impact.set(impact);
            return;
        }
        let environment = self.get_synapse(0).owner_object.environment.get();

        let rescue_speed_addon = self.get_rescue_speed_impact(&environment);
        let mut impact = info.impact.get();
        impact.rescue_speed_addon = rescue_speed_addon;
        info.impact.set(impact);
        let closing_speed = info.get_closing_speed();
        let mut impact = info.impact.get();
        impact.distance_reached_in_time = self.last_gap_length.get()
            - (closing_speed + impact.rescue_speed_addon * 0.5) * environment.delta_psi_time();
        info.impact.set(impact);
    }
}
