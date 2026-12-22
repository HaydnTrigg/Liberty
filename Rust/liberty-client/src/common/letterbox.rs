use crate::bases::BaseCameraImpl;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::ScreenFade;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::ScreenRectangle;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static LETTERBOX_SPEED: Cell<f32> = const { Cell::new(3.0) };
    static LETTERBOX_TARGET: Cell<f32> = Cell::new(Default::default());
    static LETTERBOX_AMOUNT: Cell<f32> = Cell::new(Default::default());
    static LETTERBOX_MOVING: Cell<bool> = Cell::new(Default::default());
    static LETTERBOX_CHANGED: Cell<bool> = Cell::new(Default::default());
    static LETTERBOX_PANE_CAMERA: RefCell<Option<Rc<dyn IRenderCamera>>> = RefCell::new(Default::default());
}

pub struct Letterbox;

impl Letterbox {
    pub fn speed() -> f32 {
        LETTERBOX_SPEED.with(Cell::get)
    }
    pub fn set_speed(value: f32) {
        LETTERBOX_SPEED.with(|cell| cell.set(value));
    }
    pub fn moving() -> bool {
        LETTERBOX_MOVING.with(Cell::get)
    }
    pub fn set_moving(value: bool) {
        LETTERBOX_MOVING.with(|cell| cell.set(value));
    }
    pub fn changed() -> bool {
        LETTERBOX_CHANGED.with(Cell::get)
    }
    pub fn set_changed(value: bool) {
        LETTERBOX_CHANGED.with(|cell| cell.set(value));
    }
    pub fn with_pane_camera<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IRenderCamera>>>) -> R) -> R {
        LETTERBOX_PANE_CAMERA.with(f)
    }
    pub fn set(amount: f32, speed: f32) {
        if ScreenFade::is_covered() {
            Letterbox::set_amount(amount);
        }
        Letterbox::set_target(amount);
        Letterbox::set_speed(speed);
        Letterbox::set_moving(true);
        Letterbox::with_pane_camera(|camera| *camera.borrow_mut() = None);
    }
    pub fn update(camera: Option<&Rc<dyn BaseCameraImpl>>) {
        if Letterbox::advance(camera.map(|camera| camera.clone() as Rc<dyn IRenderCamera>)) {
            let camera = camera.expect("The camera is set.");
            let rect = Letterbox::visible_rect();
            camera.set_view(
                ScreenRectangle::to_view_pane(rect),
                camera.fov_x(),
                rect.get_width(),
                rect.get_height(),
            );
        }
    }
    pub fn update_camera(camera: Option<&Rc<dyn EngineCamera>>) {
        if Letterbox::advance(camera.map(|camera| camera.clone() as Rc<dyn IRenderCamera>)) {
            let camera = camera.expect("The camera is set.");
            camera.set_pane(ScreenRectangle::to_view_pane(Letterbox::visible_rect()));
        }
    }
    pub fn frames<T: ?Sized>(camera: *const T) -> bool {
        Letterbox::with_pane_camera(|pane| {
            pane.borrow()
                .as_ref()
                .is_some_and(|pane| std::ptr::addr_eq(Rc::as_ptr(pane), camera))
        })
    }
    pub fn refresh() {
        Letterbox::with_pane_camera(|camera| *camera.borrow_mut() = None);
    }
    pub fn is_on() -> bool {
        Letterbox::amount() > 0.0
    }
    pub fn target() -> f32 {
        LETTERBOX_TARGET.with(Cell::get)
    }
    pub fn set_target(value: f32) {
        LETTERBOX_TARGET.with(|cell| cell.set(value));
    }
    pub fn amount() -> f32 {
        LETTERBOX_AMOUNT.with(Cell::get)
    }
    pub fn set_amount(value: f32) {
        LETTERBOX_AMOUNT.with(|cell| cell.set(value));
    }
    pub fn step(seconds: f32) -> bool {
        if !Letterbox::moving() {
            return false;
        }

        let amount = Letterbox::amount();
        let target = Letterbox::target();
        if amount < target {
            Letterbox::set_amount(amount + Letterbox::speed() * seconds);
            if Letterbox::amount() >= target {
                Letterbox::set_amount(target);
                Letterbox::set_moving(false);
            }
        } else if amount > target {
            Letterbox::set_amount(amount - Letterbox::speed() * seconds);
            if Letterbox::amount() <= target {
                Letterbox::set_amount(target);
                Letterbox::set_moving(false);
            }
        } else {
            Letterbox::set_moving(false);
        }
        true
    }
    pub fn visible_rect() -> ScreenRectangle {
        let window = DisplayManager::window_rectangle();
        let width = window.width as f32;
        let height = window.height as f32;
        let aspect = width / height;
        let bar_height = FloatConversion::double_to_int(
            (f64::from(height - width / ((1.85 - aspect) * Letterbox::amount() + aspect)) * 0.5
                + 0.5)
                .floor(),
        )
        .max(0);
        ScreenRectangle::new_i32_i32_i32_i32(
            window.x,
            window.y + bar_height,
            window.width,
            window.height - 2 * bar_height,
        )
    }
    pub fn tick(seconds: f32) {
        Letterbox::set_changed(Letterbox::changed() | Letterbox::step(seconds));
    }
    pub fn advance(camera: Option<Rc<dyn IRenderCamera>>) -> bool {
        let Some(camera) = camera else {
            return false;
        };
        let changed = Letterbox::changed() || !Letterbox::frames(Rc::as_ptr(&camera));
        Letterbox::set_changed(false);
        Letterbox::with_pane_camera(|pane| *pane.borrow_mut() = Some(camera));
        changed
    }
}
