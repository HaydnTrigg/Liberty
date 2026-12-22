use std::rc::Rc;

use crate::IMotionPath;

#[derive(Clone, Default)]
pub struct MotionPathProperties {
    pub path_type: Option<String>,
    pub path: Option<Rc<dyn IMotionPath>>,
}
