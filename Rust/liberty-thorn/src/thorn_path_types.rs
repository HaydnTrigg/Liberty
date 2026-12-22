use std::rc::Rc;

use crate::{OrientationSplinePath, SplinePath, SplinePathBase};

type PathFactory = fn() -> Rc<dyn SplinePath>;

pub struct ThornPathTypes;

impl ThornPathTypes {
    pub const SPLINE_PATH_NAME: &'static str = "CV_CRSplinePath";

    pub const TYPES: [(&'static str, PathFactory); 2] = [
        ("CV_CROrientationSplinePath", || {
            Rc::new(OrientationSplinePath::new())
        }),
        (ThornPathTypes::SPLINE_PATH_NAME, || {
            Rc::new(SplinePathBase::new())
        }),
    ];

    pub fn create(name: Option<&str>) -> Option<Rc<dyn SplinePath>> {
        let name = name?;
        ThornPathTypes::TYPES
            .iter()
            .find(|(type_name, _)| *type_name == name)
            .map(|(_, make)| make())
    }
}
