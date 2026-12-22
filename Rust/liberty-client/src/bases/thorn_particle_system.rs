use crate::bases::AlchemyEffect;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use crate::common::VisualEffectArchetype;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::CacheString;
use liberty_game::common::Csys;
use liberty_platform::Log;
use liberty_rendering::alchemy::FxTransformSelector;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornParticleSystem {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub effect: Rc<AlchemyEffect>,
    pub archetype: RefCell<Option<Rc<VisualEffectArchetype>>>,
    pub frame: Rc<Csys>,
    pub parameter: Cell<f32>,
}

impl ThornParticleSystem {
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        let frame = Csys::new();
        frame.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            effect: AlchemyEffect::new(),
            archetype: RefCell::new(None),
            frame,
            parameter: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_effect(&self, name: Option<&str>) {
        let archetype = VisualEffectArchetype::find(&CacheString::new_text(name));
        *self.archetype.borrow_mut() = archetype.clone();
        if let Some(archetype) = archetype {
            archetype.add_ref();
        } else {
            Log::error(&format!(
                "ThornParticleSystem: Failed to find [VisEffect] {}.",
                name.unwrap_or("")
            ));
        }
    }
}

impl ThornComponent for ThornParticleSystem {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        self.stop_particle_system();
        let archetype = self.archetype.borrow().clone();
        if let Some(archetype) = archetype {
            archetype.release();
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        self.effect.draw(camera);
    }
}

impl ThornControl for ThornParticleSystem {
    fn set_position(&self, position: Vector) {
        self.frame.position.set(position);
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.frame.orientation.set(orientation);
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.frame.position.get()
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.frame.orientation.get()
    }
    fn start_particle_system(&self) -> bool {
        let archetype = self.archetype.borrow().clone();
        if archetype.is_some() {
            self.effect.start(archetype);
        }
        true
    }
    fn stop_particle_system(&self) {
        self.effect.stop();
    }
    fn update_particle_system(&self, delta_time: u32) {
        let seconds = (delta_time as i32 as f64 * 0.001) as f32;
        let effect = self.effect.effect.borrow().clone();
        if let Some(effect) = effect {
            let transform = self.frame.get_transform();
            effect.set_transform(FxTransformSelector::Local, &transform);
            effect.update_transforms();
            effect.update(seconds);
        }
    }
    fn set_particle_system_parameter(&self, parameter: f32) {
        self.parameter.set(parameter);
        let effect = self.effect.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_parameter(parameter);
        }
    }
    fn get_particle_system_parameter(&self, _parameter: f32) -> f32 {
        self.parameter.get()
    }
}
