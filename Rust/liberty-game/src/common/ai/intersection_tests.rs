use crate::common::ai::BoxExtents;
use crate::common::ai::PathfindManagerCapsule;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cmp::Ordering;
use std::ops::Index;
use std::ops::IndexMut;
use std::rc::Rc;

pub struct IntersectionTests;

impl IntersectionTests {
    pub fn intersect_sphere(
        origin: Vector,
        direction: Vector,
        center: Vector,
        radius: f32,
    ) -> (bool, f32) {
        let to_center = center - origin;
        let along_ray = Vector::dot(to_center, direction);
        let discriminant = along_ray * along_ray - to_center.magnitude_squared() + radius * radius;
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
                return (
                    true,
                    if near_distance < far_distance {
                        near_distance
                    } else {
                        far_distance
                    },
                );
            }
        }
        (false, 0.0)
    }
    pub fn intersect_box(
        origin: Vector,
        direction: Vector,
        transform: Transform,
        extents: BoxExtents,
        hit: &mut Vector,
    ) -> (bool, bool) {
        let r#box = IntersectionTestsOrientedBox::new(transform, extents);

        let offset = origin - r#box.center;
        let mut direction_dot_axis = [0.0f32; 3];
        let mut abs_direction_dot_axis = [0.0f32; 3];
        for axis in 0..3 {
            direction_dot_axis[axis] = Vector::dot(direction, r#box.axes[axis]);
            abs_direction_dot_axis[axis] = direction_dot_axis[axis].abs();
            let offset_dot_axis = Vector::dot(offset, r#box.axes[axis]);
            if offset_dot_axis.abs() > r#box.half_extents[axis]
                && offset_dot_axis * direction_dot_axis[axis] >= 0.0
            {
                return (false, false);
            }
        }

        let direction_cross_offset = Vector::cross(direction, offset);

        if Vector::dot(direction_cross_offset, r#box.axes[0]).abs()
            > r#box.half_extents[1] * abs_direction_dot_axis[2]
                + r#box.half_extents[2] * abs_direction_dot_axis[1]
        {
            return (false, false);
        }
        if Vector::dot(direction_cross_offset, r#box.axes[1]).abs()
            > r#box.half_extents[0] * abs_direction_dot_axis[2]
                + r#box.half_extents[2] * abs_direction_dot_axis[0]
        {
            return (false, false);
        }
        if Vector::dot(direction_cross_offset, r#box.axes[2]).abs()
            > r#box.half_extents[1] * abs_direction_dot_axis[0]
                + r#box.half_extents[0] * abs_direction_dot_axis[1]
        {
            return (false, false);
        }

        let mut point_count = 0;
        let mut points = [Vector::default(); 2];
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

        let to_first = points[0] - origin;
        let to_second = points[1] - origin;
        *hit = if to_first.magnitude_squared() < to_second.magnitude_squared() {
            points[0]
        } else {
            points[1]
        };
        (true, false)
    }
    pub fn boxes_collide(
        transform_a: Transform,
        extents_a: BoxExtents,
        transform_b: Transform,
        extents_b: BoxExtents,
    ) -> bool {
        let oriented_a = IntersectionTestsOrientedBox::new(transform_a, extents_a);
        let oriented_b = IntersectionTestsOrientedBox::new(transform_b, extents_b);
        IntersectionTests::oriented_boxes_overlap(oriented_a, oriented_b)
    }
    pub fn intersect_capsule(
        origin: Vector,
        direction: Vector,
        capsule: &Rc<PathfindManagerCapsule>,
        hit: &mut Vector,
    ) -> bool {
        let mut hit_parameters = [0.0f32; 2];
        let hit_count = IntersectionTests::find_capsule_intersections(
            origin,
            direction,
            capsule,
            &mut hit_parameters,
        );
        let mut front_hit_count = 0usize;
        let mut points = [Vector::default(); 2];
        for &parameter in &hit_parameters[..hit_count as usize] {
            if parameter >= 0.0 {
                points[front_hit_count] = parameter * direction + origin;
                front_hit_count += 1;
            }
        }
        *hit = points[0];
        front_hit_count > 0
    }
    pub fn in_capsule(point: Vector, capsule: &Rc<PathfindManagerCapsule>) -> bool {
        let start = capsule.axis.start.get();
        let delta = capsule.axis.delta.get();
        let mut offset = point - start;
        let mut along_axis = Vector::dot(offset, delta);
        if along_axis > 0.0 {
            let axis_length_squared = delta.magnitude_squared();
            if along_axis >= axis_length_squared {
                offset -= delta;
            } else {
                along_axis /= axis_length_squared;
                offset -= along_axis * delta;
            }
        }
        let radius = capsule.radius.get();
        offset.magnitude_squared() <= radius * radius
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
        origin: Vector,
        direction: Vector,
        half_extents: &[f32],
        entry: &mut f32,
        exit: &mut f32,
    ) -> bool {
        let original_entry = *entry;
        let original_exit = *exit;

        let not_entirely_clipped =
            IntersectionTests::clip_to_slab(direction.x, -origin.x - half_extents[0], entry, exit)
                && IntersectionTests::clip_to_slab(
                    -direction.x,
                    origin.x - half_extents[0],
                    entry,
                    exit,
                )
                && IntersectionTests::clip_to_slab(
                    direction.y,
                    -origin.y - half_extents[1],
                    entry,
                    exit,
                )
                && IntersectionTests::clip_to_slab(
                    -direction.y,
                    origin.y - half_extents[1],
                    entry,
                    exit,
                )
                && IntersectionTests::clip_to_slab(
                    direction.z,
                    -origin.z - half_extents[2],
                    entry,
                    exit,
                )
                && IntersectionTests::clip_to_slab(
                    -direction.z,
                    origin.z - half_extents[2],
                    entry,
                    exit,
                );

        not_entirely_clipped && (*entry != original_entry || *exit != original_exit)
    }
    pub fn find_ray_box_points(
        origin: Vector,
        direction: Vector,
        r#box: IntersectionTestsOrientedBox,
        point_count: &mut i32,
        points: &mut [Vector],
    ) {
        let offset = origin - r#box.center;
        let box_origin = Vector::new(
            Vector::dot(offset, r#box.axes[0]),
            Vector::dot(offset, r#box.axes[1]),
            Vector::dot(offset, r#box.axes[2]),
        );
        let box_direction = Vector::new(
            Vector::dot(direction, r#box.axes[0]),
            Vector::dot(direction, r#box.axes[1]),
            Vector::dot(direction, r#box.axes[2]),
        );

        let mut entry = 0.0f32;
        let mut exit = f32::MAX;
        let intersects = IntersectionTests::clip_line_to_box(
            box_origin,
            box_direction,
            &r#box.half_extents.element,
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
        let axes_a = &box_a.axes.element;
        let axes_b = &box_b.axes.element;
        let extents_a = &box_a.half_extents.element;
        let extents_b = &box_b.half_extents.element;

        let center_offset = box_b.center - box_a.center;

        let mut axis_dots = [0.0f32; 9];
        let mut abs_axis_dots = [0.0f32; 9];
        let mut axis_dot_offset = [0.0f32; 3];
        let mut radius_a;
        let mut radius_b;
        let mut center_distance;

        for axis_a in 0..3 {
            axis_dots[axis_a * 3] = Vector::dot(axes_a[axis_a], axes_b[0]);
            axis_dots[axis_a * 3 + 1] = Vector::dot(axes_a[axis_a], axes_b[1]);
            axis_dots[axis_a * 3 + 2] = Vector::dot(axes_a[axis_a], axes_b[2]);
            axis_dot_offset[axis_a] = Vector::dot(axes_a[axis_a], center_offset);
            abs_axis_dots[axis_a * 3] = axis_dots[axis_a * 3].abs();
            abs_axis_dots[axis_a * 3 + 1] = axis_dots[axis_a * 3 + 1].abs();
            abs_axis_dots[axis_a * 3 + 2] = axis_dots[axis_a * 3 + 2].abs();
            center_distance = axis_dot_offset[axis_a].abs();
            radius_b = extents_b[0] * abs_axis_dots[axis_a * 3]
                + extents_b[1] * abs_axis_dots[axis_a * 3 + 1]
                + extents_b[2] * abs_axis_dots[axis_a * 3 + 2];
            if center_distance > extents_a[axis_a] + radius_b {
                return false;
            }
        }

        for axis_b in 0..3 {
            center_distance = Vector::dot(axes_b[axis_b], center_offset).abs();
            radius_a = extents_a[0] * abs_axis_dots[axis_b]
                + extents_a[1] * abs_axis_dots[3 + axis_b]
                + extents_a[2] * abs_axis_dots[2 * 3 + axis_b];
            if center_distance > radius_a + extents_b[axis_b] {
                return false;
            }
        }

        center_distance =
            (axis_dot_offset[2] * axis_dots[3] - axis_dot_offset[1] * axis_dots[2 * 3]).abs();
        radius_a = extents_a[1] * abs_axis_dots[2 * 3] + extents_a[2] * abs_axis_dots[3];
        radius_b = extents_b[1] * abs_axis_dots[2] + extents_b[2] * abs_axis_dots[1];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance = (axis_dot_offset[2] * axis_dots[3 + 1]
            - axis_dot_offset[1] * axis_dots[2 * 3 + 1])
            .abs();
        radius_a = extents_a[1] * abs_axis_dots[2 * 3 + 1] + extents_a[2] * abs_axis_dots[3 + 1];
        radius_b = extents_b[0] * abs_axis_dots[2] + extents_b[2] * abs_axis_dots[0];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance = (axis_dot_offset[2] * axis_dots[3 + 2]
            - axis_dot_offset[1] * axis_dots[2 * 3 + 2])
            .abs();
        radius_a = extents_a[1] * abs_axis_dots[2 * 3 + 2] + extents_a[2] * abs_axis_dots[3 + 2];
        radius_b = extents_b[0] * abs_axis_dots[1] + extents_b[1] * abs_axis_dots[0];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[0] * axis_dots[2 * 3] - axis_dot_offset[2] * axis_dots[0]).abs();
        radius_a = extents_a[0] * abs_axis_dots[2 * 3] + extents_a[2] * abs_axis_dots[0];
        radius_b = extents_b[1] * abs_axis_dots[3 + 2] + extents_b[2] * abs_axis_dots[3 + 1];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[0] * axis_dots[2 * 3 + 1] - axis_dot_offset[2] * axis_dots[1]).abs();
        radius_a = extents_a[0] * abs_axis_dots[2 * 3 + 1] + extents_a[2] * abs_axis_dots[1];
        radius_b = extents_b[0] * abs_axis_dots[3 + 2] + extents_b[2] * abs_axis_dots[3];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[0] * axis_dots[2 * 3 + 2] - axis_dot_offset[2] * axis_dots[2]).abs();
        radius_a = extents_a[0] * abs_axis_dots[2 * 3 + 2] + extents_a[2] * abs_axis_dots[2];
        radius_b = extents_b[0] * abs_axis_dots[3 + 1] + extents_b[1] * abs_axis_dots[3];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[1] * axis_dots[0] - axis_dot_offset[0] * axis_dots[3]).abs();
        radius_a = extents_a[0] * abs_axis_dots[3] + extents_a[1] * abs_axis_dots[0];
        radius_b =
            extents_b[1] * abs_axis_dots[2 * 3 + 2] + extents_b[2] * abs_axis_dots[2 * 3 + 1];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[1] * axis_dots[1] - axis_dot_offset[0] * axis_dots[3 + 1]).abs();
        radius_a = extents_a[0] * abs_axis_dots[3 + 1] + extents_a[1] * abs_axis_dots[1];
        radius_b = extents_b[0] * abs_axis_dots[2 * 3 + 2] + extents_b[2] * abs_axis_dots[2 * 3];
        if center_distance > radius_a + radius_b {
            return false;
        }

        center_distance =
            (axis_dot_offset[1] * axis_dots[2] - axis_dot_offset[0] * axis_dots[3 + 2]).abs();
        radius_a = extents_a[0] * abs_axis_dots[3 + 2] + extents_a[1] * abs_axis_dots[2];
        radius_b = extents_b[0] * abs_axis_dots[2 * 3 + 1] + extents_b[1] * abs_axis_dots[2 * 3];
        center_distance
            .partial_cmp(&(radius_a + radius_b))
            .is_none_or(Ordering::is_le)
    }
    pub fn generate_orthonormal_basis(
        first_perpendicular: &mut Vector,
        second_perpendicular: &mut Vector,
        axis: &mut Vector,
        axis_is_unit_length: bool,
    ) {
        if !axis_is_unit_length {
            axis.normalize();
        }

        if axis.x.abs() >= axis.y.abs() {
            let inverse_length = FastMath::inverse_square_root(axis.x * axis.x + axis.z * axis.z);
            first_perpendicular.x = -axis.z * inverse_length;
            first_perpendicular.y = 0.0;
            first_perpendicular.z = axis.x * inverse_length;
        } else {
            let inverse_length = FastMath::inverse_square_root(axis.y * axis.y + axis.z * axis.z);
            first_perpendicular.x = 0.0;
            first_perpendicular.y = axis.z * inverse_length;
            first_perpendicular.z = -axis.y * inverse_length;
        }

        *second_perpendicular = Vector::cross(*axis, *first_perpendicular);
    }
    pub fn find_capsule_intersections(
        origin: Vector,
        direction: Vector,
        capsule: &Rc<PathfindManagerCapsule>,
        hit_parameters: &mut [f32],
    ) -> i32 {
        let mut first_perpendicular = Vector::default();
        let mut second_perpendicular = Vector::default();
        let mut axis = capsule.axis.delta.get();
        let axis_length_squared = axis.magnitude_squared();
        let axis_length = axis_length_squared * FastMath::inverse_square_root(axis_length_squared);
        axis.normalize();
        IntersectionTests::generate_orthonormal_basis(
            &mut first_perpendicular,
            &mut second_perpendicular,
            &mut axis,
            true,
        );
        let local_direction = Vector::new(
            Vector::dot(first_perpendicular, direction),
            Vector::dot(second_perpendicular, direction),
            Vector::dot(axis, direction),
        );
        let direction_length_squared = local_direction.magnitude_squared();
        let inverse_direction_length = 1.0
            / (direction_length_squared * FastMath::inverse_square_root(direction_length_squared));
        let offset = origin - capsule.axis.start.get();
        let local_origin = Vector::new(
            Vector::dot(first_perpendicular, offset),
            Vector::dot(second_perpendicular, offset),
            Vector::dot(axis, offset),
        );
        let radius_squared = capsule.radius.get() * capsule.radius.get();

        let mut root;
        let mut line_parameter;
        let mut height;

        if local_direction.z.abs() as f64 >= 0.999999999999 {
            height =
                radius_squared - local_origin.x * local_origin.x - local_origin.y * local_origin.y;
            if height >= 0.0 {
                root = height.sqrt();
                hit_parameters[0] = -(local_origin.z + root) * inverse_direction_length;
                hit_parameters[1] =
                    (axis_length - local_origin.z + root) * inverse_direction_length;
                return 2;
            }
            return 0;
        }

        let quadratic_a =
            local_direction.x * local_direction.x + local_direction.y * local_direction.y;
        let mut quadratic_b =
            local_origin.x * local_direction.x + local_origin.y * local_direction.y;
        let mut quadratic_c =
            local_origin.x * local_origin.x + local_origin.y * local_origin.y - radius_squared;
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

#[derive(Clone, Copy, Default)]
pub struct IntersectionTestsBoxAxes {
    pub element: [Vector; 3],
}

impl Index<usize> for IntersectionTestsBoxAxes {
    type Output = Vector;
    fn index(&self, index: usize) -> &Vector {
        &self.element[index]
    }
}

impl IndexMut<usize> for IntersectionTestsBoxAxes {
    fn index_mut(&mut self, index: usize) -> &mut Vector {
        &mut self.element[index]
    }
}

#[derive(Clone, Copy, Default)]
pub struct IntersectionTestsBoxHalfExtents {
    pub element: [f32; 3],
}

impl Index<usize> for IntersectionTestsBoxHalfExtents {
    type Output = f32;
    fn index(&self, index: usize) -> &f32 {
        &self.element[index]
    }
}

impl IndexMut<usize> for IntersectionTestsBoxHalfExtents {
    fn index_mut(&mut self, index: usize) -> &mut f32 {
        &mut self.element[index]
    }
}

#[derive(Clone, Copy, Default)]
pub struct IntersectionTestsOrientedBox {
    pub center: Vector,
    pub axes: IntersectionTestsBoxAxes,
    pub half_extents: IntersectionTestsBoxHalfExtents,
}

impl IntersectionTestsOrientedBox {
    pub fn new(transform: Transform, extents: BoxExtents) -> Self {
        let mut this = Self::default();
        this.axes[0] = transform.orientation.get_i();
        this.axes[1] = transform.orientation.get_j();
        this.axes[2] = transform.orientation.get_k();
        this.half_extents[0] = (extents.high_x - extents.low_x).abs() * 0.5;
        this.half_extents[1] = (extents.high_y - extents.low_y).abs() * 0.5;
        this.half_extents[2] = (extents.high_z - extents.low_z).abs() * 0.5;
        let low_corner = Vector::new(extents.low_x, extents.low_y, extents.low_z);
        this.center = transform.rotate_translate(
            low_corner
                + Vector::new(
                    this.half_extents[0],
                    this.half_extents[1],
                    this.half_extents[2],
                ),
        );
        this
    }
}
