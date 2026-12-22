use crate::ServerInfo;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ServerFilterBaseBase;

impl ServerFilterBaseBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ServerFilterBase: Any {
    fn server_filter_base_base(&self) -> &ServerFilterBaseBase;
    fn server_filter_base_rc(&self) -> Rc<dyn ServerFilterBase>;
    fn matches(&self, server: &Rc<ServerInfo>) -> bool;
}
