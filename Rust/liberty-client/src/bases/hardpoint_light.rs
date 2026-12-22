use crate::bases::LightBulb;
use crate::common::ArchetypeClientLight;
use liberty_game::common::Csys;
use std::rc::Rc;
use std::rc::Weak;

pub struct HardpointLight {
    pub this: Weak<Self>,
    pub light: Rc<LightBulb>,
    pub hardpoint: i32,
}

impl HardpointLight {
    pub fn new(archetype: &Rc<ArchetypeClientLight>, hardpoint: i32) -> Rc<Self> {
        let light = LightBulb::new(archetype);
        let frame = Csys::new();
        frame.set_identity();
        light.set_frame(&frame);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            light,
            hardpoint,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
