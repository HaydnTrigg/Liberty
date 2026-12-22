use crate::common::EffectArchetype;
use crate::common::EngineCameraBase;
use crate::common::ScreenFade;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::effect_start_effect;
use crate::flight::effect_stop;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CameraFlash {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub time_left: Cell<f32>,
    pub close_by: Cell<bool>,
    pub camera: RefCell<Option<Rc<dyn IRenderCamera>>>,
}

impl CameraFlash {
    pub const FLASH_TIME: f32 = 0.4;
    pub const FLASH_FAR: f32 = 3000.0;
    pub const FLASH_NEAR: f32 = 2000.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EffectBase::new(EffectType::CodeProjectileEffect),
            time_left: Cell::new(Self::FLASH_TIME * 2.0),
            close_by: Cell::new(true),
            camera: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Effect for CameraFlash {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        *center = Vector::new(0.0, 0.0, 0.0);
        100.0
    }
    fn is_active(&self) -> bool {
        true
    }
    fn update_visibility(&self, _seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        true
    }
    fn update(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        let other_camera = self
            .camera
            .borrow()
            .as_ref()
            .is_some_and(|own| !std::ptr::addr_eq(Rc::as_ptr(own), Rc::as_ptr(camera)));
        if other_camera {
            self.time_left.set(Self::FLASH_TIME * 2.0);
        }
        let mut done = ScreenFade::is_covered();
        if !done && self.time_left.get() > 0.0 {
            self.time_left.set(self.time_left.get() - seconds);
            done = self.time_left.get() <= 0.0;
        }
        if done {
            ScreenFade::fade_in_from(
                Vector::new(1.0, 1.0, 1.0),
                Self::FLASH_TIME,
                self.close_by.get(),
            );
            effect_stop(self);
        }
        !done
    }
    fn draw(&self, _camera: &Rc<dyn IRenderCamera>) {}
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        let world = self.get_world_transform();
        let camera = EngineCameraBase::current();
        *self.camera.borrow_mut() = camera.clone();
        if let Some(camera) = camera {
            let distance = (camera.position() - world.translation).magnitude();
            let fraction = (distance - Self::FLASH_NEAR) / (Self::FLASH_FAR - Self::FLASH_NEAR);
            self.close_by.set(fraction <= 0.0);
            if !self.close_by.get() {
                if fraction > 1.0 {
                    return false;
                }
                self.time_left.set(self.time_left.get() * fraction);
            }
        }
        self.add_to_kind_list();
        ScreenFade::fade_out_to(Vector::new(1.0, 1.0, 1.0), Self::FLASH_TIME);
        effect_start_effect(self, archetype)
    }
}
