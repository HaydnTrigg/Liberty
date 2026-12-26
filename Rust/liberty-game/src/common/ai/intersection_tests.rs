use crate::common::ai::BoxExtents;
use crate::common::ai::PathfindManagerCapsule;
use glam::{Affine3, Mat3, Vec3, Vec3Swizzles};
use std::rc::Rc;

pub struct IntersectionTests;

impl IntersectionTests {
    pub fn intersect_sphere(
        origin: Vec3,
        direction: Vec3,
        center: Vec3,
        radius: f32,
    ) -> (bool, f32) {
        let to_center = center - origin;
        let along_ray = to_center.dot(direction);
        let discriminant = along_ray * along_ray - to_center.length_squared() + radius * radius;
        if discriminant >= 0.0 {
            let root = discriminant.sqrt();
            let near_distance = along_ray - root;
            let far_distance = along_ray + root;
            if near_distance < 0.0 {
                if far_distance >= 0.0 {
                    return (true, far_distance);
                }
            } else if far_distance < 0.0 {
                return (true, near_distance);
            } else {
                return (true, near_distance.min(far_distance));
            }
        }
        (false, 0.0)
    }
    pub fn intersect_box(
        origin: Vec3,
        direction: Vec3,
        transform: Affine3,
        extents: BoxExtents,
        hit: &mut Vec3,
    ) -> (bool, bool) {
        let r#box = IntersectionTestsOrientedBox::new(transform, extents);

        let offset = origin - r#box.center;
        let to_box_axes = r#box.axes.transpose();
        let direction_dot_axis = to_box_axes * direction;
        let abs_direction_dot_axis = direction_dot_axis.abs();
        let offset_dot_axis = to_box_axes * offset;
        if (offset_dot_axis.abs().cmpgt(r#box.half_extents)
            & (offset_dot_axis * direction_dot_axis).cmpge(Vec3::ZERO))
        .any()
        {
            return (false, false);
        }

        let cross_dot_axis = to_box_axes * direction.cross(offset);
        let cross_radius = r#box.half_extents.yzx() * abs_direction_dot_axis.zxy()
            + r#box.half_extents.zxy() * abs_direction_dot_axis.yzx();
        if cross_dot_axis.abs().cmpgt(cross_radius).any() {
            return (false, false);
        }

        let mut point_count = 0;
        let mut points = [Vec3::default(); 2];
        IntersectionTests::find_ray_box_points(
            origin,
            direction,
            r#box,
            &mut point_count,
            &mut points,
        );
        if point_count == 1 {
            *hit = points[0];
            return (true, true);
        }

        *hit = if origin.distance_squared(points[0]) < origin.distance_squared(points[1]) {
            points[0]
        } else {
            points[1]
        };
        (true, false)
    }
    pub fn boxes_collide(
        transform_a: Affine3,
        extents_a: BoxExtents,
        transform_b: Affine3,
        extents_b: BoxExtents,
    ) -> bool {
        let oriented_a = IntersectionTestsOrientedBox::new(transform_a, extents_a);
        let oriented_b = IntersectionTestsOrientedBox::new(transform_b, extents_b);
        IntersectionTests::oriented_boxes_overlap(oriented_a, oriented_b)
    }
    pub fn intersect_capsule(
        origin: Vec3,
        direction: Vec3,
        capsule: &Rc<PathfindManagerCapsule>,
        hit: &mut Vec3,
    ) -> bool {
        let mut hit_parameters = [0.0f32; 2];
        let hit_count = IntersectionTests::find_capsule_intersections(
            origin,
            direction,
            capsule,
            &mut hit_parameters,
        );
        let mut front_hit_count = 0usize;
        let mut points = [Vec3::default(); 2];
        for &parameter in &hit_parameters[..hit_count as usize] {
            if parameter >= 0.0 {
                points[front_hit_count] = parameter * direction + origin;
                front_hit_count += 1;
            }
        }
        *hit = points[0];
        front_hit_count > 0
    }
    pub fn in_capsule(point: Vec3, capsule: &Rc<PathfindManagerCapsule>) -> bool {
        let start = capsule.axis.start.get();
        let delta = capsule.axis.delta.get();
        let mut offset = point - start;
        let mut along_axis = offset.dot(delta);
        if along_axis > 0.0 {
            let axis_length_squared = delta.length_squared();
            if along_axis >= axis_length_squared {
                offset -= delta;
            } else {
                along_axis /= axis_length_squared;
                offset -= along_axis * delta;
            }
        }
        let radius = capsule.radius.get();
        offset.length_squared() <= radius * radius
    }
    pub fn clip_to_slab(denominator: f32, numerator: f32, entry: &mut f32, exit: &mut f32) -> bool {
        if denominator > 0.0 {
            if numerator > denominator * *exit {
                return false;
            }
            if numerator > denominator * *entry {
                *entry = numerator / denominator;
            }
            return true;
        }
        if denominator < 0.0 {
            if numerator > denominator * *entry {
                return false;
            }
            if numerator > denominator * *exit {
                *exit = numerator / denominator;
            }
            return true;
        }
        numerator <= 0.0
    }
    pub fn clip_line_to_box(
        origin: Vec3,
        direction: Vec3,
        half_extents: Vec3,
        entry: &mut f32,
        exit: &mut f32,
    ) -> bool {
        let original_entry = *entry;
        let original_exit = *exit;

        let not_entirely_clipped = (0..3).all(|axis| {
            IntersectionTests::clip_to_slab(
                direction[axis],
                -origin[axis] - half_extents[axis],
                entry,
                exit,
            ) && IntersectionTests::clip_to_slab(
                -direction[axis],
                origin[axis] - half_extents[axis],
                entry,
                exit,
            )
        });

        not_entirely_clipped && (*entry != original_entry || *exit != original_exit)
    }
    pub fn find_ray_box_points(
        origin: Vec3,
        direction: Vec3,
        r#box: IntersectionTestsOrientedBox,
        point_count: &mut i32,
        points: &mut [Vec3],
    ) {
        let to_box_axes = r#box.axes.transpose();
        let box_origin = to_box_axes * (origin - r#box.center);
        let box_direction = to_box_axes * direction;

        let mut entry = 0.0f32;
        let mut exit = f32::MAX;
        let intersects = IntersectionTests::clip_line_to_box(
            box_origin,
            box_direction,
            r#box.half_extents,
            &mut entry,
            &mut exit,
        );

        if intersects {
            if entry > 0.0 {
                *point_count = 2;
                points[0] = entry * direction + origin;
                points[1] = exit * direction + origin;
            } else {
                *point_count = 1;
                points[0] = exit * direction + origin;
            }
        } else {
            *point_count = 0;
        }
    }
    pub fn oriented_boxes_overlap(
        box_a: IntersectionTestsOrientedBox,
        box_b: IntersectionTestsOrientedBox,
    ) -> bool {
        let center_offset = box_b.center - box_a.center;
        let rotation = box_a.axes.transpose() * box_b.axes;
        let abs_rotation = rotation.abs();
        let extents_a = box_a.half_extents;
        let extents_b = box_b.half_extents;

        let offset_in_a = box_a.axes.transpose() * center_offset;
        if offset_in_a
            .abs()
            .cmpgt(extents_a + abs_rotation * extents_b)
            .any()
        {
            return false;
        }

        let offset_in_b = box_b.axes.transpose() * center_offset;
        if offset_in_b
            .abs()
            .cmpgt(abs_rotation.transpose() * extents_a + extents_b)
            .any()
        {
            return false;
        }

        let rows = rotation.transpose();
        let abs_rows = abs_rotation.transpose();
        for axis in 0..3 {
            let next = (axis + 1) % 3;
            let previous = (axis + 2) % 3;
            let center_distance = (rows.col(next) * offset_in_a[previous]
                - rows.col(previous) * offset_in_a[next])
                .abs();
            let radius_a =
                abs_rows.col(previous) * extents_a[next] + abs_rows.col(next) * extents_a[previous];
            let radius_b = extents_b.yzx() * abs_rows.col(axis).zxy()
                + extents_b.zxy() * abs_rows.col(axis).yzx();
            if center_distance.cmpgt(radius_a + radius_b).any() {
                return false;
            }
        }
        true
    }
    pub fn generate_orthonormal_basis(
        first_perpendicular: &mut Vec3,
        second_perpendicular: &mut Vec3,
        axis: &mut Vec3,
        axis_is_unit_length: bool,
    ) {
        if !axis_is_unit_length {
            *axis = axis.normalize();
        }

        if axis.x.abs() >= axis.y.abs() {
            *first_perpendicular = Vec3::new(-axis.z, 0.0, axis.x) * axis.xz().length_recip();
        } else {
            *first_perpendicular = Vec3::new(0.0, axis.z, -axis.y) * axis.yz().length_recip();
        }

        *second_perpendicular = axis.cross(*first_perpendicular);
    }
    pub fn find_capsule_intersections(
        origin: Vec3,
        direction: Vec3,
        capsule: &Rc<PathfindManagerCapsule>,
        hit_parameters: &mut [f32],
    ) -> i32 {
        let mut first_perpendicular = Vec3::default();
        let mut second_perpendicular = Vec3::default();
        let mut axis = capsule.axis.delta.get();
        let axis_length = axis.length();
        axis = axis.normalize();
        IntersectionTests::generate_orthonormal_basis(
            &mut first_perpendicular,
            &mut second_perpendicular,
            &mut axis,
            true,
        );
        let to_local = Mat3::from_cols(first_perpendicular, second_perpendicular, axis).transpose();
        let local_direction = to_local * direction;
        let inverse_direction_length = local_direction.length_recip();
        let local_origin = to_local * (origin - capsule.axis.start.get());
        let radius_squared = capsule.radius.get() * capsule.radius.get();

        let mut root;
        let mut line_parameter;
        let mut height;

        if local_direction.z.abs() >= 1.0 {
            height = radius_squared - local_origin.xy().length_squared();
            if height >= 0.0 {
                root = height.sqrt();
                hit_parameters[0] = -(local_origin.z + root) * inverse_direction_length;
                hit_parameters[1] =
                    (axis_length - local_origin.z + root) * inverse_direction_length;
                return 2;
            }
            return 0;
        }

        let quadratic_a = local_direction.xy().length_squared();
        let mut quadratic_b = local_origin.xy().dot(local_direction.xy());
        let mut quadratic_c = local_origin.xy().length_squared() - radius_squared;
        let mut discriminant = quadratic_b * quadratic_b - quadratic_a * quadratic_c;
        if discriminant < 0.0 {
            return 0;
        }

        let mut parameter_count = 0usize;

        if discriminant > 0.0 {
            root = discriminant.sqrt();
            let inverse_a = 1.0 / quadratic_a;
            line_parameter = (-quadratic_b - root) * inverse_a;
            height = local_origin.z + line_parameter * local_direction.z;
            if 0.0 <= height && height <= axis_length {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
            }

            line_parameter = (-quadratic_b + root) * inverse_a;
            height = local_origin.z + line_parameter * local_direction.z;
            if 0.0 <= height && height <= axis_length {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
            }

            if parameter_count == 2 {
                return 2;
            }
        } else {
            line_parameter = -quadratic_b / quadratic_a;
            height = local_origin.z + line_parameter * local_direction.z;
            if 0.0 <= height && height <= axis_length {
                hit_parameters[0] = line_parameter * inverse_direction_length;
                return 1;
            }
        }

        quadratic_b += local_origin.z * local_direction.z;
        quadratic_c += local_origin.z * local_origin.z;
        discriminant = quadratic_b * quadratic_b - quadratic_c;
        if discriminant > 0.0 {
            root = discriminant.sqrt();
            line_parameter = -quadratic_b - root;
            height = local_origin.z + line_parameter * local_direction.z;
            if height <= 0.0 {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }

            line_parameter = -quadratic_b + root;
            height = local_origin.z + line_parameter * local_direction.z;
            if height <= 0.0 {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }
        } else if discriminant == 0.0 {
            line_parameter = -quadratic_b;
            height = local_origin.z + line_parameter * local_direction.z;
            if height <= 0.0 {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }
        }

        quadratic_b -= local_direction.z * axis_length;
        quadratic_c += axis_length * (axis_length - 2.0 * local_origin.z);
        discriminant = quadratic_b * quadratic_b - quadratic_c;
        if discriminant > 0.0 {
            root = discriminant.sqrt();
            line_parameter = -quadratic_b - root;
            height = local_origin.z + line_parameter * local_direction.z;
            if height >= axis_length {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }

            line_parameter = -quadratic_b + root;
            height = local_origin.z + line_parameter * local_direction.z;
            if height >= axis_length {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }
        } else if discriminant == 0.0 {
            line_parameter = -quadratic_b;
            height = local_origin.z + line_parameter * local_direction.z;
            if height >= axis_length {
                hit_parameters[parameter_count] = line_parameter * inverse_direction_length;
                parameter_count += 1;
                if parameter_count == 2 {
                    return 2;
                }
            }
        }

        parameter_count as i32
    }
}

#[derive(Clone, Copy)]
pub struct IntersectionTestsOrientedBox {
    pub center: Vec3,
    pub axes: Mat3,
    pub half_extents: Vec3,
}

impl IntersectionTestsOrientedBox {
    pub fn new(transform: Affine3, extents: BoxExtents) -> Self {
        let half_extents = (extents.high - extents.low).abs() * 0.5;
        Self {
            center: transform.transform_point3(extents.low + half_extents),
            axes: transform.matrix3,
            half_extents,
        }
    }
}
