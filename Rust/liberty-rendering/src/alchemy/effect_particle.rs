use std::cell::RefCell;

use liberty_engine::mathematics::Quaternion;

use super::{AlchemyRenderer, FxEffectRef, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct EffectParticle {
    pub rotation: Quaternion,
    life_effect: Option<FxEffectRef>,
    pub death_effect: Option<FxEffectRef>,
}

impl EffectParticle {
    pub fn life_effect(&self) -> FxEffectRef {
        self.life_effect
            .clone()
            .unwrap_or_else(|| panic!("The particle has no effect."))
    }

    pub fn set_life_effect(&mut self, value: Option<FxEffectRef>) {
        self.life_effect = value;
    }
}

impl FxParticleKind for EffectParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<EffectParticle>> {
        &renderer.effect_particle_pool
    }
}
