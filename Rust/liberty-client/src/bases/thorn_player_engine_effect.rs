use crate::bases::ShipObject;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornPlayerEngineEffect {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub parameter: Cell<f32>,
}

impl ThornPlayerEngineEffect {
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            parameter: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ThornComponent for ThornPlayerEngineEffect {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        self.stop_particle_system();
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornPlayerEngineEffect {
    fn start_particle_system(&self) -> bool {
        if let Some(player) = ShipObject::get_player() {
            player.start_engines();
        }
        true
    }
    fn stop_particle_system(&self) {
        if let Some(player) = ShipObject::get_player() {
            player.stop_engines();
        }
    }
    fn set_particle_system_parameter(&self, parameter: f32) {
        self.parameter.set(parameter);
        if let Some(player) = ShipObject::get_player() {
            player.set_engine_sparam(parameter);
        }
    }
    fn get_particle_system_parameter(&self, _parameter: f32) -> f32 {
        self.parameter.get()
    }
}
