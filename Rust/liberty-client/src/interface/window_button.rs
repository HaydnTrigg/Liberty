use crate::client_config::ClientConfig;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ObjectHandle;
use crate::config_option::ConfigOption;
use crate::interface::Object3D;
use crate::interface::WindowManager;
use crate::interface::WindowObject;
use crate::interface::WindowObjectBase;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::ScreenProjection;
use std::cell::Cell;
use std::rc::Rc;

pub struct WindowButtonBase {
    pub base: WindowObjectBase,
    pub base_2: Cell<Transform>,
    pub mouse_over: Cell<bool>,
    pub angle: Cell<f32>,
    pub speed: f32,
}

impl WindowButtonBase {
    pub fn new() -> Self {
        Self {
            base: WindowObjectBase::new(),
            base_2: Cell::new(Transform::identity()),
            mouse_over: Cell::new(false),
            angle: Cell::new(0.0),
            speed: 180.0,
        }
    }
    pub fn get_screen_bounds(object: &Rc<Object3D>, bounds: &mut ViewPane) -> bool {
        if !object.is_valid() {
            return false;
        }

        let mut radius = -1.0;
        let mut center = Vector::default();
        if let Some(instance) = object.instance() {
            (radius, center) = instance.get_bounding_sphere(true);
            center += instance.position();
        }

        ScreenProjection::get_bounding_rectangle(
            &(WindowManager::camera() as Rc<dyn IRenderCamera>),
            center,
            radius,
            bounds,
        )
    }
}

impl Default for WindowButtonBase {
    fn default() -> Self {
        Self::new()
    }
}

pub(crate) fn turned_angle(
    angle: f32,
    speed: f32,
    turning: bool,
    step: impl FnOnce() -> f32,
) -> f32 {
    let mut angle = angle;
    if speed > 0.0 {
        let step = step();
        if turning {
            angle += step;
        } else if angle > 180.0 {
            angle += step * 2.0;
            if angle > 359.0 {
                angle = 0.0;
            }
        } else {
            angle -= step * 2.0;
            if angle < 1.0 {
                angle = 0.0;
            }
        }
    }
    if angle >= 360.0 {
        angle -= 360.0;
    } else if angle <= -360.0 {
        angle += 360.0;
    }
    angle
}

pub trait WindowButton: WindowObject {
    fn window_button_base(&self) -> &WindowButtonBase;
    fn window_button_rc(&self) -> Rc<dyn WindowButton>;
}

pub fn window_button_turn_to<This: WindowButton + ?Sized>(this: &This, orientation: Matrix3) {
    let mut transform = this.window3_d_base().transform.get();
    transform.orientation = orientation;
    this.window_button_base().base_2.set(transform);
    this.set_transform(transform);
}

pub fn window_button_move_to<This: WindowButton + ?Sized>(this: &This, position: Vector) {
    let base = &this.window_button_base().base_2;
    let mut transform = base.get();
    transform.translation = position;
    base.set(transform);
    this.set_transform(transform);
}

pub fn window_button_on_mouse_over<This: WindowButton + ?Sized>(this: &This, mouse: Vector) {
    this.window_button_base()
        .mouse_over
        .set(this.hit_test(mouse));
}

pub fn window_button_on_mouse_leave<This: WindowButton + ?Sized>(this: &This, _mouse: Vector) {
    this.window_button_base().mouse_over.set(false);
}

pub fn window_button_hit_test<This: WindowButton + ?Sized>(this: &This, _mouse: Vector) -> bool {
    let mut screen_bounds = ViewPane::default();
    if !WindowButtonBase::get_screen_bounds(&this.window_object_base().object, &mut screen_bounds) {
        return false;
    }

    let mouse = Mouse::position();
    let mouse_x = mouse.x as f32;
    let mouse_y = mouse.y as f32;
    mouse_x >= screen_bounds.left as f32
        && mouse_x <= screen_bounds.right as f32
        && mouse_y >= screen_bounds.top as f32
        && mouse_y <= screen_bounds.bottom as f32
}

pub fn window_button_update<This: WindowButton + ?Sized>(this: &This) {
    let base = this.window_button_base();
    base.angle.set(turned_angle(
        base.angle.get(),
        base.speed,
        base.mouse_over.get(),
        || FrameTiming::get_delta() as f32 * base.speed,
    ));

    let place = base.base_2.get();
    this.set_transform(Transform::new(
        place.orientation
            * OrientationMatrices::from_yaw_pitch_roll(Vector::new(0.0, base.angle.get(), 0.0)),
        place.translation,
    ));

    this.update_own();
}

pub fn window_button_draw<This: WindowButton + ?Sized>(this: &This) {
    if !ClientConfig::is_option_on(ConfigOption::Interface)
        || !ClientConfig::is_option_on(ConfigOption::NeuroNet)
    {
        return;
    }

    if this.window3_d_base().visible.get() {
        this.window_object_base().object.draw(
            &(WindowManager::camera() as Rc<dyn IRenderCamera>),
            false,
            1.0,
        );
    }
    if this.window3_d_base().child().is_some() {
        this.draw_own();
    }
}
