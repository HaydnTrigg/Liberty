use crate::bases::HardpointLight;
use crate::bases::LightBulb;
use crate::common::ArchetypeClientLight;
use crate::common::Required;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::Csys;
use liberty_game::common::HardpointSummary;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HardpointLights {
    pub this: Weak<Self>,
    pub lights: RefCell<Vec<Rc<HardpointLight>>>,
}

impl HardpointLights {
    pub const MAX_HARDPOINT_BULBS: i32 = 32;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lights: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn clear(&self) {
        self.lights.borrow_mut().clear();
    }
    pub fn add(&self, light: &Rc<ArchetypeClientLight>, hardpoint: i32) {
        self.lights
            .borrow_mut()
            .push(HardpointLight::new(light, hardpoint));
    }
    pub fn update(&self, hardpoints: Option<&Rc<HardpointSummary>>, elapsed: f32) {
        for light in self.lights.borrow().iter() {
            let hardpoints = Required::require(hardpoints);
            let instance =
                Csys::from_engine_instance(hardpoints.get_instance(light.hardpoint).as_ref());
            let hardpoint_info = hardpoints.get_info(light.hardpoint);
            let local = Csys::new();
            local.position.set(hardpoint_info.point);
            local.orientation.set(hardpoint_info.orientation);
            light
                .light
                .set_frame(&instance.transform_from_frame_frame(&local));
            light.light.update(elapsed);
        }
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        let bulbs: Vec<Rc<LightBulb>> = self
            .lights
            .borrow()
            .iter()
            .take(Self::MAX_HARDPOINT_BULBS as usize)
            .map(|light| light.light.clone())
            .collect();
        LightBulb::draw_all(&bulbs, camera);
    }
}
