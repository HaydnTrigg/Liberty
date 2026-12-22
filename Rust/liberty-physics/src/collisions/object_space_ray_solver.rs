use std::rc::Rc;

use crate::collisions::{
    CompactEdge, CompactLedge, CompactLedgeSolver, CompactLedgeTreeNode, RaySolver,
    UnscaledQrResult,
};
use crate::simulation::RealObject;
use crate::surface_managers::{CompactSurface, PartPresence};
use crate::utility::{FloatPoint, NumericLimits, WeakLink};

pub struct ObjectSpaceRaySolver {
    pub ray_start_point: FloatPoint,
    pub ray_center_point: FloatPoint,
    pub ray_end_point: FloatPoint,
    pub ray_direction: FloatPoint,
    pub hit_listener: Rc<RaySolver>,
    pub target_object: WeakLink<RealObject>,
    pub ray_length: f32,
    pub mask: Option<Rc<dyn PartPresence>>,
}

impl ObjectSpaceRaySolver {
    pub fn check_ray_against_sphere_object_space(
        &self,
        sphere_center_object_space: &FloatPoint,
        sphere_radius: f32,
    ) -> bool {
        let mut center_offset = FloatPoint::default();
        let mut squared_radius_sum = self.ray_length * 0.5f32 + sphere_radius;
        let squared_sphere_radius = sphere_radius * sphere_radius;
        squared_radius_sum *= squared_radius_sum;
        center_offset.subtract(sphere_center_object_space, &self.ray_center_point);
        let squared_center_distance = center_offset.squared_length();
        if squared_center_distance >= squared_radius_sum {
            return false;
        }
        if squared_center_distance < squared_sphere_radius {
            return true;
        }

        let mut cross_product = FloatPoint::default();
        cross_product.calculate_cross_product(&self.ray_direction, &center_offset);

        let squared_ray_distance = cross_product.squared_length();

        let collision_distance = sphere_radius;

        (collision_distance * collision_distance - squared_ray_distance) >= -0.01f32
    }

    pub fn check_ray_against_compact_ledge_object_space(
        &self,
        ledge_to_compare: &Rc<CompactLedge>,
    ) -> bool {
        if let Some(mask) = &self.mask
            && !mask.part_present(ledge_to_compare.client_data() as u32)
        {
            return false;
        }

        let triangle_count = ledge_to_compare.triangle_count();

        if triangle_count == 2 {
            let first_triangle = ledge_to_compare.first_triangle();
            let first_edge = first_triangle.first_edge();

            let mut hesse_normal_object_space = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                &first_edge,
                ledge_to_compare,
                &mut hesse_normal_object_space,
            );

            let plane_point =
                CompactLedgeSolver::get_object_coordinates(&first_edge, ledge_to_compare);

            let plane_offset = hesse_normal_object_space.dot_product(&plane_point);
            let start_height =
                self.ray_start_point.dot_product(&hesse_normal_object_space) - plane_offset;
            let end_height =
                self.ray_end_point.dot_product(&hesse_normal_object_space) - plane_offset;

            if start_height * end_height >= 0.0f32 {
                return false;
            }

            let hit_fraction = start_height / (start_height - end_height);
            let mut intersection_point = FloatPoint::default();
            intersection_point.set_interpolate(
                &self.ray_start_point,
                &self.ray_end_point,
                hit_fraction,
            );

            let mut qr_result = UnscaledQrResult::default();
            CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
                ledge_to_compare,
                &first_edge,
                &intersection_point,
                &mut qr_result,
            );

            if qr_result.is_outside() {
                return false;
            }

            if start_height < 0.0f32 {
                hesse_normal_object_space.multiply(-1.0f32);
            }
            hesse_normal_object_space.normalize();
            self.hit_listener.add_hit_object(
                &self.target_object.get(),
                Some(ledge_to_compare),
                hit_fraction * self.ray_length,
                &mut hesse_normal_object_space,
            );
            return true;
        }

        let mut ray_start = FloatPoint::default();
        let mut ray_direction_object_space = FloatPoint::default();

        ray_start.set(&self.ray_start_point);
        ray_direction_object_space.set(&self.ray_direction);

        let mut start_edge: Option<Rc<CompactEdge>> = None;
        let mut triangle_index = 0;
        while triangle_index < triangle_count {
            let triangle = ledge_to_compare.get_triangle(triangle_index);
            let triangle_edge = triangle.first_edge();
            let mut hesse_normal_object_space = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                &triangle_edge,
                ledge_to_compare,
                &mut hesse_normal_object_space,
            );
            triangle_index += 1;

            let direction_dot = hesse_normal_object_space.dot_product(&ray_direction_object_space);

            if direction_dot > -NumericLimits::DOUBLE_RESOLUTION {
                continue;
            }

            let plane_point =
                CompactLedgeSolver::get_object_coordinates(&triangle_edge, ledge_to_compare);
            let plane_offset = hesse_normal_object_space.dot_product(&plane_point);
            let start_height =
                self.ray_start_point.dot_product(&hesse_normal_object_space) - plane_offset;
            if start_height > 0.0f32 {
                let end_height =
                    self.ray_end_point.dot_product(&hesse_normal_object_space) - plane_offset;
                if end_height > 0.0f32 {
                    return false;
                }
                start_edge = Some(triangle_edge);
                break;
            }
        }

        let Some(start_edge) = start_edge else {
            return false;
        };

        let mut edge = start_edge;
        let mut remaining_triangles = ledge_to_compare.triangle_count();
        loop {
            remaining_triangles -= 1;
            if remaining_triangles < 0 {
                break;
            }
            let mut hesse_normal_object_space = FloatPoint::default();
            CompactLedgeSolver::calculate_object_hesse_not_normalized(
                &edge,
                ledge_to_compare,
                &mut hesse_normal_object_space,
            );

            let direction_dot = hesse_normal_object_space.dot_product(&ray_direction_object_space);
            if direction_dot > -NumericLimits::DOUBLE_RESOLUTION {
                return false;
            }
            let plane_point = CompactLedgeSolver::get_object_coordinates(&edge, ledge_to_compare);

            let plane_offset = hesse_normal_object_space.dot_product(&plane_point);
            let start_height =
                self.ray_start_point.dot_product(&hesse_normal_object_space) - plane_offset;
            let end_height =
                self.ray_end_point.dot_product(&hesse_normal_object_space) - plane_offset;

            if start_height * end_height >= 0.0f32 {
                return false;
            }

            let mut hit_distance = start_height / (start_height - end_height);
            let mut intersection_point = FloatPoint::default();
            intersection_point.set_interpolate(
                &self.ray_start_point,
                &self.ray_end_point,
                hit_distance,
            );

            let mut qr_result = UnscaledQrResult::default();
            CompactLedgeSolver::calculate_unscaled_qr_values_in_triangle_space(
                ledge_to_compare,
                &edge,
                &intersection_point,
                &mut qr_result,
            );

            let mut moved = false;
            let mut candidate_edge = edge.clone();
            let mut edge_index = 0;
            while edge_index < 3 {
                if qr_result.checks[edge_index] > 0.0f32 {
                    candidate_edge = candidate_edge.next();
                    edge_index += 1;
                    continue;
                }
                edge = candidate_edge.opposite();
                moved = true;
                break;
            }
            if moved {
                continue;
            }

            hit_distance *= self.ray_length;
            hesse_normal_object_space.normalize();
            self.hit_listener.add_hit_object(
                &self.target_object.get(),
                Some(ledge_to_compare),
                hit_distance,
                &mut hesse_normal_object_space,
            );
            return true;
        }

        false
    }

    pub fn check_ray_against_ledge_tree_node_object_space(&self, node: &Rc<CompactLedgeTreeNode>) {
        let mut center = FloatPoint::default();
        center.set_slice(&node.center.coordinates);
        let ray_hits_sphere = self.check_ray_against_sphere_object_space(&center, node.radius);
        if !ray_hits_sphere {
            return;
        }

        if node.is_terminal() {
            let ledge = node.compact_ledge();
            self.check_ray_against_compact_ledge_object_space(&ledge);
            return;
        }

        self.check_ray_against_ledge_tree_node_object_space(&node.left_son());
        self.check_ray_against_ledge_tree_node_object_space(&node.right_son());
    }

    pub fn check_ray_against_compact_surface_object_space(
        &self,
        compact_surface_to_compare: &Rc<CompactSurface>,
    ) {
        let root_node = compact_surface_to_compare.ledge_tree_root.clone();
        self.check_ray_against_ledge_tree_node_object_space(&root_node);
    }

    pub fn new(ray_solver: &Rc<RaySolver>, real_object: &Rc<RealObject>) -> ObjectSpaceRaySolver {
        let mut solver = ObjectSpaceRaySolver {
            ray_start_point: FloatPoint::default(),
            ray_center_point: FloatPoint::default(),
            ray_end_point: FloatPoint::default(),
            ray_direction: FloatPoint::default(),
            hit_listener: ray_solver.clone(),
            target_object: WeakLink::new(real_object),
            ray_length: 0.0,
            mask: None,
        };
        solver.reset(ray_solver, real_object);
        solver
    }

    pub fn new_masked(
        ray_solver: &Rc<RaySolver>,
        real_object: &Rc<RealObject>,
        mask: Rc<dyn PartPresence>,
    ) -> ObjectSpaceRaySolver {
        let mut solver = ObjectSpaceRaySolver::new(ray_solver, real_object);
        solver.mask = Some(mask);
        solver
    }

    pub fn reset(&mut self, ray_solver: &Rc<RaySolver>, real_object: &Rc<RealObject>) {
        self.target_object.set(real_object.clone());
        self.hit_listener = ray_solver.clone();

        let object_cache = self.target_object.get().get_cache_object_no_lock();

        object_cache.transform_position_to_object_coords(
            &ray_solver.ray_start_point.get(),
            &mut self.ray_start_point,
        );
        object_cache.transform_vector_to_object_coords(
            &ray_solver.ray_direction.get(),
            &mut self.ray_direction,
        );
        self.ray_length = ray_solver.ray_length.get();
        let ray_start_point = self.ray_start_point;
        let ray_direction = self.ray_direction;
        self.ray_end_point
            .add_multiple(&ray_start_point, &ray_direction, self.ray_length);
        self.ray_center_point.set(&ray_start_point);
        self.ray_center_point
            .add_multiple_in_place(&ray_direction, self.ray_length * 0.5f32);
    }
}
