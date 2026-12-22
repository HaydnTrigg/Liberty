use crate::bases::SceneLight;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_game::common::OrientationMatrices;
use liberty_thorn::D3DLight;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornLightEntity;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static THORN_LIGHT_SCENE_LIGHTS: Rc<ThornLightSceneLightTable> = ThornLightSceneLightTable::new();
}

pub struct ThornLight {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    light: RefCell<Option<Rc<SceneLight>>>,
    pub table_index: Cell<i32>,
    pub orientation: Cell<Matrix3>,
    pub direction: Cell<Vector>,
}

impl ThornLight {
    pub const MAX_SCENE_LIGHTS: i32 = 64;
    pub fn scene_lights() -> Rc<ThornLightSceneLightTable> {
        THORN_LIGHT_SCENE_LIGHTS.with(Clone::clone)
    }
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        let base = ThornComponentBase::new(csys, script.clone(), entity);
        let properties = entity
            .downcast_ref::<ThornLightEntity>()
            .expect("Specified cast is not valid.")
            .properties
            .get();
        let frame = Csys::new();
        let entity_base = entity.base();
        frame.initialize(entity_base.position.get(), entity_base.orientation.get());

        let light = SceneLight::create(
            &frame,
            properties.d3d_light,
            properties.direction,
            entity_base.light_group.get(),
        );
        let table_index = ThornLight::scene_lights().add(Some(&light), properties.is_on);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            light: RefCell::new(Some(light)),
            table_index: Cell::new(table_index),
            orientation: Cell::new(frame.orientation.get()),
            direction: Cell::new(properties.direction),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn orient_light(&self) {
        let light_orientation =
            OrientationMatrices::look_y_up(self.orientation.get() * self.direction.get());
        let light = self.light().light.borrow().clone();
        if let Some(light) = light {
            light.set_orientation(light_orientation);
        }
    }
    pub fn light(&self) -> Rc<SceneLight> {
        self.light
            .borrow()
            .clone()
            .expect("The script light was stopped.")
    }
    pub fn get_scene_light(index: i32) -> Option<Rc<SceneLight>> {
        let table = ThornLight::scene_lights();
        if table.lit.borrow()[index as usize] {
            return table.lights.borrow()[index as usize].clone();
        }
        None
    }
}

impl ThornComponent for ThornLight {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        let table_index = self.table_index.get();
        if table_index != -1 {
            let table = ThornLight::scene_lights();
            table.lights.borrow_mut()[table_index as usize] = None;
            table.lit.borrow_mut()[table_index as usize] = false;
            self.table_index.set(-1);
        }
        let mut light = self.light.borrow_mut().take();
        SceneLight::destroy(&mut light);
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornLight {
    fn set_position(&self, position: Vector) {
        let light = self.light().light.borrow().clone();
        if let Some(light) = light {
            light.set_position(position);
        }
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.orientation.set(orientation);
        self.orient_light();
    }
    fn get_position(&self, position: Vector) -> Vector {
        let light = self.light().light.borrow().clone();
        match light {
            Some(light) => light.engine_light_base().transform.get().translation,
            None => position,
        }
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.orientation.get()
    }
    fn set_on(&self, is_on: bool) {
        let table_index = self.table_index.get();
        if table_index != -1 {
            ThornLight::scene_lights().lit.borrow_mut()[table_index as usize] = is_on;
        }
    }
    fn set_light(&self, light: D3DLight) {
        let engine_light = self.light().light.borrow().clone();
        if let Some(engine_light) = engine_light {
            engine_light.set_light(light);
        }
    }
    fn set_direction(&self, direction: Vector) {
        self.direction.set(direction);
        self.orient_light();
    }
    fn get_on(&self, _is_on: bool) -> bool {
        let table_index = self.table_index.get();
        if table_index != -1 {
            return ThornLight::scene_lights().lit.borrow()[table_index as usize];
        }
        false
    }
    fn get_light(&self, light: D3DLight) -> D3DLight {
        let engine_light = self.light().light.borrow().clone();
        match engine_light {
            Some(engine_light) => engine_light.engine_light_base().light.get(),
            None => light,
        }
    }
    fn get_direction(&self, _direction: Vector) -> Vector {
        self.direction.get()
    }
}

#[derive(Default)]
pub struct ThornLightSceneLightTable {
    pub this: Weak<Self>,
    pub lights: RefCell<Vec<Option<Rc<SceneLight>>>>,
    pub lit: RefCell<Vec<bool>>,
}

impl ThornLightSceneLightTable {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lights: RefCell::new(vec![None; ThornLight::MAX_SCENE_LIGHTS as usize]),
            lit: RefCell::new(vec![false; ThornLight::MAX_SCENE_LIGHTS as usize]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, scene_light: Option<&Rc<SceneLight>>, lit: bool) -> i32 {
        for entry_index in 0..ThornLight::MAX_SCENE_LIGHTS as usize {
            if self.lights.borrow()[entry_index].is_none() {
                self.lights.borrow_mut()[entry_index] = scene_light.cloned();
                self.lit.borrow_mut()[entry_index] = lit;
                return entry_index as i32;
            }
        }
        -1
    }
}
