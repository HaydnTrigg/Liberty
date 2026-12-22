use crate::common::CameraDistances;
use crate::common::DisplayManager;
use crate::common::Required;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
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
    pub transform: Cell<Transform>,
    pub inverse_out_of_date: Cell<bool>,
    pub inverse: Cell<Transform>,
    pub center_x: Cell<f32>,
    pub center_y: Cell<f32>,
    pub half_width: Cell<f32>,
    pub half_height: Cell<f32>,
    pub pixels_per_unit_x: Cell<f32>,
    pub pixels_per_unit_y: Cell<f32>,
    pub right: Cell<Vector>,
    pub top: Cell<Vector>,
    pub half_fov_x: Cell<f32>,
    pub half_fov_y: Cell<f32>,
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
            transform: Cell::new(Transform::identity()),
            inverse_out_of_date: Cell::new(false),
            inverse: Cell::new(Transform::identity()),
            center_x: Cell::new(0.0),
            center_y: Cell::new(0.0),
            half_width: Cell::new(0.0),
            half_height: Cell::new(0.0),
            pixels_per_unit_x: Cell::new(0.0),
            pixels_per_unit_y: Cell::new(0.0),
            right: Cell::new(Vector::default()),
            top: Cell::new(Vector::default()),
            half_fov_x: Cell::new(0.0),
            half_fov_y: Cell::new(0.0),
            aspect_ratio: Cell::new(0.0),
            near_clip: Cell::new(0.0),
            far_clip: Cell::new(0.0),
            screen_pane: Cell::new(ViewPane::default()),
            cut: Cell::new(false),
        };
        value.transform.set(Transform::identity());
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
        position: Vector,
        radius: f32,
    ) -> bool {
        let drawn = Required::require(camera);
        let view = drawn.inverse_transform().rotate_translate(position);
        drawn.object_visibility(view, radius) >= Visibility::PartiallyVisible
    }
}

pub trait EngineCamera: Any + IRenderCamera {
    fn engine_camera_base(&self) -> &EngineCameraBase;
    fn engine_camera_rc(&self) -> Rc<dyn EngineCamera>;
    fn screen_to_view(&self, screen_x: f32, screen_y: f32) -> Vector {
        let base = self.engine_camera_base();
        Vector::new(
            (screen_x - base.center_x.get()) * base.near_clip.get() / base.pixels_per_unit_x.get(),
            (screen_y - base.center_y.get()) * base.near_clip.get() / base.pixels_per_unit_y.get(),
            -base.near_clip.get(),
        )
    }
    fn set_transform(&self, transform: Transform) {
        let base = self.engine_camera_base();
        base.inverse_out_of_date.set(true);
        base.transform.set(transform);
    }
    fn vector_to_screen(&self, screen: &mut Vector, world_vector: Vector) -> bool {
        engine_camera_vector_to_screen(self, screen, world_vector)
    }
    fn get_velocity(&self) -> Vector {
        engine_camera_get_velocity(self)
    }
    fn set_parameter(&self, name: Option<&str>, value: Option<&str>) -> bool {
        engine_camera_set_parameter(self, name, value)
    }
    fn update_frustum(&self, tan_x: f32, tan_y: f32) {
        let base = self.engine_camera_base();
        let mut right = Vector::new(1.0, 0.0, tan_x);
        right.normalize();
        base.right.set(right);
        if tan_x > 0.0 {
            base.pixels_per_unit_x.set(base.half_width.get() / tan_x);
        }

        let mut top = Vector::new(0.0, 1.0, tan_y);
        top.normalize();
        base.top.set(top);
        if tan_y > 0.0 {
            base.pixels_per_unit_y
                .set(-(base.half_height.get() / tan_y));
        }
    }
    fn set_fov_x(&self, half_fov_x: f32) {
        let base = self.engine_camera_base();
        base.half_fov_x.set(half_fov_x);

        let tan_x = f64::from(base.half_fov_x.get() * MathConstants::DEGREES_TO_RADIANS).tan()
            as f32
            * DisplayManager::widening(std::ptr::from_ref(self), base.screen_pane.get());
        let tan_y = tan_x / base.aspect_ratio.get();
        base.half_fov_y
            .set((f64::from(tan_y).atan() * (180.0 / f64::from(MathConstants::PI))) as f32);

        self.update_frustum(tan_x, tan_y);
    }
    fn set_fov_y(&self, half_fov_y: f32) {
        let base = self.engine_camera_base();
        base.half_fov_y.set(half_fov_y);

        let tan_y =
            f64::from(base.half_fov_y.get() * MathConstants::DEGREES_TO_RADIANS).tan() as f32;
        let tan_x = tan_y * base.aspect_ratio.get();
        base.half_fov_x.set(
            (f64::from(
                tan_x / DisplayManager::widening(std::ptr::from_ref(self), base.screen_pane.get()),
            )
            .atan()
                * (180.0 / f64::from(MathConstants::PI))) as f32,
        );

        self.update_frustum(tan_x, tan_y);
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
        base.center_x
            .set(screen_pane.left as f32 + base.half_width.get());
        base.center_y
            .set(screen_pane.top as f32 + base.half_height.get());

        self.set_fov_x(base.half_fov_x.get());
        true
    }
}

pub fn engine_camera_position<This: EngineCamera + ?Sized>(this: &This) -> Vector {
    this.engine_camera_base().transform.get().translation
}

pub fn engine_camera_orientation<This: EngineCamera + ?Sized>(this: &This) -> Matrix3 {
    this.engine_camera_base().transform.get().orientation
}

pub fn engine_camera_pane<This: EngineCamera + ?Sized>(this: &This) -> ViewPane {
    this.engine_camera_base().screen_pane.get()
}

pub fn engine_camera_fov_x<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().half_fov_x.get()
}

pub fn engine_camera_fov_y<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().half_fov_y.get()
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
    this.engine_camera_base().pixels_per_unit_x.get() / this.engine_camera_base().near_clip.get()
}

pub fn engine_camera_vertical_projection_constant<This: EngineCamera + ?Sized>(this: &This) -> f32 {
    this.engine_camera_base().pixels_per_unit_y.get() / this.engine_camera_base().near_clip.get()
}

pub fn engine_camera_inverse_transform<This: EngineCamera + ?Sized>(this: &This) -> Transform {
    let base = this.engine_camera_base();
    if base.inverse_out_of_date.get() {
        base.inverse.set(base.transform.get().inverse());
        base.inverse_out_of_date.set(false);
    }
    base.inverse.get()
}

pub fn engine_camera_vector_to_screen<This: EngineCamera + ?Sized>(
    this: &This,
    screen: &mut Vector,
    world_vector: Vector,
) -> bool {
    let Vector { x, y, z } = screen;
    this.point_to_screen(x, y, z, world_vector)
}

pub fn engine_camera_screen_to_point<This: EngineCamera + ?Sized>(
    this: &This,
    world_vector: &mut Vector,
    screen_x: f32,
    screen_y: f32,
) -> f32 {
    let base = this.engine_camera_base();
    let view_point = Vector::new(
        base.near_clip.get() / base.pixels_per_unit_x.get() * (screen_x - base.center_x.get()),
        base.near_clip.get() / base.pixels_per_unit_y.get() * (screen_y - base.center_y.get()),
        -base.near_clip.get(),
    );
    *world_vector = base.transform.get().orientation * view_point;
    base.near_clip.get()
}

pub fn engine_camera_get_velocity<This: EngineCamera + ?Sized>(_this: &This) -> Vector {
    Vector::new(0.0, 0.0, 0.0)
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
    world_vector: Vector,
) -> bool {
    let base = this.engine_camera_base();
    let view = base.transform.get().inverse_rotate_translate(world_vector);
    if view.z <= -base.near_clip.get() {
        let inverse_depth = -1.0 / view.z;
        *screen_x = view.x * base.pixels_per_unit_x.get() * inverse_depth + base.center_x.get();
        *screen_y = view.y * base.pixels_per_unit_y.get() * inverse_depth + base.center_y.get();
        *depth = -view.z;
        return true;
    }
    false
}

pub fn engine_camera_object_visibility<This: EngineCamera + ?Sized>(
    this: &This,
    view_position: Vector,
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
    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility {
        engine_camera_object_visibility(self, view_position, radius)
    }
    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool {
        engine_camera_point_to_screen(self, screen_x, screen_y, depth, world_vector)
    }
    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32 {
        engine_camera_screen_to_point(self, world_vector, screen_x, screen_y)
    }
}

impl IFxCamera for EngineCameraBase {
    fn position(&self) -> Vector {
        engine_camera_position(self)
    }
    fn orientation(&self) -> Matrix3 {
        engine_camera_orientation(self)
    }
    fn inverse_transform(&self) -> Transform {
        engine_camera_inverse_transform(self)
    }
    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}
