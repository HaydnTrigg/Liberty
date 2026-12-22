use crate::common::EffectArchetype;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeId;
use std::rc::Rc;

pub struct ExplosionResources;

impl ExplosionResources {
    pub fn add_reference(explosion: Option<&Rc<ArchetypeExplosion>>) {
        let Some(explosion) = explosion else {
            return;
        };

        let effects = explosion.effects.borrow().clone();
        for effect in &effects {
            if let Some(effect) = EffectArchetype::find(effect.effect_id.id) {
                effect.add_ref();
            }
        }
        let names = explosion.innards_debris_objects.borrow().clone();
        for name in &names {
            if let Some(archetype) = Archetype::get_simple(ArchetypeId { value: name.id }) {
                archetype.load();
            }
        }
    }
    pub fn release(explosion: Option<&Rc<ArchetypeExplosion>>) {
        let Some(explosion) = explosion else {
            return;
        };

        let effects = explosion.effects.borrow().clone();
        for effect in &effects {
            if let Some(effect) = EffectArchetype::find(effect.effect_id.id) {
                effect.release();
            }
        }
        let names = explosion.innards_debris_objects.borrow().clone();
        for name in &names {
            if let Some(archetype) = Archetype::get_simple(ArchetypeId { value: name.id }) {
                archetype.release();
            }
        }
    }
}
