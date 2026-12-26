use crate::common::CameraDistances;
use crate::common::DisplayManager;
use crate::common::Required;
use glam::{Affine3, Mat3, Vec2, Vec3};
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_files::ini::Numbers;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ENGINE_CAMERA_CURRENT: RefCell<Option<Rc<dyn EngineCamera>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct EngineCameraBase {
    pub this: Weak<Self>,
    pub transform: Cell<Affine3>,
    pub inverse_out_of_date: Cell<bool>,
    pub inverse: Cell<Affine3>,
    pub center: Cell<Vec2>,
    pub half_width: Cell<f32>,
    pub half_height: Cell<f32>,
    pub pixels_per_unit: Cell<Vec2>,
    pub right: Cell<Vec3>,
    pub top: Cell<Vec3>,
    pub half_fov: Cell<Vec2>,
    pub aspect_ratio: Cell<f32>,
    pub near_clip: Cell<f32>,
    pub far_clip: Cell<f32>,
    pub screen_pane: Cell<ViewPane>,
    pub cut: Cell<bool>,
}

impl EngineCameraBase {
    pub const DEFAULT_Z_NEAR: f32 = 3.0;
    pub fn new() -> Self {
        let value = Self {
            this: Weak::new(),
            transform: Cell::new(Affine3::IDENTITY),
            inverse_out_of_date: Cell::new(false),
            inverse: Cell::new(Affine3::IDENTITY),
            center: Cell::new(Vec2::ZERO),
            half_width: Cell::new(0.0),
            half_height: Cell::new(0.0),
            pixels_per_unit: Cell::new(Vec2::ZERO),
            right: Cell::new(Vec3::default()),
            top: Cell::new(Vec3::default()),
            half_fov: Cell::new(Vec2::ZERO),
            aspect_ratio: Cell::new(0.0),
            near_clip: Cell::new(0.0),
            far_clip: Cell::new(0.0),
            screen_pane: Cell::new(ViewPane::default()),
            cut: Cell::new(false),
        };
        value.transform.set(Affine3::IDENTITY);
        value.inverse_out_of_date.set(true);
        value.aspect_ratio.set(4.0 / 3.0);
        value.set_clip(Self::DEFAULT_Z_NEAR, CameraDistances::MAX_Z_FAR);
        value.half_width.set(320.0);
        value.half_height.set(240.0);
        value.set_fov_x(35.0);
        value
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
    pub fn current() -> Option<Rc<dyn IRenderCamera>> {
        Self::current_engine_camera().map(|camera| camera as Rc<dyn IRenderCamera>)
    }
    pub fn current_engine_camera() -> Option<Rc<dyn EngineCamera>> {
        ENGINE_CAMERA_CURRENT.with(|cell| cell.borrow().clone())
    }
    pub fn from_render_camera(camera: &Rc<dyn IRenderCamera>) -> Rc<dyn EngineCamera> {
        Self::current_engine_camera()
            .filter(|current| std::ptr::addr_eq(Rc::as_ptr(current), Rc::as_ptr(camera)))
            .expect("Specified cast is not valid.")
    }
    pub fn set_current(value: Option<Rc<dyn EngineCamera>>) {
        ENGINE_CAMERA_CURRENT.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn is_sphere_visible(
        camera: Option<&Rc<dyn IRenderCamera>>,
        position: Vec3,
        radius: f32,
    ) -> bool {
        let drawn = Required::require(camera);
        let view = drawn.inverse_transform().transform_point3(position);
        drawn.object_visibility(view, radius) >= Visibility::PartiallyVisible
    }
}

pub trait EngineCamera: Any + IRenderCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase;
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera>;
    fn screen_to_view(&self, screen: Vec2) -> Vec3 {
        let base = self.engine_camera_base();
        let near_clip = base.near_clip.get();
        ((screen - base.center.get()) * near_clip / base.pixels_per_unit.get()).extend(-near_clip)
    }
    fn set_transform(&self, transform: Affine3) {
        let base = self.engine_camera_base();
        base.inverse_out_of_date.set(true);
        base.transform.set(transform);
    }
    fn vector_to_screen(&self, screen: &mut Vec3, world_vector: Vec3) -> bool {
        engine_camera_vector_to_screen(self, screen, world_vector)
    }
    fn get_velocity(&self) -> Vec3 {
        engine_camera_get_velocity(self)
    }
    fn set_parameter(&self, name: Option<&str>, value: Option<&str>) -> bool {
        engine_camera_set_parameter(self, name, value)
    }
    fn update_frustum(&self, tangent: Vec2) {
        let base = self.engine_camera_base();
        base.right.set(Vec3::new(1.0, 0.0, tangent.x).normalize());
        base.top.set(Vec3::new(0.0, 1.0, tangent.y).normalize());
        let mut pixels_per_unit = base.pixels_per_unit.get();
        if tangent.x > 0.0 {
            pixels_per_unit.x = base.half_width.get() / tangent.x;
        }
        if tangent.y > 0.0 {
            pixels_per_unit.y = -(base.half_height.get() / tangent.y);
        }
        base.pixels_per_unit.set(pixels_per_unit);
    }
    fn set_fov_x(&self, half_fov_x: f32) {
        let base = self.engine_camera_base();
        let tan_x = half_fov_x.to_radians().tan()
            * DisplayManager::widening(std::ptr::from_ref(self), base.screen_pane.get());
        let tan_y = tan_x / base.aspect_ratio.get();
        base.half_fov
            .set(Vec2::new(half_fov_x, tan_y.atan().to_degrees()));

        self.update_frustum(Vec2::new(tan_x, tan_y));
    }
    fn set_fov_y(&self, half_fov_y: f32) {
        let base = self.engine_camera_base();
        let tan_y = half_fov_y.to_radians().tan();
        let tan_x = tan_y * base.aspect_ratio.get();
        let widened_tan_x =
            tan_x / DisplayManager::widening(std::ptr::from_ref(self), base.screen_pane.get());
        base.half_fov
            .set(Vec2::new(widened_tan_x.atan().to_degrees(), half_fov_y));

        self.update_frustum(Vec2::new(tan_x, tan_y));
    }
    fn set_clip(&self, near_clip: f32, far_clip: f32) {
        let base = self.engine_camera_base();
        base.near_clip.set(near_clip);
        base.far_clip.set(far_clip);
    }
    fn set_pane(&self, pane: ViewPane) {
        self.set_viewport(pane);
    }
    fn set_viewport(&self, pane: ViewPane) -> bool {
        let base = self.engine_camera_base();
        base.screen_pane.set(pane);

        let screen_pane = base.screen_pane.get();
        let width = (screen_pane.right - screen_pane.left + 1) as f32;
        let height = (screen_pane.bottom - screen_pane.top + 1) as f32;
        base.aspect_ratio.set(width / height);
        base.half_width.set(width * 0.5);
        base.half_height.set(height * 0.5);
        base.center.set(Vec2::new(
            screen_pane.left as f32 + base.half_width.get(),
            screen_pane.top as f32 + base.half_height.get(),
        ));

        self.set_fov_x(base.half_fov.get().x);
        true
    }
}

pub fn engine_camera_position<This: EngineCamera + ?Sized>(this: &This) -> Vec3 {
    this.engine_camera_base().transform.get().translation
}

pub fn engine_camera_orientation<This: EngineCamera + ?Sized>(this: &This) -> Mat3 {
    this.engine_camera_base().transform.get().matrix3
}

pub fn engine_camera_pane<This: EngineCamera + ?Sized>(this: &This) -> ViewPane {
    this.engine_camera_base().screen_pane.get()
}

pub fn engine_camera_fov_x<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().half_fov.get().x
}

pub fn engine_camera_fov_y<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().half_fov.get().y
}

pub fn engine_camera_z_near<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().near_clip.get()
}

pub fn engine_camera_z_far<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().far_clip.get()
}

pub fn engine_camera_aspect<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().aspect_ratio.get()
}

pub fn engine_camera_horizontal_projection_constant<This: EngineCamera + ?Sized>(
    this: &This,
) -> f32 {
    this.engine_camera_base().pixels_per_unit.get().x / this.engine_camera_base().near_clip.get()
}

pub fn engine_camera_vertical_projection_constant<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().pixels_per_unit.get().y / this.engine_camera_base().near_clip.get()
}

pub fn engine_camera_inverse_transform<This: EngineCamera + ?Sized>(this: &This) -> Affine3 {
    let base = this.engine_camera_base();
    if base.inverse_out_of_date.get() {
        base.inverse.set(base.transform.get().inverse());
        base.inverse_out_of_date.set(false);
    }
    base.inverse.get()
}

pub fn engine_camera_vector_to_screen<This: EngineCamera + ?Sized>(
    this: &This,
    screen: &mut Vec3,
    world_vector: Vec3,
) -> bool {
    let Vec3 { x, y, z } = screen;
    this.point_to_screen(x, y, z, world_vector)
}

pub fn engine_camera_screen_to_point<This: EngineCamera + ?Sized>(
    this: &This,
    world_vector: &mut Vec3,
    screen: Vec2,
) -> f32 {
    let base = this.engine_camera_base();
    *world_vector = base.transform.get().matrix3 * this.screen_to_view(screen);
    base.near_clip.get()
}

pub fn engine_camera_get_velocity<This: EngineCamera + ?Sized>(_this: &This) -> Vec3 {
    Vec3::new(0.0, 0.0, 0.0)
}

pub fn engine_camera_set_parameter<This: EngineCamera + ?Sized>(
    this: &This,
    name: Option<&str>,
    value: Option<&str>,
) -> bool {
    let base = this.engine_camera_base();
    let is = |key: &str| name.is_some_and(|name| eq_ignore_case(name, key));
    let number = || Numbers::parse_double(value.unwrap_or(""));
    if is("fovx") {
        this.set_fov_x((number() * 0.5) as f32);
    } else if is("fovy") {
        this.set_fov_y((number() * 0.5) as f32);
    } else if is("znear") {
        base.near_clip.set(number() as f32);
    } else if is("zfar") {
        base.far_clip.set(number() as f32);
    } else {
        return false;
    }
    true
}

pub fn engine_camera_point_to_screen<This: EngineCamera + ?Sized>(
    this: &This,
    screen_x: &mut f32,
    screen_y: &mut f32,
    depth: &mut f32,
    world_vector: Vec3,
) -> bool {
    let base = this.engine_camera_base();
    let view = base
        .transform
        .get()
        .inverse()
        .transform_point3(world_vector);
    if view.z <= -base.near_clip.get() {
        let inverse_depth = -1.0 / view.z;
        let screen =
            view.truncate() * base.pixels_per_unit.get() * inverse_depth + base.center.get();
        *screen_x = screen.x;
        *screen_y = screen.y;
        *depth = -view.z;
        return true;
    }
    false
}

pub fn engine_camera_object_visibility<This: EngineCamera + ?Sized>(
    this: &This,
    view_position: Vec3,
    radius: f32,
) -> Visibility {
    let base = this.engine_camera_base();
    let mut result = Visibility::FullyVisible;

    let nearest = -view_position.z - radius;
    let farthest = radius - view_position.z;
    if farthest < base.near_clip.get() {
        return Visibility::NotVisible;
    }
    if nearest < base.near_clip.get() {
        result = Visibility::PartiallyVisible;
    }

    let right = base.right.get();
    let mut plane_distance = view_position.x.abs() * right.x + right.z * view_position.z;
    if plane_distance > radius {
        return Visibility::NotVisible;
    }
    if plane_distance > -radius {
        result = Visibility::PartiallyVisible;
    }

    let top = base.top.get();
    plane_distance = view_position.y.abs() * top.y + top.z * view_position.z;
    if plane_distance > radius {
        return Visibility::NotVisible;
    }
    if plane_distance > -radius {
        result = Visibility::PartiallyVisible;
    }

    if nearest > base.far_clip.get() {
        return Visibility::NotVisible;
    }
    if farthest > base.far_clip.get() {
        result = Visibility::PartiallyVisible;
    }

    result
}

impl EngineCamera for EngineCameraBase {
    fn engine_camera_base(&self) -> &EngineCameraBase {
        self
    }
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera> {
        self.rc()
    }
}

impl IRenderCamera for EngineCameraBase {
    fn pane(&self) -> ViewPane {
        engine_camera_pane(self)
    }
    fn fov_x(&self) -> f32 {
        engine_camera_fov_x(self)
    }
    fn fov_y(&self) -> f32 {
        engine_camera_fov_y(self)
    }
    fn z_near(&self) -> f32 {
        engine_camera_z_near(self)
    }
    fn z_far(&self) -> f32 {
        engine_camera_z_far(self)
    }
    fn aspect(&self) -> f32 {
        engine_camera_aspect(self)
    }
    fn horizontal_projection_constant(&self) -> f32 {
        engine_camera_horizontal_projection_constant(self)
    }
    fn vertical_projection_constant(&self) -> f32 {
        engine_camera_vertical_projection_constant(self)
    }
    fn object_visibility(&self, view_position: Vec3, radius: f32) -> Visibility {
        engine_camera_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vec3,
    ) -> bool {
        engine_camera_point_to_screen(self, screen_x, screen_y, depth, world_vector)
    }
    fn screen_to_point(&self, world_vector: &mut Vec3, screen: Vec2) -> f32 {
        engine_camera_screen_to_point(self, world_vector, screen)
    }
}

impl IFxCamera for EngineCameraBase {
    fn position(&self) -> Vec3 {
        engine_camera_position(self)
    }
    fn orientation(&self) -> Mat3 {
        engine_camera_orientation(self)
    }
    fn inverse_transform(&self) -> Affine3 {
        engine_camera_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}
