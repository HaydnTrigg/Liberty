use std::rc::Rc;

use crate::{CatmullRomCurve, FreeFormCurve, ParameterCurve};

type CurveFactory = fn() -> Rc<dyn ParameterCurve>;

pub struct ThornCurveTypes;

impl ThornCurveTypes {
    pub const TYPES: [(&'static str, CurveFactory); 2] = [
        ("FreeFormPCurve", || Rc::new(FreeFormCurve::new())),
        ("CatmullRomPCurve", || Rc::new(CatmullRomCurve::new())),
    ];

    pub fn create(name: Option<&str>) -> Option<Rc<dyn ParameterCurve>> {
        let name = name?;
        ThornCurveTypes::TYPES
            .iter()
            .find(|(type_name, _)| *type_name == name)
            .map(|(_, make)| make())
    }
}
