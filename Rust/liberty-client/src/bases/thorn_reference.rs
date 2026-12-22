use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_platform::Log;
use liberty_thorn::AudioPropertyIndex;
use liberty_thorn::D3DLight;
use liberty_thorn::PropertySet;
use liberty_thorn::ThornAudioProperties;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornSoundEvent;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornReference {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    target: RefCell<Option<Rc<dyn ThornComponent>>>,
}

impl ThornReference {
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
        target: Option<&Rc<dyn ThornComponent>>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            target: RefCell::new(target.cloned()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn target(&self) -> Option<Rc<dyn ThornComponent>> {
        let target = self.target.borrow().clone();
        if target.is_none() && self.base.r#type == ThornEntityType::Camera {
            Log::error(&format!(
                "Using invalid camera reference {}",
                self.base.label.borrow().as_deref().unwrap_or("")
            ));
        }
        target
    }
}

impl ThornComponent for ThornReference {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn set_attenuation(&self, attenuation: f32) {
        if let Some(target) = self.target() {
            target.set_attenuation(attenuation);
        }
    }
    fn stop(&self) {
        *self.target.borrow_mut() = None;
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.target().and_then(|target| target.get_instance())
    }
}

impl ThornControl for ThornReference {
    fn set_position(&self, position: Vector) {
        if let Some(target) = self.target() {
            target.set_position(position);
        }
    }
    fn set_orientation(&self, orientation: Matrix3) {
        if let Some(target) = self.target() {
            target.set_orientation(orientation);
        }
    }
    fn get_position(&self, position: Vector) -> Vector {
        match self.target() {
            Some(target) => target.get_position(position),
            None => position,
        }
    }
    fn get_orientation(&self, orientation: Matrix3) -> Matrix3 {
        match self.target() {
            Some(target) => target.get_orientation(orientation),
            None => orientation,
        }
    }
    fn set_horizontal_fov(&self, fov: f32) {
        if let Some(target) = self.target() {
            target.set_horizontal_fov(fov);
        }
    }
    fn set_near_plane_distance(&self, distance: f32) {
        if let Some(target) = self.target() {
            target.set_near_plane_distance(distance);
        }
    }
    fn set_far_plane_distance(&self, distance: f32) {
        if let Some(target) = self.target() {
            target.set_far_plane_distance(distance);
        }
    }
    fn get_horizontal_fov(&self, fov: f32) -> f32 {
        match self.target() {
            Some(target) => target.get_horizontal_fov(fov),
            None => fov,
        }
    }
    fn get_near_plane_distance(&self, distance: f32) -> f32 {
        match self.target() {
            Some(target) => target.get_near_plane_distance(distance),
            None => distance,
        }
    }
    fn get_far_plane_distance(&self, distance: f32) -> f32 {
        match self.target() {
            Some(target) => target.get_far_plane_distance(distance),
            None => distance,
        }
    }
    fn set_on(&self, is_on: bool) {
        if let Some(target) = self.target() {
            target.set_on(is_on);
        }
    }
    fn set_light(&self, light: D3DLight) {
        if let Some(target) = self.target() {
            target.set_light(light);
        }
    }
    fn set_direction(&self, direction: Vector) {
        if let Some(target) = self.target() {
            target.set_direction(direction);
        }
    }
    fn get_on(&self, is_on: bool) -> bool {
        match self.target() {
            Some(target) => target.get_on(is_on),
            None => is_on,
        }
    }
    fn get_light(&self, light: D3DLight) -> D3DLight {
        match self.target() {
            Some(target) => target.get_light(light),
            None => light,
        }
    }
    fn get_direction(&self, direction: Vector) -> Vector {
        match self.target() {
            Some(target) => target.get_direction(direction),
            None => direction,
        }
    }
    fn start_sound(&self, _sound: &Rc<ThornSoundEvent>, _time: u32) -> bool {
        self.base.r#type == ThornEntityType::Sound
    }
    fn set_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) {
        if let Some(target) = self.target() {
            target.set_properties(properties, property_mask);
        }
    }
    fn get_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        match self.target() {
            Some(target) => target.get_properties(properties, property_mask),
            None => properties,
        }
    }
}
