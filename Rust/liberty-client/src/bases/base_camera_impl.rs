use crate::common::DisplayManager;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cmp::Ordering;
use std::rc::Rc;

#[derive(Default)]
pub struct BaseCameraImplBase {
    pub pane_rectangle: Cell<ViewPane>,
    pub fovx: Cell<f32>,
    pub fovy: Cell<f32>,
    pub znear: Cell<f32>,
    pub zfar: Cell<f32>,
    pub tan_x: Cell<f32>,
    pub tan_y: Cell<f32>,
    pub aspect_ratio: Cell<f32>,
    pub half_width: Cell<f32>,
    pub half_height: Cell<f32>,
    pub horizontal_projection: Cell<f32>,
    pub vertical_projection: Cell<f32>,
    pub right: Cell<Vector>,
    pub top: Cell<Vector>,
}

impl BaseCameraImplBase {
    pub fn new() -> Self {
        Self {
            pane_rectangle: Cell::new(Default::default()),
            fovx: Cell::new(Default::default()),
            fovy: Cell::new(Default::default()),
            znear: Cell::new(Default::default()),
            zfar: Cell::new(Default::default()),
            tan_x: Cell::new(Default::default()),
            tan_y: Cell::new(Default::default()),
            aspect_ratio: Cell::new(Default::default()),
            half_width: Cell::new(Default::default()),
            half_height: Cell::new(Default::default()),
            horizontal_projection: Cell::new(Default::default()),
            vertical_projection: Cell::new(Default::default()),
            right: Cell::new(Default::default()),
            top: Cell::new(Default::default()),
        }
    }
}

pub trait BaseCameraImpl: Any + IRenderCamera {
    fn base_camera_impl_base(&self) -> &BaseCameraImplBase;
    fn base_camera_impl_rc(&self) -> Rc<dyn BaseCameraImpl>;
    fn initialize(&self, pane: Option<ViewPane>) {
        let b = self.base_camera_impl_base();
        b.vertical_projection.set(1.0);
        b.horizontal_projection.set(-1.0);
        b.znear.set(1.0);
        b.zfar.set(100000.0);
        b.aspect_ratio.set(4.0 / 3.0);
        b.tan_x.set(1.0);
        b.tan_y.set(0.75);
        if let Some(pane) = pane {
            b.pane_rectangle.set(pane);
        } else {
            let mut rectangle = b.pane_rectangle.get();
            rectangle.left = 0;
            rectangle.top = 0;
            rectangle.right = 639;
            rectangle.bottom = 479;
            b.pane_rectangle.set(rectangle);
        }
        let rectangle = b.pane_rectangle.get();
        let width = (rectangle.right - rectangle.left) as f32;
        let height = (rectangle.bottom - rectangle.top) as f32;
        b.half_width.set(width * 0.5);
        b.half_height.set(height * 0.5);
        b.horizontal_projection
            .set(b.half_width.get() / b.tan_x.get());
        b.vertical_projection
            .set(b.half_height.get() / -b.tan_y.get());
        self.update_x();
        self.update_y();
    }
    fn get_pane(&self) -> ViewPane {
        base_camera_impl_get_pane(self)
    }
    fn get_fovx(&self) -> f32 {
        base_camera_impl_get_fovx(self)
    }
    fn get_fovy(&self) -> f32 {
        base_camera_impl_get_fovy(self)
    }
    fn get_znear(&self) -> f32 {
        base_camera_impl_get_znear(self)
    }
    fn get_zfar(&self) -> f32 {
        base_camera_impl_get_zfar(self)
    }
    fn get_aspect(&self) -> f32 {
        base_camera_impl_get_aspect(self)
    }
    fn get_hpc(&self) -> f32 {
        base_camera_impl_get_hpc(self)
    }
    fn get_vpc(&self) -> f32 {
        base_camera_impl_get_vpc(self)
    }
    fn get_position(&self) -> Vector;
    fn get_orientation(&self) -> Matrix3;
    fn get_inverse_transform(&self) -> Transform;
    fn widened_tan_x(&self) -> f32 {
        let b = self.base_camera_impl_base();
        b.tan_x.get() * DisplayManager::widening(std::ptr::from_ref(self), b.pane_rectangle.get())
    }
    fn update_x(&self) {
        let b = self.base_camera_impl_base();
        b.fovx
            .set(((b.tan_x.get() as f64).atan() * (180.0 / MathConstants::PI as f64)) as f32);
        let tan_x = self.widened_tan_x();
        let mut right = Vector::new(1.0, 0.0, tan_x);
        right.normalize();
        b.right.set(right);
        b.horizontal_projection.set(b.half_width.get() / tan_x);
    }
    fn update_y(&self) {
        let b = self.base_camera_impl_base();
        let tan_y = b.tan_y.get();
        b.fovy
            .set(((tan_y as f64).atan() * (180.0 / MathConstants::PI as f64)) as f32);
        let mut top = Vector::new(0.0, 1.0, tan_y);
        top.normalize();
        b.top.set(top);
        b.vertical_projection.set(-(b.half_height.get() / tan_y));
    }
    fn delete(&self) {
        base_camera_impl_delete(self)
    }
    fn set_tan_x(&self, tangent: f32) {
        let b = self.base_camera_impl_base();
        b.tan_x.set(tangent);
        self.update_x();
        b.aspect_ratio.set(self.widened_tan_x() / b.tan_y.get());
    }
    fn set_tan_y(&self, tangent: f32) {
        let b = self.base_camera_impl_base();
        b.tan_y.set(tangent);
        self.update_y();
        b.aspect_ratio.set(self.widened_tan_x() / b.tan_y.get());
    }
    fn set_fovx(&self, fov: f32) {
        self.set_tan_x((((fov + fov) * (MathConstants::PI / 360.0)) as f64).tan() as f32);
    }
    fn set_fovy(&self, fov: f32) {
        self.set_tan_y((((fov + fov) * (MathConstants::PI / 360.0)) as f64).tan() as f32);
    }
    fn set_fovx_angle(&self, angle: f32) {
        let b = self.base_camera_impl_base();
        b.fovx.set(angle * 0.5);
        self.set_tan_x(((b.fovx.get() * MathConstants::DEGREES_TO_RADIANS) as f64).tan() as f32);
    }
    fn set_fovy_angle(&self, angle: f32) {
        let b = self.base_camera_impl_base();
        b.fovy.set(angle * 0.5);
        self.set_tan_y(((b.fovy.get() * MathConstants::DEGREES_TO_RADIANS) as f64).tan() as f32);
    }
    fn set_aspect(&self, width: i32, height: i32) {
        let b = self.base_camera_impl_base();
        b.aspect_ratio.set(width as f32 / height as f32);
        b.tan_y.set(self.widened_tan_x() / b.aspect_ratio.get());
        self.update_y();
    }
    fn set_pane(&self, pane: ViewPane) {
        let b = self.base_camera_impl_base();
        b.pane_rectangle.set(pane);
        let width = (pane.right - pane.left) as f32;
        let height = (pane.bottom - pane.top) as f32;
        b.half_width.set(width * 0.5);
        b.half_height.set(height * 0.5);
        b.horizontal_projection
            .set(b.half_width.get() / self.widened_tan_x());
        b.vertical_projection
            .set(-(b.half_height.get() / b.tan_y.get()));
    }
    fn set_fov(&self, fov: f32, width: i32, height: i32) {
        self.set_fovx(fov);
        self.set_aspect(width, height);
    }
    fn set_view(&self, pane: ViewPane, fov: f32, width: i32, height: i32) {
        self.set_pane(pane);
        self.set_fov(fov, width, height);
    }
}

pub fn base_camera_impl_get_pane<This: BaseCameraImpl + ?Sized>(this: &This) -> ViewPane {
    this.base_camera_impl_base().pane_rectangle.get()
}

pub fn base_camera_impl_get_fovx<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.base_camera_impl_base().fovx.get()
}

pub fn base_camera_impl_get_fovy<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.base_camera_impl_base().fovy.get()
}

pub fn base_camera_impl_get_znear<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.base_camera_impl_base().znear.get()
}

pub fn base_camera_impl_get_zfar<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.base_camera_impl_base().zfar.get()
}

pub fn base_camera_impl_get_aspect<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.base_camera_impl_base().aspect_ratio.get()
}

pub fn base_camera_impl_get_hpc<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    let b = this.base_camera_impl_base();
    b.horizontal_projection.get() / b.znear.get()
}

pub fn base_camera_impl_get_vpc<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    let b = this.base_camera_impl_base();
    b.vertical_projection.get() / b.znear.get()
}

pub fn base_camera_impl_object_visibility<This: BaseCameraImpl + ?Sized>(
    this: &This,
    view_position: Vector,
    radius: f32,
) -> Visibility {
    let b = this.base_camera_impl_base();
    let znear = b.znear.get();
    let zfar = b.zfar.get();
    if view_position.z > radius - znear {
        return Visibility::NotVisible;
    }
    let mut result = Visibility::FullyVisible;
    let nearest = radius + view_position.z;
    if nearest.partial_cmp(&-znear).is_none_or(Ordering::is_ge) {
        result = Visibility::PartiallyVisible;
    }
    if nearest < -zfar {
        return Visibility::NotVisible;
    }
    if (radius - zfar)
        .partial_cmp(&view_position.z)
        .is_none_or(Ordering::is_ge)
    {
        result = Visibility::PartiallyVisible;
    }
    let right = b.right.get();
    let mut side_distance = view_position.x.abs() * right.x + right.z * view_position.z;
    if side_distance > radius {
        return Visibility::NotVisible;
    }
    if side_distance
        .partial_cmp(&-radius)
        .is_none_or(Ordering::is_ge)
    {
        result = Visibility::PartiallyVisible;
    }
    let top = b.top.get();
    side_distance = view_position.y.abs() * top.y + top.z * view_position.z;
    if side_distance > radius {
        return Visibility::NotVisible;
    }
    if side_distance
        .partial_cmp(&-radius)
        .is_none_or(Ordering::is_ge)
    {
        result = Visibility::PartiallyVisible;
    }
    if (view_position.z as f64).abs() >= 0.0001 {
        let projected_scale = -(radius / view_position.z);
        if b.vertical_projection.get()
            * b.horizontal_projection.get()
            * projected_scale
            * projected_scale
            * -MathConstants::PI
            < 1.0
        {
            return Visibility::SubPixel;
        }
    }
    result
}

pub fn base_camera_impl_point_to_screen<This: BaseCameraImpl + ?Sized>(
    this: &This,
    screen_x: &mut f32,
    screen_y: &mut f32,
    depth: &mut f32,
    world_vector: Vector,
) -> bool {
    let view =
        Matrix3::transpose_multiply(this.get_orientation(), world_vector - this.get_position());
    let b = this.base_camera_impl_base();
    if view.z <= -b.znear.get() {
        let w = -1.0 / view.z;
        let pane = b.pane_rectangle.get();
        *screen_x =
            view.x * b.horizontal_projection.get() * w + pane.left as f32 + b.half_width.get();
        *screen_y =
            view.y * b.vertical_projection.get() * w + pane.top as f32 + b.half_height.get();
        *depth = -view.z;
        return true;
    }
    false
}

pub fn base_camera_impl_screen_to_point<This: BaseCameraImpl + ?Sized>(
    this: &This,
    world_vector: &mut Vector,
    screen_x: f32,
    screen_y: f32,
) -> f32 {
    let b = this.base_camera_impl_base();
    let pane = b.pane_rectangle.get();
    let x = (screen_x - (pane.left as f32 + b.half_width.get())) / b.horizontal_projection.get();
    let y = (screen_y - (pane.top as f32 + b.half_height.get())) / b.vertical_projection.get();
    let orientation = this.get_orientation();
    *world_vector = orientation.get_i() * x + orientation.get_j() * y - orientation.get_k();
    *world_vector *= b.znear.get();
    b.znear.get()
}

pub fn base_camera_impl_delete<This: BaseCameraImpl + ?Sized>(_this: &This) {}

pub fn base_camera_impl_pane<This: BaseCameraImpl + ?Sized>(this: &This) -> ViewPane {
    this.get_pane()
}

pub fn base_camera_impl_fov_x<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.get_fovx()
}

pub fn base_camera_impl_fov_y<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.get_fovy()
}

pub fn base_camera_impl_z_near<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.get_znear()
}

pub fn base_camera_impl_z_far<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.get_zfar()
}

pub fn base_camera_impl_aspect<This: BaseCameraImpl + ?Sized>(this: &This) -> f32 {
    this.get_aspect()
}

pub fn base_camera_impl_horizontal_projection_constant<This: BaseCameraImpl + ?Sized>(
    this: &This,
) -> f32 {
    this.get_hpc()
}

pub fn base_camera_impl_vertical_projection_constant<This: BaseCameraImpl + ?Sized>(
    this: &This,
) -> f32 {
    this.get_vpc()
}

pub fn base_camera_impl_position<This: BaseCameraImpl + ?Sized>(this: &This) -> Vector {
    this.get_position()
}

pub fn base_camera_impl_orientation<This: BaseCameraImpl + ?Sized>(this: &This) -> Matrix3 {
    this.get_orientation()
}

pub fn base_camera_impl_inverse_transform<This: BaseCameraImpl + ?Sized>(this: &This) -> Transform {
    this.get_inverse_transform()
}
