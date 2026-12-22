use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Vector};
use liberty_engine::scene::EngineInstanceRef;

use super::AimAxis;

#[derive(Clone)]
pub struct AimDescription {
    pub root: Option<EngineInstanceRef>,

    pub end_effector: Option<EngineInstanceRef>,

    pub aims_at_point: bool,

    pub axis: Option<AimAxis>,

    pub places_end_effector: bool,

    pub orients_end_effector: bool,

    pub ignores_limits: bool,

    pub overlay: bool,

    pub target: Rc<dyn Fn() -> Vector>,

    pub orientation: Rc<dyn Fn() -> Matrix3>,

    pub damping_factor: f32,
}

impl AimDescription {
    pub fn new(
        target: Rc<dyn Fn() -> Vector>,
        orientation: Rc<dyn Fn() -> Matrix3>,
    ) -> AimDescription {
        AimDescription {
            root: None,
            end_effector: None,
            aims_at_point: false,
            axis: None,
            places_end_effector: false,
            orients_end_effector: false,
            ignores_limits: false,
            overlay: false,
            target,
            orientation,
            damping_factor: 1.0,
        }
    }
}
