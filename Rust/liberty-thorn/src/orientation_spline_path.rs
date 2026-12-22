use liberty_engine::mathematics::{Quaternion, Vector};

use crate::{IMotionPath, SplinePath, SplinePathBase};

#[derive(Default)]
pub struct OrientationSplinePath {
    base: SplinePathBase,
}

impl OrientationSplinePath {
    pub fn new() -> OrientationSplinePath {
        OrientationSplinePath::default()
    }

    pub fn set_control_point_orientations(&self, orientations: &[Quaternion]) {
        let mut spline = self.base.spline();
        let Some(spline) = spline.as_mut() else {
            return;
        };
        if spline.last_point_index() != orientations.len() as u32 {
            return;
        }
        for (point_index, orientation) in orientations.iter().enumerate() {
            spline.set_point_orientation(point_index as u32, *orientation);
        }
    }
}

impl SplinePath for OrientationSplinePath {
    fn base(&self) -> &SplinePathBase {
        &self.base
    }

    fn set_control_points(&self, points: &[Vector]) {
        self.base.set_spline_points(points);
        if let Some(spline) = self.base.spline().as_mut() {
            spline.enable_orientations();
        }
    }

    fn set_from_string(&self, text: Option<&str>) {
        let Some(text) = text else {
            return;
        };
        let text: Vec<u16> = text.encode_utf16().collect();

        let closed = SplinePathBase::is_closed(&text);

        let mut points: Vec<Vector> = Vec::new();
        let mut orientations: Vec<Quaternion> = Vec::new();
        let mut read_orientations = true;
        let mut next: i32 = 0;
        loop {
            if let Some(point) = SplinePathBase::parse_vector(&text, &mut next) {
                points.push(point);
                if read_orientations {
                    let start = next;
                    if let Some(orientation) = SplinePathBase::parse_quaternion(&text, &mut next) {
                        orientations.push(orientation);
                    } else {
                        next = start;
                        read_orientations = false;
                    }
                }
            }
            if next < 0 {
                break;
            }
        }

        if points.len() > 1 {
            if !read_orientations {
                orientations.clear();
                for _ in 0..points.len() {
                    orientations.push(Quaternion::identity());
                }
            }

            self.set_control_points(&points);
            self.set_control_point_orientations(&orientations);
            if let Some(spline) = self.base.spline().as_mut() {
                spline.set_closed(closed);
            }
        }
    }
}

impl IMotionPath for OrientationSplinePath {
    fn get_position(&self, progress: f32, position: &mut Vector) -> bool {
        self.base.get_position_base(progress, position)
    }

    fn get_orientation(&self, progress: f32, orientation: &mut Quaternion) -> bool {
        let spline = self.base.spline();
        let Some(spline) = spline.as_ref() else {
            return false;
        };
        spline.get_orientation(progress, orientation);
        true
    }

    fn get_tangent(&self, progress: f32, tangent: &mut Vector) -> bool {
        self.base.get_tangent_base(progress, tangent)
    }
}
