use crate::bases::BaseCamera;
use crate::bases::BaseCameraImpl;
use crate::bases::RoomCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RoomCameraInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomCameraState {
    pub this: Weak<Self>,
    pub orientation: Cell<Quaternion>,
    pub position: Cell<Vector>,
    pub fov: Cell<f32>,
    pub near_clip: Cell<f32>,
    pub far_clip: Cell<f32>,
}

impl RoomCameraState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            orientation: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            fov: Cell::new(Default::default()),
            near_clip: Cell::new(Default::default()),
            far_clip: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn from(camera: &Rc<BaseCamera>) -> Rc<RoomCameraState> {
        let state = RoomCameraState::new();
        state
            .orientation
            .set(Quaternion::from_matrix(camera.get_orientation()));
        state.position.set(camera.get_position());
        state.fov.set(camera.get_fovx());
        state.near_clip.set(camera.get_znear());
        state.far_clip.set(camera.get_zfar());
        state
    }
    pub fn from_room_camera(room_camera: &Rc<RoomCameraInfo>) -> Rc<RoomCameraState> {
        let state = RoomCameraState::new();
        state
            .orientation
            .set(Quaternion::from_matrix(room_camera.csys.orientation.get()));
        state.position.set(room_camera.csys.position.get());
        state.fov.set(room_camera.fov.get());
        state.near_clip.set(room_camera.near_plane.get());
        state.far_clip.set(room_camera.far_plane.get());
        state
    }
    pub fn apply(camera: &Rc<BaseCamera>, state: &Rc<RoomCameraState>) {
        RoomCamera::set_transform(
            camera,
            Transform::new(
                Matrix3::from_quaternion(state.orientation.get()),
                state.position.get(),
            ),
        );
        RoomCamera::set_fov(camera, state.fov.get());
        RoomCamera::set_z_near(camera, state.near_clip.get());
        RoomCamera::set_z_far(camera, state.far_clip.get());
    }
    pub fn are_same(first: &Rc<RoomCameraState>, second: &Rc<RoomCameraState>) -> bool {
        let offset = first.position.get() - second.position.get();
        if offset.x.abs() >= 1e-7
            || offset.y.abs() >= 1e-7
            || offset.z.abs() >= 1e-7
            || (first.fov.get() - second.fov.get()).abs() >= 1e-4
            || (first.near_clip.get() - second.near_clip.get()).abs() >= 1e-7
            || (first.far_clip.get() - second.far_clip.get()).abs() >= 1e-7
        {
            return false;
        }
        let turn = first.orientation.get() - second.orientation.get();
        turn.x.abs() < 1e-5 && turn.y.abs() < 1e-5 && turn.z.abs() < 1e-5 && turn.w.abs() < 1e-5
    }
}
