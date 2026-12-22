use crate::bases::AlchemyEffect;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientEngine;
use crate::common::EffectArchetype;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::DestroyedHandler;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::Csys;
use liberty_platform::Log;
use liberty_rendering::alchemy::FxTransformSelector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EngineEffect {
    pub this: Weak<Self>,
    pub effect: Rc<AlchemyEffect>,
    instance: RefCell<Option<Rc<EngineInstance>>>,
    pub frame: Rc<Csys>,
    pub finishing: Cell<bool>,
    pub lifetime: Cell<f32>,
    instance_destroyed: RefCell<Option<DestroyedHandler>>,
}

impl EngineEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect: AlchemyEffect::new(),
            instance: RefCell::new(None),
            frame: Csys::new(),
            finishing: Cell::new(false),
            lifetime: Cell::new(0.0),
            instance_destroyed: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.effect.stop();
        self.set_instance(None);
    }
    pub fn set_sparam(&self, sparam: f32) {
        let effect = self.effect.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_parameter(sparam);
        }
    }
    pub fn finish(&self) {
        let effect = self.effect.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.remove_emitters();
        }
        self.finishing.set(true);
        self.lifetime.set(0.0);
    }
    pub fn instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    pub fn set_instance(&self, value: Option<Rc<EngineInstance>>) {
        let old = self.instance.borrow().clone();
        if let Some(old) = old {
            old.remove_destroyed(&self.instance_destroyed_handler());
        }
        let instance = EngineInstance::live(value.as_ref());
        *self.instance.borrow_mut() = instance.clone();
        if let Some(instance) = instance {
            instance.add_destroyed(self.instance_destroyed_handler());
        }
    }
    pub fn start(
        &self,
        engine: ArchetypeId,
        time: f32,
        part: Option<Rc<EngineInstance>>,
        position: Vector,
        orientation: Matrix3,
    ) {
        self.effect.stop();
        self.set_instance(part);
        self.finishing.set(false);
        self.lifetime.set(0.0);
        self.frame.orientation.set(orientation);
        self.frame.position.set(position);

        let equipment = Archetype::require_equipment(engine);
        if equipment.get_class_type() == ArchetypeClassType::Engine {
            let root: Rc<dyn ArchetypeRoot> = equipment;
            let flame = root
                .require_client_object::<ArchetypeClientEngine>()
                .flame_effect
                .get();
            if !flame.is_empty() {
                if let Some(effect_archetype) = EffectArchetype::find(flame.get_id()) {
                    let visual_effect = effect_archetype.visual_effect.borrow().clone();
                    if self.effect.start(visual_effect) {
                        self.finishing.set(false);
                        self.lifetime.set(time);
                    }
                } else {
                    Log::error(&format!(
                        "Cannot load engine flame effect ID={}, name={}",
                        flame.get_id(),
                        flame.get_string()
                    ));
                }
            }
        }
        self.update(0.0);
    }
    pub fn update(&self, delta_time: f32) {
        let Some(effect) = self.effect.effect.borrow().clone() else {
            return;
        };

        let instance_transform = self
            .instance
            .borrow()
            .as_ref()
            .map(|instance| instance.transform())
            .unwrap_or(Transform::identity());
        let transform = instance_transform * self.frame.get_transform();
        effect.set_transform(FxTransformSelector::World, &transform);
        effect.update_transforms();
        effect.update(delta_time);
        if !self.finishing.get() {
            if self.lifetime.get() >= 0.0 {
                self.lifetime.set(self.lifetime.get() - delta_time);
                if self.lifetime.get() <= 0.0 {
                    self.finish();
                }
            }
        } else if !effect.has_appearances() {
            self.effect.stop();
        }
    }
    fn instance_destroyed_handler(&self) -> DestroyedHandler {
        self.instance_destroyed
            .borrow_mut()
            .get_or_insert_with(|| {
                let this = self.this.clone();
                Rc::new(move |instance: &Rc<EngineInstance>| {
                    if let Some(this) = this.upgrade() {
                        this.instance_destroyed(instance);
                    }
                })
            })
            .clone()
    }
    fn instance_destroyed(&self, instance: &Rc<EngineInstance>) {
        self.frame
            .set_transform(instance.transform() * self.frame.get_transform());
        *self.instance.borrow_mut() = None;
    }
}
