use crate::ClientConfig;
use crate::ConfigOption;
use crate::flight::AsteroidField;
use crate::flight::Space;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::Universe;
use liberty_game::common::ZoneShape;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static ASTEROID_FIELDS_ALL: RefCell<Vec<Rc<AsteroidField>>> = RefCell::new(Default::default());
    static ASTEROID_FIELDS_DETAIL: Cell<f32> = const { Cell::new(1.0) };
}

pub struct AsteroidFields;

impl AsteroidFields {
    pub fn static_detail() -> f32 {
        ASTEROID_FIELDS_DETAIL.with(Cell::get)
    }
    pub fn set_static_detail(value: f32) {
        ASTEROID_FIELDS_DETAIL.with(|cell| cell.set(value));
    }
    pub fn create(file: Option<&str>, zone_name: Option<&str>) {
        let Some(zone) = Universe::get_writable_zone(zone_name) else {
            Log::error(&format!(
                "AsteroidField ({}) linked to missing Zone ({})",
                file.unwrap_or(""),
                zone_name.unwrap_or("")
            ));
            return;
        };
        let shape = zone.get_shape();
        if shape != ZoneShape::Sphere && shape != ZoneShape::Ellipsoid {
            Log::warning(&format!(
                "Asteroid field ({}) hooked up to zone ({}) which is not a valid shape",
                file.unwrap_or(""),
                zone_name.unwrap_or("")
            ));
        }
        let asteroid_field = AsteroidField::new();
        ASTEROID_FIELDS_ALL.with(|all| all.borrow_mut().push(asteroid_field.clone()));
        asteroid_field.set_zone(Some(zone));
        asteroid_field.set_detail(Self::static_detail());
        asteroid_field.load(file);
    }
    pub fn destroy_all() {
        for asteroid_field in Self::all() {
            asteroid_field.delete();
        }
        Self::set_all(Vec::new());
    }
    pub fn update(camera: &Rc<dyn IRenderCamera>, delta_time: f32) {
        if ClientConfig::is_option_on(ConfigOption::Asteroids) {
            for asteroid_field in Self::all() {
                asteroid_field.update(camera, delta_time);
            }
        }
    }
    pub fn draw(camera: &Rc<dyn IRenderCamera>) {
        if ClientConfig::is_option_on(ConfigOption::Asteroids) {
            for asteroid_field in Self::all() {
                asteroid_field.draw(camera);
            }
        }
    }
    pub fn get_count() -> i32 {
        ASTEROID_FIELDS_ALL.with(|all| all.borrow().len() as i32)
    }
    pub fn all() -> Vec<Rc<AsteroidField>> {
        ASTEROID_FIELDS_ALL.with(|cell| cell.borrow().clone())
    }
    pub fn set_all(value: Vec<Rc<AsteroidField>>) {
        ASTEROID_FIELDS_ALL.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn set_detail(detail: f32) {
        Self::set_static_detail(detail);
        Space::set_camera_cut();
        for asteroid_field in Self::all() {
            asteroid_field.set_detail(detail);
        }
    }
}
