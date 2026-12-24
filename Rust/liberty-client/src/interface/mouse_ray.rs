use crate::common::EngineCamera;
use crate::common::Mouse;
use crate::interface::WindowManager;
use glam::Vec3;
use liberty_platform::FloatConversion;
use liberty_platform::interop::Point;
use std::rc::Rc;

pub struct MouseRay;

impl MouseRay {
    pub fn screen_to_world(camera: &Rc<dyn EngineCamera>, pixel_x: f32, pixel_y: f32) -> Vec3 {
        let view_point = camera.screen_to_view(pixel_x, pixel_y);
        camera.engine_camera_base().transform.get().matrix3 * view_point
    }
    pub fn world_to_pixel(point: Vec3, pixel: &mut Point) -> bool {
        let mut screen = Vec3::default();
        if !WindowManager::camera().vector_to_screen(&mut screen, point) {
            return false;
        }
        pixel.x = FloatConversion::float_to_int((screen.x + 0.5).floor());
        pixel.y = FloatConversion::float_to_int((screen.y + 0.5).floor());
        true
    }
    pub fn direction(direction: &mut Vec3) {
        let mouse = Mouse::position();
        *direction =
            Self::screen_to_world(&WindowManager::camera(), mouse.x as f32, mouse.y as f32);
        *direction = direction.normalize();
    }
    pub fn pixel_to_view(camera: &Rc<dyn EngineCamera>, pixel_x: i32, pixel_y: i32) -> Vec3 {
        let camera = camera.engine_camera_base();
        Vec3::new(
            (pixel_x as f32 - camera.center_x.get()) / camera.pixels_per_unit_x.get()
                * camera.near_clip.get(),
            (pixel_y as f32 - camera.center_y.get()) / camera.pixels_per_unit_y.get()
                * camera.near_clip.get(),
            -camera.near_clip.get(),
        )
    }
    pub fn pixel_to_world(camera: &Rc<dyn EngineCamera>, pixel_x: i32, pixel_y: i32) -> Vec3 {
        camera.engine_camera_base().transform.get().matrix3
            * Self::pixel_to_view(camera, pixel_x, pixel_y)
    }
    pub fn pixel_direction(direction: &mut Vec3) {
        let mouse = Mouse::position();
        *direction = Self::pixel_to_world(&WindowManager::camera(), mouse.x, mouse.y);
        *direction = direction.normalize();
    }
}
