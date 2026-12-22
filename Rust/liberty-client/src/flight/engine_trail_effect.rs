use crate::common::EffectArchetype;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::ParticleEffect;
use crate::flight::ParticleEffectBase;
use crate::flight::particle_effect_set_strength;
use crate::flight::particle_effect_update_visibility;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EngineTrailEffect {
    pub this: Weak<Self>,
    pub base: ParticleEffectBase,
    pub strength: Cell<f32>,
}

impl EngineTrailEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ParticleEffectBase::new(EffectType::None),
            strength: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Effect for EngineTrailEffect {
    fn effect_base(&self) -> &EffectBase {
        &self.base.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        let mut radius = self.strength.get() * self.base.radius.get();
        if radius < 10.0 {
            radius = 10.0;
        }
        let world = self.get_world_transform();
        *center = world.translation;
        radius
    }
    fn is_active(&self) -> bool {
        crate::flight::particle_effect_is_active(self)
    }
    fn update_visibility(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        let fade = self.base.lod.get();
        self.base
            .shown
            .set(particle_effect_update_visibility(self, seconds, camera));
        if !self.base.shown.get() && fade > 0.0 {
            let mut level = fade - seconds * 0.5;
            if level < 0.0 {
                level = 0.0;
            }
            self.base.lod.set(level);
            self.base.shown.set(true);
        }
        self.base.shown.get()
    }
    fn update(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        crate::flight::particle_effect_update(self, seconds, camera)
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        crate::flight::particle_effect_draw(self, camera)
    }
    fn delete(&self) {
        crate::flight::particle_effect_delete(self)
    }
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        crate::flight::particle_effect_start_effect(self, archetype)
    }
    fn stop(&self) {
        crate::flight::particle_effect_stop(self)
    }
    fn set_strength(&self, strength: f32) {
        self.strength.set(strength);
        particle_effect_set_strength(self, strength);
    }
}

impl ParticleEffect for EngineTrailEffect {
    fn particle_effect_base(&self) -> &ParticleEffectBase {
        &self.base
    }
    fn particle_effect_rc(&self) -> Rc<dyn ParticleEffect> {
        self.rc()
    }
}
