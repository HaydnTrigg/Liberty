use crate::common::PlaneSide;
use crate::common::UniverseZone;
use crate::common::ZoneShape;
use glam::{Affine3, Mat3, Quat, Vec3, Vec3Swizzles};
use std::any::Any;
use std::cell::Cell;
use std::cmp::Ordering;
use std::f32::consts::PI;
use std::rc::Rc;
use std::rc::Weak;

pub struct Geometry;

impl Geometry {
    pub const EPSILON: f32 = 0.0001;
    pub const EDGE_STEPS: i32 = 5;
    pub fn intersect(
        sphere: GeometrySphere,
        segment: &Rc<GeometrySegment>,
        point: &mut Vec3,
    ) -> bool {
        let direction = segment.end - segment.start;
        let relative = segment.start - sphere.center;
        let quadratic_term = direction.length_squared();
        let linear_term = relative.dot(direction);
        let discriminant = linear_term * linear_term
            - (relative.length_squared() - sphere.radius * sphere.radius) * quadratic_term;
        if discriminant > 0.0 {
            let root = discriminant.sqrt();
            let inverse = 1.0 / quadratic_term;
            let entry_fraction = (-linear_term - root) * inverse;
            let exit_fraction = (root - linear_term) * inverse;
            if entry_fraction > 1.0 || exit_fraction < 0.0 {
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
        if discriminant == 0.0 {
            let touch_fraction = -(linear_term / quadratic_term);
            if (0.0..=1.0).contains(&touch_fraction) {
                *point = segment.start + direction * touch_fraction;
                return true;
            }
        }
        false
    }
    pub fn intersect_ellipsoid(
        ellipsoid: &Rc<GeometryEllipsoid>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vec3,
    ) -> bool {
        let start = ellipsoid.transform.matrix3.transpose()
            * (segment.start - ellipsoid.transform.translation);
        let end = ellipsoid.transform.matrix3.transpose()
            * (segment.end - ellipsoid.transform.translation);
        let radii = ellipsoid.radii.get();
        let unit_segment = GeometrySegment::new(start / radii, end / radii);

        if !Geometry::intersect(
            GeometrySphere::new_sphere_center_sphere_radius(Vec3::ZERO, 1.0),
            &unit_segment,
            point,
        ) {
            return false;
        }
        *point = ellipsoid.transform.transform_point3(*point * radii);
        true
    }
    pub fn intersect_cylinder(
        cylinder: &Rc<GeometryCylinder>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vec3,
    ) -> bool {
        let start = cylinder.transform.matrix3.transpose()
            * (segment.start - cylinder.transform.translation);
        let end =
            cylinder.transform.matrix3.transpose() * (segment.end - cylinder.transform.translation);
        let half = cylinder.height * 0.5;
        let mut nearest = 2.0;

        Self::intersect_cylinder_side(start, end, cylinder.radius, half, &mut nearest);

        let direction = cylinder.transform.matrix3.transpose() * (segment.end - segment.start);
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

        if (0.0..=1.0).contains(&nearest) {
            *point = segment.start.lerp(segment.end, nearest);
            return true;
        }
        false
    }
    pub fn intersect_ring(
        ring: &Rc<GeometryRing>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vec3,
    ) -> bool {
        let start =
            ring.transform.matrix3.transpose() * (segment.start - ring.transform.translation);
        let end = ring.transform.matrix3.transpose() * (segment.end - ring.transform.translation);
        let half = ring.height * 0.5;
        let mut nearest = 2.0;

        Self::intersect_cylinder_side(start, end, ring.outer, half, &mut nearest);
        Self::intersect_cylinder_side(start, end, ring.inner, half, &mut nearest);

        let direction = ring.transform.matrix3.transpose() * (segment.end - segment.start);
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

        if (0.0..=1.0).contains(&nearest) {
            *point = segment.start.lerp(segment.end, nearest);
            return true;
        }
        false
    }
    pub fn intersect_box(
        r#box: &Rc<GeometryBox>,
        segment: &Rc<GeometrySegment>,
        point: &mut Vec3,
    ) -> bool {
        let start =
            (r#box.transform.matrix3).transpose() * (segment.start - r#box.transform.translation);
        let end =
            (r#box.transform.matrix3).transpose() * (segment.end - r#box.transform.translation);
        let half = r#box.size * 0.5;
        if start.abs().cmplt(half).all() {
            *point = segment.start;
            return true;
        }

        let direction = (r#box.transform.matrix3).transpose() * (segment.end - segment.start);
        let mut nearest = 2.0;
        for axis in 0..3 {
            Self::intersect_box_face(start, end, direction, half, axis, &mut nearest);
        }

        if nearest <= 1.0 {
            *point = segment.start.lerp(segment.end, nearest);
            return true;
        }
        false
    }
    pub fn intersect_cylinder_side(
        start: Vec3,
        end: Vec3,
        radius: f32,
        half: f32,
        nearest: &mut f32,
    ) {
        let delta = end.xz() - start.xz();
        let quadratic_term = delta.length_squared();
        let linear_term = start.xz().dot(delta) * 2.0;
        let discriminant = linear_term * linear_term
            - (start.xz().length_squared() - radius * radius) * quadratic_term * 4.0;
        let delta_y = end.y - start.y;
        if discriminant > 0.0 {
            let root = discriminant.sqrt();
            let entry_fraction = (-linear_term - root) / (quadratic_term + quadratic_term);
            let exit_fraction = (root - linear_term) / (quadratic_term + quadratic_term);
            if entry_fraction >= 0.0
                && entry_fraction <= *nearest
                && (delta_y * entry_fraction + start.y).abs() <= half
            {
                *nearest = if exit_fraction >= 0.0
                    && exit_fraction <= entry_fraction
                    && (exit_fraction * delta_y + start.y).abs() <= half
                {
                    exit_fraction
                } else {
                    entry_fraction
                };
            } else if exit_fraction >= 0.0
                && exit_fraction <= *nearest
                && (delta_y * exit_fraction + start.y).abs() <= half
            {
                *nearest = exit_fraction;
            }
        } else if discriminant == 0.0 {
            let touch_fraction = -linear_term / (quadratic_term + quadratic_term);
            if touch_fraction >= 0.0
                && touch_fraction <= *nearest
                && (delta_y * touch_fraction + start.y).abs() <= half
            {
                *nearest = touch_fraction;
            }
        }
    }
    pub fn intersect_cap(
        start: Vec3,
        end: Vec3,
        direction: Vec3,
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
            let axis_distance_squared = start.lerp(end, cap_fraction).xz().length_squared();
            if axis_distance_squared < outer_squared && axis_distance_squared > inner_squared {
                *nearest = cap_fraction;
            }
        }
    }
    pub fn intersect_box_face(
        start: Vec3,
        end: Vec3,
        direction: Vec3,
        half: Vec3,
        axis: i32,
        nearest: &mut f32,
    ) {
        let axis = axis as usize;
        let to_face;
        if direction[axis] > 0.0 {
            to_face = -half[axis] - start[axis];
            if to_face.partial_cmp(&0.0).is_none_or(Ordering::is_le) {
                return;
            }
        } else if direction[axis] < 0.0 {
            to_face = half[axis] - start[axis];
            if to_face.partial_cmp(&0.0).is_none_or(Ordering::is_ge) {
                return;
            }
        } else {
            return;
        }

        let face_fraction = to_face / direction[axis];
        if face_fraction < *nearest {
            let hit = start.lerp(end, face_fraction);
            let first_other_axis = (axis + 1) % 3;
            let second_other_axis = (axis + 2) % 3;
            if hit[first_other_axis].abs() < half[first_other_axis]
                && hit[second_other_axis].abs() < half[second_other_axis]
            {
                *nearest = face_fraction;
            }
        }
    }
    pub fn diagonal(x: f32, y: f32, z: f32) -> f32 {
        Vec3::new(x, y, z).length()
    }
    pub fn cylinder_bounding_radius(radius: f64, height: f64) -> f32 {
        (radius * radius + height * height * 0.25).sqrt() as f32
    }
    pub fn try_normalize(vector: &mut Vec3) -> bool {
        let length = vector.length();
        if length < Self::EPSILON {
            return false;
        }
        *vector /= length;
        true
    }
    pub fn rotate(vector: Vec3, axis: Vec3, angle: f32) -> Vec3 {
        Quat::from_axis_angle(axis.normalize(), angle) * vector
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
        let back = -frustum.transform.matrix3.z_axis;
        let plane: Rc<dyn GeometryPlane> = GeometryPlaneBase::new_rc();

        if cuts_left != cuts_right {
            let half = (frustum.horizontal_fov * 0.5).tan() * frustum.far_distance;
            let mut edge = frustum.transform.translation + back * depth;

            let angle = if cuts_left {
                edge += frustum.transform.matrix3.x_axis * -half;
                (frustum.horizontal_fov + PI) * -0.5
            } else {
                edge += frustum.transform.matrix3.x_axis * half;
                (frustum.horizontal_fov + PI) * 0.5
            };
            for step in 1..Self::EDGE_STEPS {
                let turn = step as f32 * angle / Self::EDGE_STEPS as f32;
                plane.set(edge, Mat3::from_rotation_y(-turn) * Vec3::NEG_Z);
                if ellipsoid.classify(&plane) == PlaneSide::Front {
                    return true;
                }
            }
        }

        if cuts_top != cuts_bottom {
            let half = (frustum.vertical_fov * 0.5).tan() * frustum.far_distance;
            let mut edge = frustum.transform.translation + back * depth;

            let angle = if cuts_top {
                edge += frustum.transform.matrix3.y_axis * half;
                (frustum.vertical_fov + PI) * 0.5
            } else {
                edge += frustum.transform.matrix3.y_axis * -half;
                (frustum.vertical_fov + PI) * -0.5
            };
            for step in 1..Self::EDGE_STEPS {
                let turn = step as f32 * angle / Self::EDGE_STEPS as f32;
                plane.set(edge, Mat3::from_rotation_x(turn) * Vec3::NEG_Z);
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
                let extent = Vec3::new(size.x, size.y * 0.5, size.x);
                GeometryOrientedBox::new(zone.get_transform(), extent)
                    .get_distance_squared(sphere.center)
                    .partial_cmp(&(sphere.radius * sphere.radius))
                    .is_none_or(Ordering::is_ge)
            }
            _ => {
                let reach = zone.get_radius() + sphere.radius;
                (sphere.center - zone.get_position())
                    .length_squared()
                    .partial_cmp(&(reach * reach))
                    .is_none_or(Ordering::is_ge)
            }
        }
    }
}

#[derive(Clone, Copy, Default)]
pub struct GeometrySphere {
    pub center: Vec3,
    pub radius: f32,
}

impl GeometrySphere {
    pub fn new() -> Self {
        Self {
            center: Default::default(),
            radius: Default::default(),
        }
    }
    pub fn new_sphere_center_sphere_radius(sphere_center: Vec3, sphere_radius: f32) -> Self {
        Self {
            center: sphere_center,
            radius: sphere_radius,
        }
    }
}

#[derive(Default)]
pub struct GeometryPlaneBase {
    pub this: Weak<Self>,
    pub normal: Cell<Vec3>,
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
    fn classify(&self, point: Vec3, sphere_radius: f32) -> PlaneSide {
        let distance = self.distance(point);
        if distance > sphere_radius {
            return PlaneSide::Front;
        }
        if distance < -sphere_radius {
            return PlaneSide::Behind;
        }
        PlaneSide::Touching
    }
    fn set(&self, point: Vec3, normal: Vec3) {
        let base = self.geometry_plane_base();
        let normal = normal.normalize();
        base.normal.set(normal);
        base.offset.set(point.dot(normal));
    }
    fn distance(&self, point: Vec3) -> f32 {
        let base = self.geometry_plane_base();
        point.dot(base.normal.get()) - base.offset.get()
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
    pub transform: Affine3,
    pub horizontal_fov: f32,
    pub vertical_fov: f32,
    pub far_distance: f32,
}

impl GeometryFrustum {
    pub fn new(
        eye: Affine3,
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
                normal = -transform.matrix3.z_axis;
            }
            1 => {
                point = transform.translation - transform.matrix3.z_axis * self.far_distance;
                normal = transform.matrix3.z_axis;
            }
            2 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.matrix3.z_axis,
                    transform.matrix3.y_axis,
                    self.horizontal_fov * 0.5 - PI / 2.0,
                );
            }
            3 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.matrix3.z_axis,
                    transform.matrix3.y_axis,
                    PI / 2.0 - self.horizontal_fov * 0.5,
                );
            }
            4 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.matrix3.z_axis,
                    transform.matrix3.x_axis,
                    self.vertical_fov * 0.5 - PI / 2.0,
                );
            }
            5 => {
                point = transform.translation;
                normal = Geometry::rotate(
                    -transform.matrix3.z_axis,
                    transform.matrix3.x_axis,
                    PI / 2.0 - self.vertical_fov * 0.5,
                );
            }
            _ => {
                point = Vec3::ZERO;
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
    pub start: Vec3,
    pub end: Vec3,
}

impl GeometrySegment {
    pub fn new(segment_start: Vec3, segment_end: Vec3) -> Rc<Self> {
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
    pub transform: Affine3,
    pub radii: Cell<Vec3>,
}

impl GeometryEllipsoid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Affine3::IDENTITY,
            radii: Cell::new(Vec3::default()),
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
    pub transform: Affine3,
    pub size: Vec3,
}

impl GeometryBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Affine3::IDENTITY,
            size: Vec3::default(),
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
    pub transform: Affine3,
    pub radius: f32,
    pub height: f32,
}

impl GeometryCylinder {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Affine3::IDENTITY,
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
    pub transform: Affine3,
    pub outer: f32,
    pub inner: f32,
    pub height: f32,
}

impl GeometryRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Affine3::IDENTITY,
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
    pub transform: Affine3,
    pub extent: Vec3,
}

impl GeometryOrientedBox {
    pub fn new(box_transform: Affine3, box_extent: Vec3) -> Rc<Self> {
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
    pub fn closest_point(&self, point: Vec3, closest: &mut Vec3) -> bool {
        let extent = self.extent;
        let beyond = point.abs() - extent;
        let beyond_mask = beyond.cmpge(Vec3::ZERO);
        let outside = beyond_mask.any();
        let clamped = extent.copysign(point);
        *closest = Vec3::select(beyond_mask, clamped, point);

        if !outside {
            let axis = if beyond.x >= beyond.y {
                if beyond.x >= beyond.z { 0 } else { 2 }
            } else if beyond.y >= beyond.z {
                1
            } else {
                2
            };
            closest[axis] = clamped[axis];
        }
        outside
    }
    pub fn get_closest_point(&self, point: Vec3) -> Vec3 {
        let local = self.transform.matrix3.transpose() * (point - self.transform.translation);
        let mut closest = Vec3::default();
        self.closest_point(local, &mut closest);
        self.transform.transform_point3(closest)
    }
    pub fn get_distance_squared(&self, point: Vec3) -> f32 {
        let local = self.transform.matrix3.transpose() * (point - self.transform.translation);
        let mut closest = Vec3::default();
        let outside = self.closest_point(local, &mut closest);
        let distance = (local - closest).length_squared();
        if outside { distance } else { -distance }
    }
}

#[derive(Default)]
pub struct GeometryScaledEllipsoid {
    pub this: Weak<Self>,
    pub transform: Affine3,
    pub radii: Cell<Vec3>,
    pub scaled: Cell<Mat3>,
}

impl GeometryScaledEllipsoid {
    pub fn new(ellipsoid_transform: Affine3, ellipsoid_radii: Vec3) -> Rc<Self> {
        let ellipsoid = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: ellipsoid_transform,
            radii: Cell::new(Vec3::default()),
            scaled: Cell::new(Mat3::default()),
        });
        ellipsoid.set_radii(ellipsoid_radii);
        ellipsoid
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_radii(&self, ellipsoid_radii: Vec3) {
        self.radii.set(ellipsoid_radii);
        self.scaled
            .set(self.transform.matrix3 * Mat3::from_diagonal(ellipsoid_radii * ellipsoid_radii));
    }
    pub fn get_min_radius(&self) -> f32 {
        self.radii.get().min_element()
    }
    pub fn get_radius(&self, direction: Vec3) -> f32 {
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
    pub fn get_distance(&self, point: Vec3) -> f32 {
        let offset = point - self.transform.translation;
        let distance = offset.length();
        if distance < 0.0001 {
            return -self.get_min_radius();
        }
        distance - self.get_radius(self.transform.matrix3.transpose() * (offset / distance))
    }
    pub fn classify(&self, plane: &Rc<dyn GeometryPlane>) -> PlaneSide {
        let normal = plane.geometry_plane_base().normal.get();
        let reach = self.scaled.get().transpose() * normal;
        let distance =
            self.transform.translation.dot(normal) - plane.geometry_plane_base().offset.get();
        if distance * distance >= reach.dot(normal) {
            return if distance < 0.0 {
                PlaneSide::Behind
            } else {
                PlaneSide::Front
            };
        }
        PlaneSide::Touching
    }
}
