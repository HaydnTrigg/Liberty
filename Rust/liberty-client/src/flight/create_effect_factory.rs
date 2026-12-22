use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EffectArchetype;
use crate::common::Rgb;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::common::SoundSourceBase;
use crate::flight::CameraFlash;
use crate::flight::Effect;
use crate::flight::EffectInstance;
use crate::flight::EffectType;
use crate::flight::GameLightBase;
use crate::flight::LightAnimations;
use crate::flight::ParticleEffectBase;
use crate::flight::client_game_object::ClientObjectCast;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::IdString;
use liberty_game::common::SpaceObject;
use liberty_platform::LightType;
use liberty_platform::Log;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CREATE_EFFECT_FACTORY_BASIC: Rc<CreateEffectFactory> = CreateEffectFactory::initial_basic();
    static CREATE_EFFECT_FACTORY_CAMERA: Rc<CreateEffectFactory> = CreateEffectFactory::initial_camera();
}

pub struct CreateEffectFactory {
    pub this: Weak<Self>,
    create_effect: Rc<dyn Fn() -> Option<Rc<dyn Effect>>>,
    create_sound: Rc<dyn Fn() -> Option<Rc<dyn SoundSource>>>,
}

impl CreateEffectFactory {
    fn initial_basic() -> Rc<CreateEffectFactory> {
        Self::new(
            Rc::new(|| Some(ParticleEffectBase::new_rc(EffectType::None) as Rc<dyn Effect>)),
            Rc::new(|| Some(SoundSource3DBase::new_rc() as Rc<dyn SoundSource>)),
        )
    }
    pub fn basic() -> Rc<CreateEffectFactory> {
        CREATE_EFFECT_FACTORY_BASIC.with(Clone::clone)
    }
    fn initial_camera() -> Rc<CreateEffectFactory> {
        Self::new(
            Rc::new(|| Some(CameraFlash::new() as Rc<dyn Effect>)),
            Rc::new(|| Some(SoundSourceBase::new_rc(true) as Rc<dyn SoundSource>)),
        )
    }
    pub fn camera() -> Rc<CreateEffectFactory> {
        CREATE_EFFECT_FACTORY_CAMERA.with(Clone::clone)
    }
    pub fn new(
        create_effect: Rc<dyn Fn() -> Option<Rc<dyn Effect>>>,
        create_sound: Rc<dyn Fn() -> Option<Rc<dyn SoundSource>>>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            create_effect,
            create_sound,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn make_parts(&self, archetype: &Rc<EffectArchetype>) -> Rc<EffectInstance> {
        let parts = EffectInstance::new_effect_archetype_effect_source_game_light(
            Some(archetype.clone()),
            None,
            None,
            None,
        );
        let visible = archetype
            .visual_effect
            .borrow()
            .as_ref()
            .is_some_and(|visual_effect| !visual_effect.nickname.borrow().value().is_empty());
        if ClientConfig::is_option_on(ConfigOption::Particles) && visible {
            let effect = (self.create_effect)();
            *parts.effect.borrow_mut() = effect;
        }
        if archetype.sound_effect.borrow().is_some() {
            let sound = (self.create_sound)();
            *parts.sound.borrow_mut() = sound;
        }
        if archetype.light_radius.get() > 0.0 {
            let light = GameLightBase::new_rc();
            *parts.light.borrow_mut() = Some(light);
        }
        parts
    }
    pub fn create_owner_engine_instance(
        &self,
        name: IdString,
        owner: Option<&Rc<dyn SpaceObject>>,
        engine_instance: Option<&Rc<EngineInstance>>,
        transform: Transform,
        instance: Option<&Rc<EffectInstance>>,
    ) -> bool {
        let mut made = false;
        if !name.is_empty() {
            made = self.create_archetype_owner_engine_instance(
                EffectArchetype::find(name.id).as_ref(),
                owner,
                engine_instance,
                transform,
                instance,
            );
        }
        made
    }
    pub fn create(
        &self,
        name: IdString,
        transform: Transform,
        velocity: Vector,
        instance: Option<&Rc<EffectInstance>>,
    ) -> bool {
        let mut made = false;
        if !name.is_empty() {
            made = self.create_archetype(
                EffectArchetype::find(name.id).as_ref(),
                transform,
                velocity,
                instance,
            );
        }
        made
    }
    pub fn setup(&self, instance: &Rc<EffectInstance>, archetype: &Rc<EffectArchetype>) -> bool {
        let effect = instance.effect.borrow().clone();
        if let Some(effect) = effect
            && !effect.start_effect(Some(archetype))
        {
            effect.release();
            *instance.effect.borrow_mut() = None;
        }
        let sound = instance.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.set_loop(archetype.looping.get());
            let sound_effect = archetype.sound_effect.borrow().clone();
            if sound_effect.is_none() || !sound.play_from(sound_effect.as_ref(), 0) {
                sound.release();
                *instance.sound.borrow_mut() = None;
            }
        }
        let light = instance.light.borrow().clone();
        if let Some(light) = light {
            light.set_type(LightType::Point, true);
            light.set_color_color(Rgb::from(archetype.light_color.get()));
            light.set_falloff(archetype.light_radius.get());
            if !light.enable() {
                Log::warning(&format!(
                    "couldnt open light for {}",
                    archetype.nickname.get().get_string()
                ));
                light.release();
                *instance.light.borrow_mut() = None;
            } else {
                let name = archetype.light.name.borrow().clone();
                if !name.is_empty() {
                    let animation = LightAnimations::find_animation(Some(&name));
                    light.play(
                        animation.as_ref(),
                        archetype.light.range_scale.get(),
                        archetype.light.time_scale.get(),
                        0.0,
                    );
                }
            }
        }
        instance.alive()
    }
    pub fn create_archetype_owner_engine_instance(
        &self,
        archetype: Option<&Rc<EffectArchetype>>,
        owner: Option<&Rc<dyn SpaceObject>>,
        engine_instance: Option<&Rc<EngineInstance>>,
        transform: Transform,
        instance: Option<&Rc<EffectInstance>>,
    ) -> bool {
        let Some(archetype) =
            archetype.filter(|_| ClientConfig::is_option_on(ConfigOption::Effects))
        else {
            return false;
        };

        let parts = self.make_parts(archetype);
        parts.attach(owner, engine_instance, transform);

        self.setup(&parts, archetype);

        if let Some(instance) = instance {
            instance.copy_from(&parts);
        }
        if let Some(owner) = owner {
            owner
                .require_client_game_object()
                .client_game_object_base()
                .effects
                .add(&parts);
        }
        parts.delete();
        true
    }
    pub fn create_archetype(
        &self,
        archetype: Option<&Rc<EffectArchetype>>,
        transform: Transform,
        velocity: Vector,
        instance: Option<&Rc<EffectInstance>>,
    ) -> bool {
        let Some(archetype) =
            archetype.filter(|_| ClientConfig::is_option_on(ConfigOption::Effects))
        else {
            return false;
        };

        let parts = self.make_parts(archetype);
        parts.set_transform(transform);
        parts.set_velocity(velocity);

        if !self.setup(&parts, archetype) {
            parts.delete();
            return false;
        }

        if let Some(instance) = instance {
            instance.copy_from(&parts);
        }
        parts.delete();
        true
    }
}
