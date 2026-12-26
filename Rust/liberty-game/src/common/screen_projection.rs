use glam::{Affine3, Vec2, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_platform::FloatConversion;
use std::rc::Rc;

pub struct ScreenProjection;

impl ScreenProjection {
    pub fn get_bounding_circle(
        camera: &Rc<dyn IRenderCamera>,
        center: Vec3,
        radius: f32,
        x: &mut f32,
        y: &mut f32,
        screen_radius: &mut f32,
    ) -> bool {
        let view = Affine3::from_mat3_translation(camera.orientation(), camera.position())
            .inverse()
            .transform_point3(center);
        if view.z > -camera.z_near() {
            return false;
        }

        let pane = camera.pane();
        let pane_center = Vec2::new(
            (pane.right - pane.left) as f32 * 0.5 + pane.left as f32,
            (pane.bottom - pane.top) as f32 * 0.5 + pane.top as f32,
        );
        let projected = view.truncate() * (-1.0 / view.z);
        let scale = Vec2::new(
            camera.horizontal_projection_constant(),
            camera.vertical_projection_constant(),
        ) * camera.z_near();

        let screen = scale * projected + pane_center;
        *x = screen.x;
        *y = screen.y;

        let distance = view.length();
        let radius = radius.min(distance);

        let offset = (screen - pane_center).abs();
        let projected_x = projected.x.abs();
        let angle = projected_x.atan();
        let spread = (radius / distance).asin();
        let edge = projected_x - (angle - spread).tan();

        *screen_radius = camera.horizontal_projection_constant() * edge * camera.z_near();
        ((pane.right - pane.left + 1) >> 1) as f32 + *screen_radius > offset.x
            && offset.y < ((pane.bottom - pane.top + 1) >> 1) as f32 + *screen_radius
    }
    pub fn get_bounding_rectangle(
        camera: &Rc<dyn IRenderCamera>,
        center: Vec3,
        radius: f32,
        bounds: &mut ViewPane,
    ) -> bool {
        let mut x = 0.0;
        let mut y = 0.0;
        let mut screen_radius = 0.0;
        if ScreenProjection::get_bounding_circle(
            camera,
            center,
            radius,
            &mut x,
            &mut y,
            &mut screen_radius,
        ) {
            bounds.left = FloatConversion::float_to_int(x - screen_radius);
            bounds.top = FloatConversion::float_to_int(y - screen_radius);
            bounds.right = FloatConversion::float_to_int(x + screen_radius);
            bounds.bottom = FloatConversion::float_to_int(y + screen_radius);
            return true;
        }
        false
    }
}
