use crate::bases::BaseCameraImpl;
use crate::bases::BaseCameraImplBase;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BaseCamera {
    pub this: Weak<Self>,
    pub base: BaseCameraImplBase,
    pub transform: Cell<Transform>,
    pub inverse: Cell<Transform>,
}

impl BaseCamera {
    pub fn new(pane: Option<ViewPane>) -> Rc<Self> {
        let camera = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseCameraImplBase::new(),
            transform: Cell::new(Transform::identity()),
            inverse: Cell::new(Transform::identity()),
        });
        camera.initialize(pane);
        camera
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_transform(&self) -> Transform {
        self.transform.get()
    }
    pub fn set_position(&self, position: Vector) {
        let mut transform = self.transform.get();
        transform.translation = position;
        self.transform.set(transform);
    }
    pub fn set_orientation(&self, orientation: Matrix3) {
        let mut transform = self.transform.get();
        transform.orientation = orientation;
        self.transform.set(transform);
    }
    pub fn set_transform(&self, value: Transform) {
        self.transform.set(value);
    }
    pub fn set_znear(&self, z: f32) {
        self.base.znear.set(z);
        self.set_fovx(self.base.fovx.get());
        self.set_fovy(self.base.fovy.get());
    }
    pub fn update_fov(&self) {
        self.set_fovx_angle(self.base.fovx.get() * 2.0);
        self.set_fovy_angle(self.base.fovy.get() * 2.0);
    }
}

impl BaseCameraImpl for BaseCamera {
    fn base_camera_impl_base(&self) -> &BaseCameraImplBase {
        &self.base
    }
    fn base_camera_impl_rc(&self) -> Rc<dyn BaseCameraImpl> {
        self.rc()
    }
    fn get_position(&self) -> Vector {
        self.transform.get().translation
    }
    fn get_orientation(&self) -> Matrix3 {
        self.transform.get().orientation
    }
    fn get_inverse_transform(&self) -> Transform {
        self.inverse.set(self.transform.get().inverse());
        self.inverse.get()
    }
}

impl IRenderCamera for BaseCamera {
    fn pane(&self) -> ViewPane {
        crate::bases::base_camera_impl_pane(self)
    }
    fn fov_x(&self) -> f32 {
        crate::bases::base_camera_impl_fov_x(self)
    }
    fn fov_y(&self) -> f32 {
        crate::bases::base_camera_impl_fov_y(self)
    }
    fn z_near(&self) -> f32 {
        crate::bases::base_camera_impl_z_near(self)
    }
    fn z_far(&self) -> f32 {
        crate::bases::base_camera_impl_z_far(self)
    }
    fn aspect(&self) -> f32 {
        crate::bases::base_camera_impl_aspect(self)
    }
    fn horizontal_projection_constant(&self) -> f32 {
        crate::bases::base_camera_impl_horizontal_projection_constant(self)
    }
    fn vertical_projection_constant(&self) -> f32 {
        crate::bases::base_camera_impl_vertical_projection_constant(self)
    }
    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility {
        crate::bases::base_camera_impl_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool {
        crate::bases::base_camera_impl_point_to_screen(
            self,
            screen_x,
            screen_y,
            depth,
            world_vector,
        )
    }
    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32 {
        crate::bases::base_camera_impl_screen_to_point(self, world_vector, screen_x, screen_y)
    }
}

impl IFxCamera for BaseCamera {
    fn position(&self) -> Vector {
        crate::bases::base_camera_impl_position(self)
    }
    fn orientation(&self) -> Matrix3 {
        crate::bases::base_camera_impl_orientation(self)
    }
    fn inverse_transform(&self) -> Transform {
        crate::bases::base_camera_impl_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}
