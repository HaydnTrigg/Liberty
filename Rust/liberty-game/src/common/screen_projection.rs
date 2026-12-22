use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::rc::Rc;

pub struct ScreenProjection;

impl ScreenProjection {
    pub fn get_bounding_circle(
        camera: &Rc<dyn IRenderCamera>,
        center: Vector,
        radius: f32,
        x: &mut f32,
        y: &mut f32,
        screen_radius: &mut f32,
    ) -> bool {
        let mut radius = radius;
        let view = Transform::new(camera.orientation(), camera.position())
            .inverse_rotate_translate(center);
        if view.z > -camera.z_near() {
            return false;
        }

        let pane = camera.pane();
        let center_x = (pane.right - pane.left) as f32 * 0.5 + pane.left as f32;
        let center_y = (pane.bottom - pane.top) as f32 * 0.5 + pane.top as f32;
        let inverse_depth = (-1.0f64 / view.z as f64) as f32;
        let mut projected_x = view.x * inverse_depth;

        *x = camera.horizontal_projection_constant() * camera.z_near() * projected_x + center_x;
        *y = camera.vertical_projection_constant() * camera.z_near() * (view.y * inverse_depth)
            + center_y;

        let distance = (view.y * view.y + (view.x * view.x + view.z * view.z)).sqrt();
        if radius > distance {
            radius = distance;
        }

        let offset_x = (*x - center_x).abs();
        let offset_y = (*y - center_y).abs();
        projected_x = projected_x.abs();
        let angle = projected_x.atan();
        let spread = (radius / distance).asin();
        let edge = projected_x - (angle - spread).tan();

        *screen_radius = camera.horizontal_projection_constant() * edge * camera.z_near();
        ((pane.right - pane.left + 1) >> 1) as f32 + *screen_radius > offset_x
            && offset_y < ((pane.bottom - pane.top + 1) >> 1) as f32 + *screen_radius
    }
    pub fn get_bounding_rectangle(
        camera: &Rc<dyn IRenderCamera>,
        center: Vector,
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
