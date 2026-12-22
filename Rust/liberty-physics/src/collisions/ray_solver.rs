use std::rc::Rc;

use crate::collisions::{ClipFlags, OctreeManager, OctreeNode, RaySolverMinHash};
use crate::simulation::{Ball, ObjectType, PhysicsEnvironment, RealObject};
use crate::utility::{FixedArray2, FloatPoint, ResultCode};

pub type RaySolver = RaySolverMinHash;

impl RaySolverMinHash {
    pub const MAX_RAY_HITS: i32 = 256;

    pub fn base_reset(&self, start: &FloatPoint, normalized_direction: &FloatPoint, length: f32) {
        let mut ray_direction = self.ray_direction.get();
        ray_direction.set(normalized_direction);
        self.ray_direction.set(ray_direction);
        let mut ray_start_point = self.ray_start_point.get();
        ray_start_point.set(start);
        self.ray_start_point.set(ray_start_point);

        self.ray_length.set(length);

        let mut ray_center_point = self.ray_center_point.get();
        ray_center_point.set(&self.ray_start_point.get());
        ray_center_point
            .add_multiple_in_place(&self.ray_direction.get(), self.ray_length.get() * 0.5f32);
        self.ray_center_point.set(ray_center_point);

        let mut ray_end_point = self.ray_end_point.get();
        ray_end_point.add_multiple(
            &self.ray_start_point.get(),
            &self.ray_direction.get(),
            self.ray_length.get(),
        );
        self.ray_end_point.set(ray_end_point);
    }

    pub fn check_ray_against_sphere(
        &self,
        sphere_center_world_space: &FloatPoint,
        sphere_radius: f32,
    ) -> bool {
        let mut center_offset = FloatPoint::default();
        let radius_sum = self.ray_length.get() * 0.5f32 + sphere_radius;
        center_offset.subtract(sphere_center_world_space, &self.ray_center_point.get());

        if center_offset.squared_length() >= radius_sum * radius_sum {
            return false;
        }

        let mut cross_product = FloatPoint::default();
        cross_product.calculate_cross_product(&self.ray_direction.get(), &center_offset);

        let squared_ray_distance = cross_product.squared_length();

        let collision_distance = sphere_radius;

        squared_ray_distance < collision_distance * collision_distance
    }

    pub fn check_ray_against_square(
        &self,
        plane_distance: f32,
        ray_axis_length: f32,
        min_corner: &FloatPoint,
        max_corner: &FloatPoint,
        first_axis: i32,
        second_axis: i32,
    ) -> bool {
        let mut axes: FixedArray2<i16> = Default::default();
        axes[0] = first_axis as i16;
        axes[1] = second_axis as i16;

        let ray_start_point = self.ray_start_point.get();
        let ray_direction = self.ray_direction.get();
        let mut axis_index = 1;
        while axis_index >= 0 {
            let axis = axes[axis_index as usize] as usize;
            let scaled_ray_offset =
                plane_distance * self.ray_length.get() * ray_direction.coordinates[axis];
            if (scaled_ray_offset
                < (min_corner.coordinates[axis] - ray_start_point.coordinates[axis])
                    * ray_axis_length)
                || (scaled_ray_offset
                    > (max_corner.coordinates[axis] - ray_start_point.coordinates[axis])
                        * ray_axis_length)
            {
                return false;
            }
            axis_index -= 1;
        }

        true
    }

    pub fn check_ray_against_cube(
        &self,
        left_upper_front_corner: &FloatPoint,
        right_lower_back_corner: &FloatPoint,
    ) -> bool {
        let mut start_point_flags = ClipFlags::NONE;
        let mut end_point_flags = ClipFlags::NONE;

        let ray_start_point = self.ray_start_point.get();
        let ray_end_point = self.ray_end_point.get();

        if ray_start_point.coordinates[0] < left_upper_front_corner.coordinates[0] {
            start_point_flags = ClipFlags::LEFT;
        } else if ray_start_point.coordinates[0] > right_lower_back_corner.coordinates[0] {
            start_point_flags = ClipFlags::RIGHT;
        }

        if ray_start_point.coordinates[1] < left_upper_front_corner.coordinates[1] {
            start_point_flags |= ClipFlags::ABOVE;
        } else if ray_start_point.coordinates[1] > right_lower_back_corner.coordinates[1] {
            start_point_flags |= ClipFlags::BELOW;
        }

        if ray_start_point.coordinates[2] < left_upper_front_corner.coordinates[2] {
            start_point_flags |= ClipFlags::FRONT;
        } else if ray_start_point.coordinates[2] > right_lower_back_corner.coordinates[2] {
            start_point_flags |= ClipFlags::BEHIND;
        }

        if start_point_flags.is_empty() {
            return true;
        }

        if ray_end_point.coordinates[0] < left_upper_front_corner.coordinates[0] {
            end_point_flags = ClipFlags::LEFT;
        } else if ray_end_point.coordinates[0] > right_lower_back_corner.coordinates[0] {
            end_point_flags = ClipFlags::RIGHT;
        }

        if ray_end_point.coordinates[1] < left_upper_front_corner.coordinates[1] {
            end_point_flags |= ClipFlags::ABOVE;
        } else if ray_end_point.coordinates[1] > right_lower_back_corner.coordinates[1] {
            end_point_flags |= ClipFlags::BELOW;
        }

        if ray_end_point.coordinates[2] < left_upper_front_corner.coordinates[2] {
            end_point_flags |= ClipFlags::FRONT;
        } else if ray_end_point.coordinates[2] > right_lower_back_corner.coordinates[2] {
            end_point_flags |= ClipFlags::BEHIND;
        }

        if end_point_flags.is_empty() {
            return true;
        }

        if !(start_point_flags & end_point_flags).is_empty() {
            return false;
        }

        if !(start_point_flags & ClipFlags::FRONT).is_empty()
            && (end_point_flags & ClipFlags::FRONT).is_empty()
        {
            let plane_distance =
                left_upper_front_corner.coordinates[2] - ray_start_point.coordinates[2];
            let ray_axis_length = ray_end_point.coordinates[2] - ray_start_point.coordinates[2];
            let square_max_corner = FloatPoint::new(
                right_lower_back_corner.coordinates[0],
                right_lower_back_corner.coordinates[1],
                left_upper_front_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                left_upper_front_corner,
                &square_max_corner,
                0,
                1,
            );
            if hit {
                return true;
            }
        }
        if !(start_point_flags & ClipFlags::RIGHT).is_empty()
            && (end_point_flags & ClipFlags::RIGHT).is_empty()
        {
            let plane_distance =
                ray_start_point.coordinates[0] - right_lower_back_corner.coordinates[0];
            let ray_axis_length = ray_start_point.coordinates[0] - ray_end_point.coordinates[0];
            let square_min_corner = FloatPoint::new(
                right_lower_back_corner.coordinates[0],
                left_upper_front_corner.coordinates[1],
                left_upper_front_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                &square_min_corner,
                right_lower_back_corner,
                1,
                2,
            );
            if hit {
                return true;
            }
        }
        if !(start_point_flags & ClipFlags::BEHIND).is_empty()
            && (end_point_flags & ClipFlags::BEHIND).is_empty()
        {
            let plane_distance =
                ray_start_point.coordinates[2] - right_lower_back_corner.coordinates[2];
            let ray_axis_length = ray_start_point.coordinates[2] - ray_end_point.coordinates[2];
            let square_min_corner = FloatPoint::new(
                left_upper_front_corner.coordinates[0],
                left_upper_front_corner.coordinates[1],
                right_lower_back_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                &square_min_corner,
                right_lower_back_corner,
                0,
                1,
            );
            if hit {
                return true;
            }
        }
        if !(start_point_flags & ClipFlags::LEFT).is_empty()
            && (end_point_flags & ClipFlags::LEFT).is_empty()
        {
            let plane_distance =
                left_upper_front_corner.coordinates[0] - ray_start_point.coordinates[0];
            let ray_axis_length = ray_end_point.coordinates[0] - ray_start_point.coordinates[0];
            let square_max_corner = FloatPoint::new(
                left_upper_front_corner.coordinates[0],
                right_lower_back_corner.coordinates[1],
                right_lower_back_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                left_upper_front_corner,
                &square_max_corner,
                1,
                2,
            );
            if hit {
                return true;
            }
        }
        if !(start_point_flags & ClipFlags::ABOVE).is_empty()
            && (end_point_flags & ClipFlags::ABOVE).is_empty()
        {
            let plane_distance =
                left_upper_front_corner.coordinates[1] - ray_start_point.coordinates[1];
            let ray_axis_length = ray_end_point.coordinates[1] - ray_start_point.coordinates[1];
            let square_max_corner = FloatPoint::new(
                right_lower_back_corner.coordinates[0],
                left_upper_front_corner.coordinates[1],
                right_lower_back_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                left_upper_front_corner,
                &square_max_corner,
                0,
                2,
            );
            if hit {
                return true;
            }
        }
        if !(start_point_flags & ClipFlags::BELOW).is_empty()
            && (end_point_flags & ClipFlags::BELOW).is_empty()
        {
            let plane_distance =
                ray_start_point.coordinates[1] - right_lower_back_corner.coordinates[1];
            let ray_axis_length = ray_start_point.coordinates[1] - ray_end_point.coordinates[1];
            let square_min_corner = FloatPoint::new(
                left_upper_front_corner.coordinates[0],
                right_lower_back_corner.coordinates[1],
                left_upper_front_corner.coordinates[2],
            );
            let hit = self.check_ray_against_square(
                plane_distance,
                ray_axis_length,
                &square_min_corner,
                right_lower_back_corner,
                0,
                2,
            );
            if hit {
                return true;
            }
        }

        false
    }

    pub fn check_ray_against_ball(&self, ball: &Rc<Ball>) {
        let object_cache = ball.get_cache_object_no_lock();
        let mut center_world_space = FloatPoint::default();
        center_world_space.set(&object_cache.world_from_object.get().translation);

        let ray_start_point = self.ray_start_point.get();
        let ray_direction = self.ray_direction.get();

        let squared_sphere_radius = ball.extra_radius.get() * ball.extra_radius.get();
        let squared_start_distance = ray_start_point.squared_distance_to(&center_world_space);
        if squared_start_distance < squared_sphere_radius {
            return;
        }

        let mut quadratic_coefficients = FloatPoint::default();
        let start_offset = ray_start_point - center_world_space;

        quadratic_coefficients.coordinates[0] = 1.0f32;
        quadratic_coefficients.coordinates[1] = 2.0f32 * start_offset.dot_product(&ray_direction);
        quadratic_coefficients.coordinates[2] = squared_start_distance - squared_sphere_radius;

        let mut solution = FloatPoint::default();
        solution.solve_quadratic_equation_accurate(&quadratic_coefficients);
        if solution.coordinates[0] < 0.0f32 {
            return;
        }
        let mut hit_distance = solution.coordinates[1];
        if hit_distance < 0.0f32 {
            hit_distance = solution.coordinates[2];
            if hit_distance < 0.0f32 {
                return;
            }
        }

        let surface_hit_point = ray_start_point + ray_direction * hit_distance;
        let mut hit_surface_normal = surface_hit_point - center_world_space;
        if hit_surface_normal.normalize() != ResultCode::Success {
            hit_surface_normal.set_xyz(1.0f32, 0.0f32, 0.0f32);
        }

        self.add_hit_object(ball, None, hit_distance, &mut hit_surface_normal);
    }

    pub fn check_ray_against_object(&self, real_object: &Rc<RealObject>) {
        let object_type = real_object.object_type.get();
        match object_type {
            ObjectType::Ball => {
                let ball = real_object.to_ball();
                self.check_ray_against_ball(&ball);
            }
            ObjectType::Polygon => {
                let polygon = real_object.to_polygon();
                let surface_manager = polygon.surface_manager.clone();
                surface_manager.insert_all_ledges_hitting_ray(&self.rc(), &polygon);
            }
            _ => {}
        }
    }

    pub fn check_ray_against_node(
        &self,
        node: &Rc<OctreeNode>,
        octree_manager: &Rc<OctreeManager>,
    ) {
        let mut left_upper_front_corner = FloatPoint::default();
        let mut right_lower_back_corner = FloatPoint::default();
        let mut cube_size = 0.0f32;
        octree_manager.get_left_upper_front_corner_world_space(
            node,
            &mut left_upper_front_corner,
            &mut cube_size,
        );
        right_lower_back_corner.set_xyz(
            left_upper_front_corner.coordinates[0] + cube_size,
            left_upper_front_corner.coordinates[1] + cube_size,
            left_upper_front_corner.coordinates[2] + cube_size,
        );
        let ray_hits_cube =
            self.check_ray_against_cube(&left_upper_front_corner, &right_lower_back_corner);
        if !ray_hits_cube {
            return;
        }

        let mut element_index = node.elements.borrow().len() as i32 - 1;
        while element_index >= 0 {
            let element = node.elements.borrow()[element_index as usize].clone();

            let real_object = element.real_object.get();
            let core = real_object.physical_core.get();
            let mut object_center = FloatPoint::default();
            object_center.set(&core.world_from_core_last_psi.get().translation);

            let ray_hits_sphere =
                self.check_ray_against_sphere(&object_center, core.upper_limit_radius.get());
            if ray_hits_sphere {
                self.check_ray_against_object(&real_object);
            }
            element_index -= 1;
        }

        let mut child_index = node.children.borrow().len() as i32 - 1;
        while child_index >= 0 {
            let child_node = node.children.borrow()[child_index as usize].clone();
            self.check_ray_against_node(&child_node, octree_manager);
            child_index -= 1;
        }
    }

    pub fn check_ray_against_all_objects_in_simulation(
        &self,
        environment: &Rc<PhysicsEnvironment>,
    ) {
        let octree_manager = environment.octree_manager.clone();
        let Some(root_node) = octree_manager.root.get() else {
            return;
        };

        self.check_ray_against_node(&root_node, &octree_manager);
    }
}
