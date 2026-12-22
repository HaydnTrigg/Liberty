use crate::bases::ShipObject;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_thorn::AudioPropertyIndex;
use liberty_thorn::PropertySet;
use liberty_thorn::ThornAudioProperties;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornSoundEvent;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornPlayerEngineSound {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub attenuation: Cell<f32>,
}

impl ThornPlayerEngineSound {
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            attenuation: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ThornComponent for ThornPlayerEngineSound {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn set_attenuation(&self, attenuation: f32) {
        self.attenuation.set(attenuation);
        if let Some(player) = ShipObject::get_player() {
            player.set_engine_sound_volume(attenuation);
        }
    }
    fn stop(&self) {
        if let Some(player) = ShipObject::get_player() {
            player.stop_engine_sounds();
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornPlayerEngineSound {
    fn start_sound(&self, _sound: &Rc<ThornSoundEvent>, _time: u32) -> bool {
        if let Some(player) = ShipObject::get_player() {
            player.start_engine_sounds();
        }
        true
    }
    fn stop_sound(&self) {
        if let Some(player) = ShipObject::get_player() {
            player.stop_engine_sounds();
        }
    }
    fn set_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) {
        if property_mask.contains(AudioPropertyIndex::Attenuation) {
            self.set_attenuation(properties.attenuation);
        }
    }
    fn get_properties(
        &self,
        mut properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        if property_mask.contains(AudioPropertyIndex::Attenuation) {
            properties.attenuation = self.attenuation.get();
        }
        properties
    }
}
