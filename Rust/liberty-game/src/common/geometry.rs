use crate::common::PlaneSide;
use crate::common::UniverseZone;
use crate::common::ZoneShape;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct Geometry;

impl Geometry {
    pub const EPSILON: f32 = 0.0001;
    pub const EDGE_STEPS: i32 = 5;
    pub fn intersect(
        sphere: GeometrySphere,
        segment: &Rc<GeometrySegment>,
        point: &mut Vector,
    ) -> bool {
        let direction = segment.end - segment.start;
        let relative = segment.start - sphere.center;
        let quadratic_term = direction.magnitude_squared();
        let linear_term = Vector::dot(relative, direction);
        let discriminant = linear_term * linear_term
            - (relative.magnitude_squared() - sphere.radius * sphere.radius) * quadratic_term;
        if discriminant as f64 > 0.0 {
            let root = discriminant.sqrt();
            let inverse = (1.0 / quadratic_term as f64) as f32;
            let entry_fraction = (-linear_term - root) * inverse;
            let exit_fraction = (root - linear_term) * inverse;
            if entry_fraction as f64 > 1.0 || (exit_fraction as f64) < 0.0 {
                return false;
            }
            *point = segment.start
                + direction
                    * if entry_fraction >= 0.0 {
                        entry_fraction
                    } else {
                        exit_fraction
                    };
            return true;
        }
        if discriminant as f64 == 0.0 {
            let touch_fraction = -(linear_term / quadratic_term);
            if touch_fraction as f64 >= 0.0 && touch_fraction as f64 <= 1.0 {
                *point = segment.start + direction * touch_fraction;
                return true;
            }
        }
        false
    }
    pub fn intersect_ellipsoid(
        ellipsoid: &Rc<GeometryEllipsoid>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vector,
    ) -> bool {
        let start = Matrix3::transpose_multiply(
            ellipsoid.transform.orientation,
            segment.start - ellipsoid.transform.translation,
        );
        let end = Matrix3::transpose_multiply(
            ellipsoid.transform.orientation,
            segment.end - ellipsoid.transform.translation,
        );
        let radii = ellipsoid.radii.get();
        let unit_segment = GeometrySegment::new(
            Vector::new(
                start.x * (1.0 / radii.x),
                start.y * (1.0 / radii.y),
                start.z * (1.0 / radii.z),
            ),
            Vector::new(
                end.x * (1.0 / radii.x),
                end.y * (1.0 / radii.y),
                end.z * (1.0 / radii.z),
            ),
        );

        if !Geometry::intersect(
            GeometrySphere::new_sphere_center_sphere_radius(Vector::new(0.0, 0.0, 0.0), 1.0),
            &unit_segment,
            point,
        ) {
            return false;
        }
        *point = Vector::new(point.x * radii.x, point.y * radii.y, point.z * radii.z);
        *point = ellipsoid.transform.orientation * *point;
        *point = ellipsoid.transform.translation + *point;
        true
    }
    pub fn intersect_cylinder(
        cylinder: &Rc<GeometryCylinder>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vector,
    ) -> bool {
        let start = Matrix3::transpose_multiply(
            cylinder.transform.orientation,
            segment.start - cylinder.transform.translation,
        );
        let end = Matrix3::transpose_multiply(
            cylinder.transform.orientation,
            segment.end - cylinder.transform.translation,
        );
        let half = (cylinder.height as f64 * 0.5) as f32;
        let mut nearest = 2.0;

        Self::intersect_cylinder_side(start, end, cylinder.radius, half, &mut nearest);

        let direction = Matrix3::transpose_multiply(
            cylinder.transform.orientation,
            segment.end - segment.start,
        );
        let radius_squared = cylinder.radius * cylinder.radius;
        Self::intersect_cap(
            start,
            end,
            direction,
            -half,
            radius_squared,
            -1.0,
            &mut nearest,
        );
        Self::intersect_cap(
            start,
            end,
            direction,
            half,
            radius_squared,
            -1.0,
            &mut nearest,
        );

        if nearest >= 0.0 && nearest as f64 <= 1.0 {
            *point = segment.start + nearest * (segment.end - segment.start);
            return true;
        }
        false
    }
    pub fn intersect_ring(
        ring: &Rc<GeometryRing>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vector,
    ) -> bool {
        let start = Matrix3::transpose_multiply(
            ring.transform.orientation,
            segment.start - ring.transform.translation,
        );
        let end = Matrix3::transpose_multiply(
            ring.transform.orientation,
            segment.end - ring.transform.translation,
        );
        let half = (ring.height as f64 * 0.5) as f32;
        let mut nearest = 2.0;

        Self::intersect_cylinder_side(start, end, ring.outer, half, &mut nearest);
        Self::intersect_cylinder_side(start, end, ring.inner, half, &mut nearest);

        let direction =
            Matrix3::transpose_multiply(ring.transform.orientation, segment.end - segment.start);
        let outer_squared = ring.outer * ring.outer;
        let inner_squared = ring.inner * ring.inner;
        Self::intersect_cap(
            start,
            end,
            direction,
            -half,
            outer_squared,
            inner_squared,
            &mut nearest,
        );
        Self::intersect_cap(
            start,
            end,
            direction,
            half,
            outer_squared,
            inner_squared,
            &mut nearest,
        );

        if nearest >= 0.0 && nearest as f64 <= 1.0 {
            *point = segment.start + (segment.end - segment.start) * nearest;
            return true;
        }
        false
    }
    pub fn intersect_box(
        r#box: &Rc<GeometryBox>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vector,
    ) -> bool {
        let start = Matrix3::transpose_multiply(
            r#box.transform.orientation,
            segment.start - r#box.transform.translation,
        );
        let end = Matrix3::transpose_multiply(
            r#box.transform.orientation,
            segment.end - r#box.transform.translation,
        );
        let half = [
            (r#box.size.x as f64 * 0.5) as f32,
            (r#box.size.y as f64 * 0.5) as f32,
            (r#box.size.z as f64 * 0.5) as f32,
        ];
        if (start.x as f64).abs() < half[0] as f64
            && (start.y as f64).abs() < half[1] as f64
            && (start.z as f64).abs() < half[2] as f64
        {
            *point = segment.start;
            return true;
        }

        let direction =
            Matrix3::transpose_multiply(r#box.transform.orientation, segment.end - segment.start);
        let mut nearest = 2.0;
        for axis in 0..3 {
            Self::intersect_box_face(start, end, direction, &half, axis, &mut nearest);
        }

        if nearest as f64 <= 1.0 {
            *point = segment.start + (segment.end - segment.start) * nearest;
            return true;
        }
        false
    }
    pub fn intersect_cylinder_side(
        start: Vector,
        end: Vector,
        radius: f32,
        half: f32,
        nearest: &mut f32,
    ) {
        let delta_x = end.x - start.x;
        let delta_z = end.z - start.z;
        let quadratic_term = delta_z * delta_z + delta_x * delta_x;
        let linear_term = (start.z * delta_z + start.x * delta_x) * 2.0;
        let discriminant = linear_term * linear_term
            - (start.z * start.z + start.x * start.x - radius * radius) * quadratic_term * 4.0;
        let delta_y = end.y - start.y;
        if discriminant > 0.0 {
            let root = discriminant.sqrt();
            let entry_fraction = (-linear_term - root) / (quadratic_term + quadratic_term);
            let exit_fraction = (root - linear_term) / (quadratic_term + quadratic_term);
            if entry_fraction as f64 >= 0.0
                && entry_fraction <= *nearest
                && ((delta_y * entry_fraction + start.y) as f64).abs() <= half as f64
            {
                *nearest = if exit_fraction as f64 >= 0.0
                    && exit_fraction <= entry_fraction
                    && ((exit_fraction * delta_y + start.y) as f64).abs() <= half as f64
                {
                    exit_fraction
                } else {
                    entry_fraction
                };
            } else if exit_fraction as f64 >= 0.0
                && exit_fraction <= *nearest
                && ((delta_y * exit_fraction + start.y) as f64).abs() <= half as f64
            {
                *nearest = exit_fraction;
            }
        } else if discriminant == 0.0 {
            let touch_fraction = -linear_term / (quadratic_term + quadratic_term);
            if touch_fraction as f64 >= 0.0
                && touch_fraction <= *nearest
                && ((delta_y * touch_fraction + start.y) as f64).abs() <= half as f64
            {
                *nearest = touch_fraction;
            }
        }
    }
    pub fn intersect_cap(
        start: Vector,
        end: Vector,
        direction: Vector,
        cap_y: f32,
        outer_squared: f32,
        inner_squared: f32,
        nearest: &mut f32,
    ) {
        let height_to_cap = cap_y - start.y;
        if !((direction.y > 0.0 && height_to_cap > 0.0)
            || (direction.y < 0.0 && height_to_cap < 0.0))
        {
            return;
        }
        let cap_fraction = height_to_cap / direction.y;
        if cap_fraction > 0.0 && cap_fraction < *nearest {
            let cap_point = start + cap_fraction * (end - start);
            let axis_distance_squared = cap_point.x * cap_point.x + cap_point.z * cap_point.z;
            if axis_distance_squared < outer_squared && axis_distance_squared > inner_squared {
                *nearest = cap_fraction;
            }
        }
    }
    pub fn intersect_box_face(
        start: Vector,
        end: Vector,
        direction: Vector,
        half: &[f32],
        axis: i32,
        nearest: &mut f32,
    ) {
        let mut start_coordinates = [0.0f32; 3];
        start.copy_to(&mut start_coordinates);
        let mut direction_coordinates = [0.0f32; 3];
        direction.copy_to(&mut direction_coordinates);
        let axis = axis as usize;
        let to_face;
        if direction_coordinates[axis] > 0.0 {
            to_face = -half[axis] - start_coordinates[axis];
            if to_face.partial_cmp(&0.0).is_none_or(Ordering::is_le) {
                return;
            }
        } else if direction_coordinates[axis] < 0.0 {
            to_face = half[axis] - start_coordinates[axis];
            if to_face.partial_cmp(&0.0).is_none_or(Ordering::is_ge) {
                return;
            }
        } else {
            return;
        }

        let face_fraction = to_face / direction_coordinates[axis];
        if face_fraction < *nearest {
            let hit = start + (end - start) * face_fraction;
            let mut hit_coordinates = [0.0f32; 3];
            hit.copy_to(&mut hit_coordinates);
            let first_other_axis = (axis + 1) % 3;
            let second_other_axis = (axis + 2) % 3;
            if (hit_coordinates[first_other_axis] as f64).abs() < half[first_other_axis] as f64
                && (hit_coordinates[second_other_axis] as f64).abs()
                    < half[second_other_axis] as f64
            {
                *nearest = face_fraction;
            }
        }
    }
    pub fn diagonal(x: f32, y: f32, z: f32) -> f32 {
        (x * x + y * y + z * z).sqrt()
    }
    pub fn cylinder_bounding_radius(radius: f64, height: f64) -> f32 {
        (radius * radius + height * height * 0.25).sqrt() as f32
    }
    pub fn try_normalize(vector: &mut Vector) -> bool {
        let length = vector.magnitude();
        if length < Self::EPSILON {
            return false;
        }
        *vector *= (1.0 / length as f64) as f32;
        true
    }
    pub fn rotate(vector: Vector, axis: Vector, angle: f32) -> Vector {
        let turn = Quaternion::from_axis_angle(axis, angle);
        let turn_vector = Vector::new(turn.x, turn.y, turn.z);
        (turn.w * turn.w * 2.0 - 1.0) * vector
            + (Vector::dot(turn_vector, vector) * 2.0) * turn_vector
            - (turn.w * 2.0) * Vector::cross(vector, turn_vector)
    }
    pub fn frustum_cull_sphere(frustum: &Rc<GeometryFrustum>, sphere: GeometrySphere) -> bool {
        for side in 0..6 {
            if frustum
                .get_plane(side)
                .classify(sphere.center, sphere.radius)
                == PlaneSide::Behind
            {
                return true;
            }
        }
        false
    }
    pub fn frustum_cull_ellipsoid(
        frustum: &Rc<GeometryFrustum>,
        ellipsoid: &Rc<GeometryScaledEllipsoid>,
    ) -> bool {
        let mut sides = [PlaneSide::default(); 6];
        for (side, slot) in sides.iter_mut().enumerate() {
            *slot = ellipsoid.classify(&frustum.get_plane(side as i32));
            if *slot == PlaneSide::Behind {
                return true;
            }
        }
        if sides[1] != PlaneSide::Touching {
            return false;
        }

        let cuts_left = sides[2] == PlaneSide::Touching;
        let cuts_right = sides[3] == PlaneSide::Touching;
        let cuts_top = sides[4] == PlaneSide::Touching;
        let cuts_bottom = sides[5] == PlaneSide::Touching;
        let depth = frustum.far_distance;
        let back = -frustum.transform.orientation.get_k();
        let plane: Rc<dyn GeometryPlane> = GeometryPlaneBase::new_rc();

        if cuts_left != cuts_right {
            let half =
                ((frustum.horizontal_fov as f64 * 0.5).tan() * frustum.far_distance as f64) as f32;
            let mut edge = frustum.transform.translation + back * depth;

            let angle = if cuts_left {
                edge += frustum.transform.orientation.get_i() * -half;
                ((frustum.horizontal_fov + MathConstants::PI) as f64 * -0.5) as f32
            } else {
                edge += frustum.transform.orientation.get_i() * half;
                ((frustum.horizontal_fov + MathConstants::PI) as f64 * 0.5) as f32
            };
            for step in 1..Self::EDGE_STEPS {
                let turn = step as f32 * angle / Self::EDGE_STEPS as f32;
                plane.set(edge, Vector::new(turn.sin(), 0.0, -turn.cos()));
                if ellipsoid.classify(&plane) == PlaneSide::Front {
                    return true;
                }
            }
        }

        if cuts_top != cuts_bottom {
            let half =
                ((frustum.vertical_fov as f64 * 0.5).tan() * frustum.far_distance as f64) as f32;
            let mut edge = frustum.transform.translation + back * depth;

            let angle = if cuts_top {
                edge += frustum.transform.orientation.get_j() * half;
                ((frustum.vertical_fov + MathConstants::PI) as f64 * 0.5) as f32
            } else {
                edge += frustum.transform.orientation.get_j() * -half;
                ((frustum.vertical_fov + MathConstants::PI) as f64 * -0.5) as f32
            };
            for step in 1..Self::EDGE_STEPS {
                let turn = step as f32 * angle / Self::EDGE_STEPS as f32;
                plane.set(edge, Vector::new(0.0, turn.sin(), -turn.cos()));
                if ellipsoid.classify(&plane) == PlaneSide::Front {
                    return true;
                }
            }
        }
        false
    }
    pub fn frustum_cull(
        frustum: &Rc<GeometryFrustum>,
        zone: Option<&Rc<dyn UniverseZone>>,
    ) -> bool {
        let Some(zone) = zone else {
            return false;
        };
        if zone.get_shape() == ZoneShape::Ellipsoid {
            return Geometry::frustum_cull_ellipsoid(
                frustum,
                &GeometryScaledEllipsoid::new(zone.get_transform(), zone.get_size()),
            );
        }
        Geometry::frustum_cull_sphere(
            frustum,
            GeometrySphere::new_sphere_center_sphere_radius(zone.get_position(), zone.get_radius()),
        )
    }
    pub fn sphere_cull(sphere: GeometrySphere, zone: Option<&Rc<dyn UniverseZone>>) -> bool {
        let Some(zone) = zone else {
            return false;
        };

        match zone.get_shape() {
            ZoneShape::Ellipsoid => {
                GeometryScaledEllipsoid::new(zone.get_transform(), zone.get_size())
                    .get_distance(sphere.center)
                    .partial_cmp(&sphere.radius)
                    .is_none_or(Ordering::is_ge)
            }
            ZoneShape::Box => GeometryOrientedBox::new(zone.get_transform(), zone.get_size() * 0.5)
                .get_distance_squared(sphere.center)
                .partial_cmp(&(sphere.radius * sphere.radius))
                .is_none_or(Ordering::is_ge),
            ZoneShape::Cylinder => {
                let size = zone.get_size();
                let extent = Vector::new(size.x, (size.y as f64 * 0.5) as f32, size.x);
                GeometryOrientedBox::new(zone.get_transform(), extent)
                    .get_distance_squared(sphere.center)
                    .partial_cmp(&(sphere.radius * sphere.radius))
                    .is_none_or(Ordering::is_ge)
            }
            _ => {
                let center = zone.get_position();
                let offset_x = sphere.center.x - center.x;
                let offset_y = sphere.center.y - center.y;
                let offset_z = sphere.center.z - center.z;
                let reach = zone.get_radius() + sphere.radius;
                (offset_x * offset_x + offset_z * offset_z + offset_y * offset_y)
                    .partial_cmp(&(reach * reach))
                    .is_none_or(Ordering::is_ge)
            }
        }
    }
}

#[derive(Clone, Copy, Default)]
pub struct GeometrySphere {
    pub center: Vector,
    pub radius: f32,
}

impl GeometrySphere {
    pub fn new() -> Self {
        Self {
            center: Default::default(),
            radius: Default::default(),
        }
    }
    pub fn new_sphere_center_sphere_radius(sphere_center: Vector, sphere_radius: f32) -> Self {
        Self {
            center: sphere_center,
            radius: sphere_radius,
        }
    }
}

#[derive(Default)]
pub struct GeometryPlaneBase {
    pub this: Weak<Self>,
    pub normal: Cell<Vector>,
    pub offset: Cell<f32>,
}

impl GeometryPlaneBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            normal: Cell::new(Default::default()),
            offset: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait GeometryPlane: Any {
    fn geometry_plane_base(&self) -> &GeometryPlaneBase;
    fn geometry_plane_rc(&self) -> Rc<dyn GeometryPlane>;
    fn classify(&self, point: Vector, sphere_radius: f32) -> PlaneSide {
        let distance = self.distance(point);
        if distance > sphere_radius {
            return PlaneSide::Front;
        }
        if distance < -sphere_radius {
            return PlaneSide::Behind;
        }
        PlaneSide::Touching
    }
    fn set(&self, point: Vector, normal: Vector) {
        let base = self.geometry_plane_base();
        let mut normal = normal;
        normal.normalize();
        base.normal.set(normal);
        base.offset.set(Vector::dot(point, normal));
    }
    fn distance(&self, point: Vector) -> f32 {
        let base = self.geometry_plane_base();
        Vector::dot(point, base.normal.get()) - base.offset.get()
    }
}

impl GeometryPlane for GeometryPlaneBase {
    fn geometry_plane_base(&self) -> &GeometryPlaneBase {
        self
    }
    fn geometry_plane_rc(&self) -> Rc<dyn GeometryPlane> {
        self.rc()
    }
}

#[derive(Default)]
pub struct GeometryFrustum {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub horizontal_fov: f32,
    pub vertical_fov: f32,
    pub far_distance: f32,
}

impl GeometryFrustum {
    pub fn new(
        eye: Transform,
        horizontal_fov: f32,
        vertical_fov: f32,
        far_distance: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: eye,
            horizontal_fov,
            vertical_fov,
            far_distance,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_plane(&self, side: i32) -> Rc<dyn GeometryPlane> {
        let point;
        let normal;
        let transform = self.transform;
        match side {
            0 => {
                point = transform.translation;
                normal = -transform.orientation.get_k();
            }
            1 => {
                point = transform.translation - transform.orientation.get_k() * self.far_distance;
                normal = transform.orientation.get_k();
            }
            2 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.orientation.get_k(),
                    transform.orientation.get_j(),
                    self.horizontal_fov * 0.5 - MathConstants::PI / 2.0,
                );
            }
            3 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.orientation.get_k(),
                    transform.orientation.get_j(),
                    MathConstants::PI / 2.0 - self.horizontal_fov * 0.5,
                );
            }
            4 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.orientation.get_k(),
                    transform.orientation.get_i(),
                    self.vertical_fov * 0.5 - MathConstants::PI / 2.0,
                );
            }
            5 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.orientation.get_k(),
                    transform.orientation.get_i(),
                    MathConstants::PI / 2.0 - self.vertical_fov * 0.5,
                );
            }
            _ => {
                point = Vector::new(0.0, 0.0, 0.0);
                normal = point;
            }
        }

        let plane: Rc<dyn GeometryPlane> = GeometryPlaneBase::new_rc();
        plane.set(point, normal);
        plane
    }
}

#[derive(Default)]
pub struct GeometrySegment {
    pub this: Weak<Self>,
    pub start: Vector,
    pub end: Vector,
}

impl GeometrySegment {
    pub fn new(segment_start: Vector, segment_end: Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: segment_start,
            end: segment_end,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct GeometryEllipsoid {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub radii: Cell<Vector>,
}

impl GeometryEllipsoid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Transform::identity(),
            radii: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct GeometryBox {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub size: Vector,
}

impl GeometryBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Transform::identity(),
            size: Vector::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct GeometryCylinder {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub radius: f32,
    pub height: f32,
}

impl GeometryCylinder {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Transform::identity(),
            radius: 0.0,
            height: 0.0,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct GeometryRing {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub outer: f32,
    pub inner: f32,
    pub height: f32,
}

impl GeometryRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Transform::identity(),
            outer: 0.0,
            inner: 0.0,
            height: 0.0,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct GeometryOrientedBox {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub extent: Vector,
}

impl GeometryOrientedBox {
    pub fn new(box_transform: Transform, box_extent: Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: box_transform,
            extent: box_extent,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn closest_point(&self, point: Vector, closest: &mut Vector) -> bool {
        let extent = self.extent;
        let mut outside = false;

        let beyond_x = point.x.abs() - extent.x;
        if beyond_x >= 0.0 {
            closest.x = (extent.x as f64).copysign(point.x as f64) as f32;
            outside = true;
        } else {
            closest.x = point.x;
        }

        let beyond_y = point.y.abs() - extent.y;
        if beyond_y >= 0.0 {
            closest.y = (extent.y as f64).copysign(point.y as f64) as f32;
            outside = true;
        } else {
            closest.y = point.y;
        }

        let beyond_z = point.z.abs() - extent.z;
        if beyond_z >= 0.0 {
            closest.z = (extent.z as f64).copysign(point.z as f64) as f32;
            outside = true;
        } else {
            closest.z = point.z;
        }

        if !outside {
            if beyond_x >= beyond_y {
                if beyond_x >= beyond_z {
                    closest.x = (extent.x as f64).copysign(point.x as f64) as f32;
                } else {
                    closest.z = (extent.z as f64).copysign(point.z as f64) as f32;
                }
            } else if beyond_y >= beyond_z {
                closest.y = (extent.y as f64).copysign(point.y as f64) as f32;
            } else {
                closest.z = (extent.z as f64).copysign(point.z as f64) as f32;
            }
        }
        outside
    }
    pub fn get_closest_point(&self, point: Vector) -> Vector {
        let local = Matrix3::transpose_multiply(
            self.transform.orientation,
            point - self.transform.translation,
        );
        let mut closest = Vector::default();
        self.closest_point(local, &mut closest);
        self.transform * closest
    }
    pub fn get_distance_squared(&self, point: Vector) -> f32 {
        let local = Matrix3::transpose_multiply(
            self.transform.orientation,
            point - self.transform.translation,
        );
        let mut closest = Vector::default();
        let outside = self.closest_point(local, &mut closest);
        let distance = (local - closest).magnitude_squared();
        if outside { distance } else { -distance }
    }
}

#[derive(Default)]
pub struct GeometryScaledEllipsoid {
    pub this: Weak<Self>,
    pub transform: Transform,
    pub radii: Cell<Vector>,
    pub scaled: Cell<Matrix3>,
}

impl GeometryScaledEllipsoid {
    pub fn new(ellipsoid_transform: Transform, ellipsoid_radii: Vector) -> Rc<Self> {
        let ellipsoid = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: ellipsoid_transform,
            radii: Cell::new(Vector::default()),
            scaled: Cell::new(Matrix3::default()),
        });
        ellipsoid.set_radii(ellipsoid_radii);
        ellipsoid
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_radii(&self, ellipsoid_radii: Vector) {
        let mut scaled = self.transform.orientation;
        self.radii.set(ellipsoid_radii);
        let radii = ellipsoid_radii;
        let scales = [radii.x * radii.x, radii.y * radii.y, radii.z * radii.z];
        for column in 0..3 {
            for row in 0..3 {
                let value = scaled.get(row, column) * scales[column as usize];
                scaled.set(row, column, value);
            }
        }
        self.scaled.set(scaled);
    }
    pub fn get_min_radius(&self) -> f32 {
        let radii = self.radii.get();
        if radii.x < radii.y {
            return if radii.x < radii.z { radii.x } else { radii.z };
        }
        if radii.y < radii.z { radii.y } else { radii.z }
    }
    pub fn get_radius(&self, direction: Vector) -> f32 {
        let radii = self.radii.get();
        let radius_x_squared = (radii.x * radii.x) as f64;
        let radius_y_squared = (radii.y * radii.y) as f64;
        let radius_z_squared = (radii.z * radii.z) as f64;
        let term_x = (direction.x * direction.x) as f64 * radius_z_squared * radius_y_squared;
        let term_z = (direction.z * direction.z) as f64 * radius_y_squared * radius_x_squared;
        let term_y = (direction.y * direction.y) as f64 * radius_z_squared * radius_x_squared;
        let denominator = term_x + term_z + term_y;
        let numerator = denominator * (radius_x_squared * (radius_y_squared * radius_z_squared));
        if numerator > 0.0001 {
            return (numerator.sqrt() / denominator) as f32;
        }
        0.0
    }
    pub fn get_distance(&self, point: Vector) -> f32 {
        let mut offset = point - self.transform.translation;
        let distance = offset.magnitude();
        if (distance as f64) < 0.0001 {
            return -self.get_min_radius();
        }
        offset *= (1.0 / distance as f64) as f32;
        offset = Matrix3::transpose_multiply(self.transform.orientation, offset);
        distance - self.get_radius(offset)
    }
    pub fn classify(&self, plane: &Rc<dyn GeometryPlane>) -> PlaneSide {
        let normal = plane.geometry_plane_base().normal.get();
        let reach = self.scaled.get().transpose() * normal;
        let distance = Vector::dot(self.transform.translation, normal)
            - plane.geometry_plane_base().offset.get();
        if distance * distance >= Vector::dot(reach, normal) {
            return if distance < 0.0 {
                PlaneSide::Behind
            } else {
                PlaneSide::Front
            };
        }
        PlaneSide::Touching
    }
}
