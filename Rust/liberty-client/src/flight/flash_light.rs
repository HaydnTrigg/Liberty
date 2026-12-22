use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::ArchetypeClientLight;
use crate::common::EngineLight;
use crate::common::LibraryTexture;
use crate::common::QuadBlend;
use crate::common::QuadCache;
use crate::common::QuadImage;
use crate::common::ShapeMapBase;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::HeadLight;
use crate::flight::SpaceRandom;
use crate::flight::effect_delete;
use crate::flight::game_light::GameLight;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FlashLight {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub equipment: RefCell<Option<Rc<ArchetypeClientLight>>>,
    pub on_fraction: Cell<f32>,
    pub rate: Cell<f32>,
    pub phase: Cell<f32>,
    pub intensity: Cell<f32>,
    pub headlight: bool,
    pub image: Rc<QuadImage>,
    pub light: RefCell<Option<Rc<HeadLight>>>,
}

impl FlashLight {
    pub fn new(headlight: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EffectBase::new(EffectType::Flashlight),
            equipment: RefCell::new(None),
            on_fraction: Cell::new(0.0),
            rate: Cell::new(0.0),
            phase: Cell::new(0.0),
            intensity: Cell::new(0.0),
            headlight,
            image: QuadImage::new(),
            light: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equipment(&self) -> Rc<ArchetypeClientLight> {
        self.equipment
            .borrow()
            .clone()
            .expect("The flash light has no equipment.")
    }
    pub fn set_equipment(&self, value: Rc<ArchetypeClientLight>) {
        *self.equipment.borrow_mut() = Some(value);
    }
    pub fn init(&self, equipment: Rc<ArchetypeClientLight>) -> bool {
        self.set_equipment(equipment.clone());
        self.rate.set(0.0);
        self.on_fraction.set(1.0);

        let light = equipment;
        let delay = light.average_delay.get() * SpaceRandom::range(0.9, 1.1);
        if delay > 0.0 {
            self.rate.set(1.0 / delay);
            self.on_fraction.set(
                self.rate.get()
                    * if delay < light.blink_duration.get() {
                        delay
                    } else {
                        light.blink_duration.get()
                    },
            );
        }

        self.phase.set(SpaceRandom::next_fraction() as f32);
        self.intensity.set(1.0);

        self.image.copy_from(&QuadImage::new());
        if let Some(shape) = ShapeMapBase::effects().find_shape(Some("shine")) {
            self.image
                .copy_from(&QuadImage::from_frame(&shape.texture().frame(0)));
        }

        if light.intensity.get() > 0.0 {
            if self.rate.get() != 0.0 {
                Log::warning("FlashLight: real light sources no longer blink");
            }

            if self.headlight {
                let head_light = HeadLight::new(self.rc());
                *self.light.borrow_mut() = Some(head_light.clone());
                if !head_light.setup(&light) {
                    head_light.release();
                    *self.light.borrow_mut() = None;
                }
            }
        }
        true
    }
    pub fn draw_flare(&self, camera: &Rc<dyn IRenderCamera>) {
        let world = self.get_world_transform();
        QuadCache::get_batch(&self.image, QuadBlend::Additive, true);

        let mut alpha = 1.0f32;
        let equipment = self.equipment();
        let flare_cone_min = equipment.flare_cone_min.get();
        let flare_cone_max = equipment.flare_cone_max.get();
        if flare_cone_min > flare_cone_max {
            let mut direction = world.translation - camera.position();
            let inverse_length = (1.0
                / f64::from(
                    direction.x * direction.x
                        + direction.y * direction.y
                        + direction.z * direction.z,
                )
                .sqrt()) as f32;
            direction.x *= inverse_length;
            direction.y *= inverse_length;
            direction.z *= inverse_length;
            let cosine = Vector::dot(direction, world.orientation.get_k());
            if cosine < flare_cone_max {
                alpha = 0.0;
            } else if cosine < flare_cone_min {
                alpha = (cosine - flare_cone_max) / (flare_cone_min - flare_cone_max);
            }
        }

        let mut glow = equipment.glow_color.get() * self.intensity.get();
        let color = equipment.min_color.get()
            + (equipment.color.get() - equipment.min_color.get()) * self.intensity.get();
        glow *= alpha;
        QuadCache::add_flare(
            Some(camera),
            world.translation,
            &[color.x, color.y, color.z],
            &[glow.x, glow.y, glow.z],
            equipment.bulb_size.get(),
            equipment.glow_size.get(),
        );
    }
}

impl Effect for FlashLight {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        let world = self.get_world_transform();
        *center = world.translation;
        let equipment = self.equipment();
        if equipment.glow_size.get() > equipment.bulb_size.get() {
            equipment.glow_size.get()
        } else {
            equipment.bulb_size.get()
        }
    }
    fn is_active(&self) -> bool {
        self.base.shown_this_frame.get()
    }
    fn update_visibility(&self, _seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        self.base.shown_this_frame.replace(false)
    }
    fn update(&self, seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        if self.rate.get() != 0.0 {
            self.phase.set(self.phase.get() + seconds * self.rate.get());
            if self.phase.get() >= 1.0 {
                self.phase.set(self.phase.get() - self.phase.get().floor());
            }

            let mut brightness = self.phase.get();
            if brightness > self.on_fraction.get() {
                brightness = 0.0;
            } else {
                brightness *= 2.0 / self.on_fraction.get();
                if brightness > 1.0 {
                    brightness = 2.0 - brightness;
                }
            }
            self.intensity.set(brightness);
        }
        true
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::FlashLights) {
            return;
        }
        if self.intensity.get() < 0.0 {
            return;
        }
        if ClientConfig::get_option(ConfigOption::FlashLights) == 1 {
            self.draw_flare(camera);
        }
    }
    fn delete(&self) {
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.disable();
            light.release();
            *self.light.borrow_mut() = None;
        }
        effect_delete(self);
    }
}
