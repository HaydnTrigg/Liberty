use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static WIRE_SPHERE_POINTS: RefCell<Vec<Vector>> = RefCell::new(vec![Vector::default(); WireSphere::MAX_POINTS as usize]);
}

pub struct WireSphere;

impl WireSphere {
    pub fn with_points<R>(f: impl FnOnce(&RefCell<Vec<Vector>>) -> R) -> R {
        WIRE_SPHERE_POINTS.with(f)
    }
    const MAX_POINTS: i32 = 1024;
    const MAX_SEGMENTS: i32 = 256;
    pub fn draw(
        camera: Option<&Rc<dyn IRenderCamera>>,
        transform: Transform,
        radius: f32,
        segments: i32,
        rings: i32,
    ) {
        WireSphere::with_points(|points| {
            WireSphere::compute_points(&mut points.borrow_mut(), radius, segments, rings)
        });
        OpenGl::world_transform(camera, transform);
        let points = WireSphere::with_points(|points| points.borrow().clone());
        WireSphere::draw_lines(&points, segments, rings);
    }
    pub fn compute_points(points: &mut [Vector], radius: f32, segments: i32, rings: i32) {
        let mut cosines = [0.0f32; WireSphere::MAX_SEGMENTS as usize];
        let mut sines = [0.0f32; WireSphere::MAX_SEGMENTS as usize];

        let ring_step = MathConstants::PI / (rings - 1) as f32;
        let segment_step = ((2.0 * f64::from(MathConstants::PI)) / f64::from(segments)) as f32;

        let mut angle = 0.0f32;
        for segment in 0..segments as usize {
            cosines[segment] = angle.cos();
            sines[segment] = angle.sin();
            angle += segment_step;
        }

        let mut point_index = 0usize;
        let mut latitude = 0.0f32;
        for _ in 0..rings {
            let y = latitude.cos() * radius;
            let ring_radius = latitude.sin() * radius;
            for segment in 0..segments as usize {
                points[point_index].x = ring_radius * cosines[segment];
                points[point_index].y = y;
                points[point_index].z = ring_radius * sines[segment];
                point_index += 1;
            }
            latitude += ring_step;
        }
    }
    pub fn draw_lines(points: &[Vector], segments: i32, rings: i32) {
        OpenGl::disable(GlCapability::Texture2D);

        let mut point_index = segments as usize;
        for _ in 1..rings - 1 {
            OpenGl::begin(PrimitiveMode::LineLoop);
            for _ in 0..segments {
                OpenGl::vertex3fv(points[point_index]);
                point_index += 1;
            }
            OpenGl::end();
        }

        for segment in 0..segments as usize {
            point_index = segment;
            OpenGl::begin(PrimitiveMode::LineStrip);
            for _ in 0..rings {
                OpenGl::vertex3fv(points[point_index]);
                point_index += segments as usize;
            }
            OpenGl::end();
        }
    }
}
