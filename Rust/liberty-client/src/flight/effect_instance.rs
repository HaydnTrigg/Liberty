use crate::common::EffectArchetype;
use crate::common::SoundSource;
use crate::flight::Effect;
use crate::flight::GameLight;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::SpaceObject;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectInstance {
    pub this: Weak<Self>,
    pub archetype: RefCell<Option<Rc<EffectArchetype>>>,
    pub sound: RefCell<Option<Rc<dyn SoundSource>>>,
    pub effect: RefCell<Option<Rc<dyn Effect>>>,
    pub light: RefCell<Option<Rc<dyn GameLight>>>,
}

impl EffectInstance {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: RefCell::new(Default::default()),
            sound: RefCell::new(Default::default()),
            effect: RefCell::new(Default::default()),
            light: RefCell::new(Default::default()),
        })
    }
    pub fn new_effect(effect: Option<Rc<dyn Effect>>) -> Rc<Self> {
        let instance = Self::new();
        *instance.effect.borrow_mut() = effect;
        instance.add_reference();
        instance
    }
    pub fn new_effect_archetype_effect_source_game_light(
        archetype: Option<Rc<EffectArchetype>>,
        effect: Option<Rc<dyn Effect>>,
        sound: Option<Rc<dyn SoundSource>>,
        light: Option<Rc<dyn GameLight>>,
    ) -> Rc<Self> {
        let instance = Self::new();
        *instance.archetype.borrow_mut() = archetype;
        *instance.sound.borrow_mut() = sound;
        *instance.effect.borrow_mut() = effect;
        *instance.light.borrow_mut() = light;
        instance.add_reference();
        instance
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn add_reference(&self) {
        if let Some(effect) = self.effect.borrow().as_ref() {
            effect.add_reference();
        }
        if let Some(sound) = self.sound.borrow().as_ref() {
            sound.add_ref();
        }
        if let Some(light) = self.light.borrow().as_ref() {
            light.add_reference();
        }
    }
    pub fn release(&self) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.release();
            *self.effect.borrow_mut() = None;
        }
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.release();
            *self.sound.borrow_mut() = None;
        }
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.release();
            *self.light.borrow_mut() = None;
        }
        *self.archetype.borrow_mut() = None;
    }
    pub fn stop(&self) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.stop();
        }
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.attach(None, Transform::identity());
            sound.stop();
        }
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.stop_animation();
            light.disable();
        }
        self.release();
    }
    pub fn set_transform(&self, transform: Transform) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_transform(transform);
        }
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.set_position(transform.translation);
        }
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.place(transform);
        }
    }
    pub fn set_velocity(&self, velocity: Vector) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_velocity(velocity);
        }
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.set_velocity(velocity);
        }
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.set_velocity(velocity);
        }
    }
    pub fn attach(
        &self,
        object: Option<&Rc<dyn SpaceObject>>,
        instance: Option<&Rc<EngineInstance>>,
        transform: Transform,
    ) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.attach(object, instance, transform);
        }
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.attach(instance, transform);
        }
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.attach(instance, transform);
        }
    }
    pub fn set_strength(&self, strength: f32) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_strength(strength);
        }
    }
    pub fn alive(&self) -> bool {
        if self
            .effect
            .borrow()
            .as_ref()
            .is_some_and(|effect| !effect.effect_base().stopped.get())
        {
            return true;
        }
        if self
            .sound
            .borrow()
            .as_ref()
            .is_some_and(|sound| sound.is_on())
        {
            return true;
        }
        if self
            .light
            .borrow()
            .as_ref()
            .is_some_and(|light| light.game_light_base().animation.frames.borrow().is_none())
        {
            return true;
        }
        false
    }
    pub fn duplicate(&self) -> Rc<EffectInstance> {
        let archetype = self.archetype.borrow().clone();
        let effect = self.effect.borrow().clone();
        let sound = self.sound.borrow().clone();
        let light = self.light.borrow().clone();
        Self::new_effect_archetype_effect_source_game_light(archetype, effect, sound, light)
    }
    pub fn copy_from(&self, other: &Rc<EffectInstance>) {
        self.release();
        let archetype = other.archetype.borrow().clone();
        *self.archetype.borrow_mut() = archetype;
        let effect = other.effect.borrow().clone();
        if let Some(effect) = &effect {
            effect.add_reference();
        }
        *self.effect.borrow_mut() = effect;
        let sound = other.sound.borrow().clone();
        if let Some(sound) = &sound {
            sound.add_ref();
        }
        *self.sound.borrow_mut() = sound;
        let light = other.light.borrow().clone();
        if let Some(light) = &light {
            light.add_reference();
        }
        *self.light.borrow_mut() = light;
    }
}
