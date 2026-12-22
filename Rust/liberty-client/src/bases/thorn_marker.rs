use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornMarker {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub frame: Rc<Csys>,
}

impl ThornMarker {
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
            frame,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ThornComponent for ThornMarker {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornMarker {
    fn set_position(&self, position: Vector) {
        self.frame
            .position
            .set(self.base.scene_frame.transform_from_frame(position));
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.frame.orientation.set(
            self.base
                .scene_frame
                .transform_from_frame_orientation(orientation),
        );
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.base
            .scene_frame
            .transform_to_frame(self.frame.position.get())
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.base
            .scene_frame
            .transform_to_frame_orientation(self.frame.orientation.get())
    }
}
