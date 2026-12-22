use crate::bases::BaseCamera;
use crate::bases::BaseCameraImpl;
use crate::common::DisplayManager;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Csys;
use liberty_game::common::ScreenRectangle;
use std::rc::Rc;

pub struct RoomCamera;

impl RoomCamera {
    pub fn create(
        frame: &Rc<Csys>,
        rect: ScreenRectangle,
        fov: f32,
        znear: f32,
        zfar: f32,
    ) -> Rc<BaseCamera> {
        let pane = ScreenRectangle::to_view_pane(rect);
        let camera = BaseCamera::new(Some(pane));
        camera.set_fovx(fov);
        camera.set_aspect(rect.get_width(), rect.get_height());
        camera.base.znear.set(znear);
        camera.update_fov();
        camera.base.zfar.set(zfar);
        camera.set_position(frame.position.get());
        camera.set_orientation(frame.orientation.get());
        camera
    }
    pub fn create_default() -> Rc<BaseCamera> {
        let frame = Csys::new();
        frame.set_identity();
        Self::create(
            &frame,
            DisplayManager::window_rectangle(),
            35.0,
            0.25,
            1000000.0,
        )
    }
    pub fn destroy(camera: Option<&Rc<BaseCamera>>) {
        if let Some(camera) = camera {
            camera.delete();
        }
    }
    pub fn set_position(camera: &Rc<BaseCamera>, position: Vector) {
        camera.set_position(position);
    }
    pub fn set_orientation(camera: &Rc<BaseCamera>, orientation: Matrix3) {
        camera.set_orientation(orientation);
    }
    pub fn set_transform(camera: &Rc<BaseCamera>, transform: Transform) {
        camera.set_transform(transform);
    }
    pub fn set_fov(camera: &Rc<BaseCamera>, fov: f32) {
        let pane = camera.get_pane();
        camera.set_fov(fov, pane.right - pane.left + 1, pane.bottom - pane.top + 1);
    }
    pub fn set_z_near(camera: &Rc<BaseCamera>, znear: f32) {
        camera.set_znear(znear);
    }
    pub fn set_z_far(camera: &Rc<BaseCamera>, zfar: f32) {
        camera.base.zfar.set(zfar);
    }
}
