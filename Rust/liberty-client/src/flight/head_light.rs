use crate::common::ArchetypeClientLight;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::Rgb;
use crate::common::Rgba;
use crate::flight::FlashLight;
use crate::flight::GameLight;
use crate::flight::GameLightBase;
use crate::flight::effect::Effect;
use crate::flight::game_light_update;
use liberty_platform::LightType;
use std::rc::Rc;
use std::rc::Weak;

pub struct HeadLight {
    pub this: Weak<Self>,
    pub base: GameLightBase,
    pub owner: Rc<FlashLight>,
}

impl HeadLight {
    pub fn new(owner: Rc<FlashLight>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameLightBase::new(),
            owner,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn setup(&self, equipment: &Rc<ArchetypeClientLight>) -> bool {
        let color = equipment.color.get();
        self.set_color_color(Rgb {
            r: Rgba::component_to_byte(color.x),
            g: Rgba::component_to_byte(color.y),
            b: Rgba::component_to_byte(color.z),
        });
        self.set_falloff(equipment.intensity.get());
        if equipment.lightsource_cone.get() < 180.0 {
            self.set_type(LightType::Spot, true);
            self.set_cone(equipment.lightsource_cone.get());
        } else {
            self.set_type(LightType::Point, true);
        }
        self.enable()
    }
}

impl EngineLight for HeadLight {
    fn engine_light_base(&self) -> &EngineLightBase {
        &self.base.base
    }
    fn engine_light_rc(&self) -> Rc<dyn EngineLight> {
        self.rc()
    }
    fn delete(&self) {
        crate::flight::game_light_delete(self)
    }
    fn enable(&self) -> bool {
        crate::flight::game_light_enable(self)
    }
    fn disable(&self) {
        crate::flight::game_light_disable(self)
    }
}

impl GameLight for HeadLight {
    fn game_light_base(&self) -> &GameLightBase {
        &self.base
    }
    fn game_light_rc(&self) -> Rc<dyn GameLight> {
        self.rc()
    }
    fn update(&self, seconds: f32) {
        game_light_update(self, seconds);
        let world = self.owner.get_world_transform();
        self.set_transform(world);
    }
}
