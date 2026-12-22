use crate::common::EffectArchetype;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::ParticleEffect;
use crate::flight::ParticleEffectBase;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct JumpParticles {
    pub this: Weak<Self>,
    pub base: ParticleEffectBase,
}

impl JumpParticles {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ParticleEffectBase::new(EffectType::JumpEffects),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Effect for JumpParticles {
    fn effect_base(&self) -> &EffectBase {
        &self.base.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        crate::flight::particle_effect_get_sphere(self, center)
    }
    fn is_active(&self) -> bool {
        crate::flight::particle_effect_is_active(self)
    }
    fn update_visibility(&self, _seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        self.base.shown.set(true);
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
        crate::flight::particle_effect_set_strength(self, strength)
    }
}

impl ParticleEffect for JumpParticles {
    fn particle_effect_base(&self) -> &ParticleEffectBase {
        &self.base
    }
    fn particle_effect_rc(&self) -> Rc<dyn ParticleEffect> {
        self.rc()
    }
}
