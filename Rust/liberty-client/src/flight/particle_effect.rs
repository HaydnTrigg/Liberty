use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EffectArchetype;
use crate::common::EffectLods;
use crate::common::FrameTiming;
use crate::common::Required;
use crate::flight::CameraNebula;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use crate::flight::EngineTrailEffect;
use crate::flight::JumpParticles;
use crate::flight::NebulaView;
use crate::flight::ObjectKind;
use crate::flight::TradeLaneParticleTunnel;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::effect_delete;
use crate::flight::effect_in_view;
use crate::flight::effect_start_effect;
use crate::flight::effect_stop;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_game::common::EquippedObjectBase;
use liberty_platform::Log;
use liberty_rendering::alchemy::FxEffect;
use liberty_rendering::alchemy::FxNode;
use liberty_rendering::alchemy::FxTransformSelector;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ParticleEffectBase {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub alchemy_effect: RefCell<Option<Rc<FxEffect>>>,
    pub node: RefCell<Option<Rc<FxNode>>>,
    pub radius: Cell<f32>,
    pub run_time_left: Cell<f32>,
    pub shown: Cell<bool>,
    pub owns_alchemy: Cell<bool>,
    pub owns_look: Cell<bool>,
    pub started: Cell<bool>,
    pub lod: Cell<f32>,
}

impl ParticleEffectBase {
    pub fn new(kind: EffectType) -> Self {
        Self {
            this: Weak::new(),
            base: EffectBase::new(kind),
            alchemy_effect: RefCell::new(None),
            node: RefCell::new(None),
            radius: Cell::new(0.0),
            run_time_left: Cell::new(-1.0),
            shown: Cell::new(false),
            owns_alchemy: Cell::new(false),
            owns_look: Cell::new(false),
            started: Cell::new(false),
            lod: Cell::new(1.0),
        }
    }
    pub fn new_rc(kind: EffectType) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(kind);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ParticleEffect: Effect {
    fn particle_effect_base(&self) -> &ParticleEffectBase;
    fn particle_effect_rc(&self) -> Rc<dyn ParticleEffect>;
    fn release_alchemy(&self) {
        let base = self.particle_effect_base();
        let alchemy_effect = base.alchemy_effect.borrow_mut().take();
        if let Some(alchemy_effect) = alchemy_effect {
            alchemy_effect.remove_nodes();
            alchemy_effect.dispose();
        }
        let node = base.node.borrow_mut().take();
        if let Some(node) = node {
            RenderHost::alchemy().remove_node(&node);
            node.release();
        }
    }
    fn create_alchemy(&self) -> bool {
        let base = self.particle_effect_base();
        if base.owns_alchemy.get() {
            return true;
        }
        if !base.started.get() {
            return false;
        }

        let node = RenderHost::alchemy().create_node();
        *base.node.borrow_mut() = Some(node.clone());

        let look = Required::require(base.base.look.borrow().as_ref());
        look.add_ref();
        base.owns_look.set(true);
        let effect_crc = look.effect_crc.get() as u32;
        let alchemy_effect = RenderHost::alchemy()
            .runtime()
            .effect_library()
            .create(Some(&node), effect_crc);
        *base.alchemy_effect.borrow_mut() = alchemy_effect;
        if base.alchemy_effect.borrow().is_none() {
            node.release();
            *base.node.borrow_mut() = None;
            let nickname = look.nickname.borrow().value();
            let file = look.alchemy.borrow().value();
            if RenderHost::alchemy()
                .runtime()
                .effect_library()
                .get(effect_crc)
                .is_none()
            {
                Log::error(&format!(
                    "could not find alchemy effect ({nickname}) in file ({file})"
                ));
                return false;
            }
            Log::error(&format!(
                "ParticleEffect.CreateAlchemy: could not create effect ({nickname}) in file ({file}) ... Effect is most likely corrupted"
            ));
            base.started.set(false);
            return false;
        }

        let alchemy = RenderHost::alchemy();
        alchemy.add_node(Some(alchemy.root()), &node);
        base.owns_alchemy.set(true);
        true
    }
    fn set_lod(&self, level: f32) {
        particle_effect_set_lod(self, level)
    }
}

pub fn as_particle_effect(effect: &Rc<dyn Effect>) -> Option<Rc<dyn ParticleEffect>> {
    fn cast<T: ParticleEffect>(effect: &Rc<dyn Effect>) -> Option<Rc<dyn ParticleEffect>> {
        let effect: Rc<dyn Any> = effect.clone();
        effect
            .downcast::<T>()
            .ok()
            .map(|effect| effect as Rc<dyn ParticleEffect>)
    }
    cast::<ParticleEffectBase>(effect)
        .or_else(|| cast::<EngineTrailEffect>(effect))
        .or_else(|| cast::<JumpParticles>(effect))
        .or_else(|| cast::<TradeLaneParticleTunnel>(effect))
}

pub fn particle_effect_is_active<This: ParticleEffect + ?Sized>(_this: &This) -> bool {
    true
}

pub fn particle_effect_delete<This: ParticleEffect + ?Sized>(this: &This) {
    let base = this.particle_effect_base();
    if base.owns_alchemy.get() {
        this.release_alchemy();
    }
    if base.owns_look.get() {
        let look = base.base.look.borrow().clone();
        if let Some(look) = look {
            look.release();
        }
    }
    effect_delete(this);
}

pub fn particle_effect_start_effect<This: ParticleEffect + ?Sized>(
    this: &This,
    archetype: Option<&Rc<EffectArchetype>>,
) -> bool {
    let base = this.particle_effect_base();
    base.base.stopped.set(true);
    base.started.set(false);
    let Some(archetype) = archetype else {
        Log::warning("ParticleEffect.StartEffect: archetype invalid (no archetype passed)");
        this.stop();
        return false;
    };
    if !ClientConfig::is_option_on(ConfigOption::Particles) || !RenderHost::started() {
        this.stop();
        return false;
    }

    effect_start_effect(this, Some(archetype));
    let Some(effect_type) = EffectTypes::get(base.base.kind.get()) else {
        Log::warning(&format!(
            "no type info specified for {}",
            archetype.nickname.get().get_string()
        ));
        this.stop();
        return false;
    };

    let generic_effect = archetype.generic_effect.borrow().clone();
    if effect_type.priority.get() < EffectSystem::minimum_priority()
        && effect_type.generic_priority.get() >= EffectSystem::minimum_priority()
        && generic_effect.is_some()
    {
        *base.base.look.borrow_mut() = generic_effect;
        base.base.priority.set(effect_type.generic_priority.get());
    } else {
        let visual_effect = archetype.visual_effect.borrow().clone();
        *base.base.look.borrow_mut() = visual_effect;
        base.base.priority.set(effect_type.priority.get());
    }
    if base.base.look.borrow().is_none() {
        Log::warning(
            "ParticleEffect.StartEffect: archetype invalid (no visual effect archetype specified)",
        );
        this.stop();
        return false;
    }

    base.started.set(true);
    base.base.stopped.set(false);
    base.run_time_left.set(effect_type.run_time.get());
    base.radius.set(effect_type.radius.get());
    if this.is_active() {
        this.add_to_kind_list();
    }
    base.started.get()
}

pub fn particle_effect_stop<This: ParticleEffect + ?Sized>(this: &This) {
    let base = this.particle_effect_base();
    let alchemy_effect = base.alchemy_effect.borrow().clone();
    let Some(alchemy_effect) = alchemy_effect else {
        effect_stop(this);
        return;
    };
    this.add_to_kind_list();
    this.detach();
    if base.run_time_left.get() < 0.0 || base.run_time_left.get() > 1.0 {
        base.run_time_left.set(1.0);
    }
    alchemy_effect.remove_emitters();
}

pub fn particle_effect_get_sphere<This: ParticleEffect + ?Sized>(
    this: &This,
    center: &mut Vector,
) -> f32 {
    let world = this.get_world_transform();
    *center = world.translation;
    this.particle_effect_base().radius.get()
}

pub fn particle_effect_update_visibility<This: ParticleEffect + ?Sized>(
    this: &This,
    _seconds: f32,
    camera: &Rc<dyn IRenderCamera>,
) -> bool {
    let base = this.particle_effect_base();
    if !ClientConfig::is_option_on(ConfigOption::Particles) {
        return false;
    }

    if let Some(object) = base.base.owner.get() {
        let game_object = object.require_client_game_object();
        let kind = game_object.client_game_object_base().kind;
        if kind == ObjectKind::Ship || kind == ObjectKind::Solar {
            let equipped_object = EquippedObjectBase::cast_game_object(
                game_object
                    .client_game_object_base()
                    .base
                    .link
                    .common_object()
                    .as_ref(),
            );
            if equipped_object.is_some_and(|equipped_object| {
                equipped_object
                    .equipped_object_base()
                    .cloak_percentage
                    .get()
                    >= 1.0
            }) {
                return false;
            }
            let current_nebula = CameraNebula::with_current(|current| current.borrow().clone());
            if let Some(current_nebula) = current_nebula {
                let mut immersion = 0.0f32;
                match game_object.get_zone(&mut immersion) {
                    None => {
                        if CameraNebula::state() == NebulaView::Inside {
                            return false;
                        }
                    }
                    Some(nebula) => {
                        if !Rc::ptr_eq(&nebula, &current_nebula) {
                            return false;
                        }
                        let world = this.get_world_transform();
                        if (world.translation - camera.position()).magnitude_squared()
                            > CameraNebula::fade_distance_squared()
                        {
                            return false;
                        }
                    }
                }
            }
        }
    }

    if base.base.priority.get() >= EffectSystem::minimum_priority() {
        let mut center = Vector::default();
        let radius = this.get_sphere(&mut center);
        let view = camera.inverse_transform().rotate_translate(center);
        let depth = -view.z;
        if depth + radius > camera.z_near() {
            let distance = EffectTypes::require(base.base.kind.get()).draw_distance();
            if depth - radius < distance {
                if ClientConfig::is_option_on(ConfigOption::AlchemyLod) {
                    let mut lod = base.lod.get();
                    let scaled =
                        EffectLods::get_scale(base.base.kind.get(), camera, depth, &mut lod);
                    base.lod.set(lod);
                    if !scaled {
                        base.lod.set(0.0);
                        return base.shown.get();
                    }
                }
                base.shown.set(effect_in_view(camera, view, radius));
            }
        }
    }
    base.shown.get()
}

pub fn particle_effect_update<This: ParticleEffect + ?Sized>(
    this: &This,
    seconds: f32,
    _camera: &Rc<dyn IRenderCamera>,
) -> bool {
    let base = this.particle_effect_base();
    if !ClientConfig::is_option_on(ConfigOption::Particles) {
        return false;
    }
    if FrameTiming::is_game_suspended() {
        return true;
    }

    let mut ended = !base.started.get();
    if !ended && base.run_time_left.get() > 0.0 {
        base.run_time_left.set(base.run_time_left.get() - seconds);
        ended = base.run_time_left.get() <= 0.0;
    }
    if !ended && base.owns_alchemy.get() {
        ended = !Required::require(base.alchemy_effect.borrow().as_ref()).has_appearances();
    }
    if ended {
        effect_stop(this);
        return false;
    }

    let Some(effect_type) = EffectTypes::get(base.base.kind.get()) else {
        Log::warning("effect shouldnt have gotten created w/o type info");
        return false;
    };

    if !effect_type.update_offscreen.get() && !base.shown.get() {
        return false;
    }
    if !this.create_alchemy() {
        this.stop();
        return false;
    }
    let alchemy_effect = base.alchemy_effect.borrow().clone();
    if let Some(alchemy_effect) = alchemy_effect {
        let world = this.get_world_transform();
        this.set_lod(base.lod.get());
        alchemy_effect.set_transform(FxTransformSelector::World, &world);
        alchemy_effect.update_transforms();
        alchemy_effect.update(seconds);
    }
    true
}

pub fn particle_effect_draw<This: ParticleEffect + ?Sized>(
    this: &This,
    camera: &Rc<dyn IRenderCamera>,
) {
    let base = this.particle_effect_base();
    base.shown.set(false);
    if !ClientConfig::is_option_on(ConfigOption::Particles) {
        return;
    }
    let alchemy_effect = base.alchemy_effect.borrow().clone();
    if let Some(alchemy_effect) = alchemy_effect {
        let camera: Rc<dyn IFxCamera> = camera.clone();
        alchemy_effect.draw(&camera);
    }
}

pub fn particle_effect_set_strength<This: ParticleEffect + ?Sized>(this: &This, strength: f32) {
    let alchemy_effect = this.particle_effect_base().alchemy_effect.borrow().clone();
    if let Some(alchemy_effect) = alchemy_effect {
        let strength = strength.clamp(0.0, 1.0);
        alchemy_effect.set_parameter(strength);
    }
}

pub fn particle_effect_set_lod<This: ParticleEffect + ?Sized>(this: &This, level: f32) {
    let alchemy_effect = this.particle_effect_base().alchemy_effect.borrow().clone();
    if let Some(alchemy_effect) = alchemy_effect {
        let level = level.clamp(0.0, 1.0);
        alchemy_effect.set_lod(level);
    } else {
        Log::warning("Trying to set LOD on effect that does not exist");
    }
}

impl Effect for ParticleEffectBase {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        particle_effect_get_sphere(self, center)
    }
    fn is_active(&self) -> bool {
        particle_effect_is_active(self)
    }
    fn update_visibility(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        particle_effect_update_visibility(self, seconds, camera)
    }
    fn update(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        particle_effect_update(self, seconds, camera)
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        particle_effect_draw(self, camera)
    }
    fn delete(&self) {
        particle_effect_delete(self)
    }
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        particle_effect_start_effect(self, archetype)
    }
    fn stop(&self) {
        particle_effect_stop(self)
    }
    fn set_strength(&self, strength: f32) {
        particle_effect_set_strength(self, strength)
    }
}

impl ParticleEffect for ParticleEffectBase {
    fn particle_effect_base(&self) -> &ParticleEffectBase {
        self
    }
    fn particle_effect_rc(&self) -> Rc<dyn ParticleEffect> {
        self.rc()
    }
}
