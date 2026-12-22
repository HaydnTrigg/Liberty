use crate::ServerInfo;
use std::rc::Rc;

pub type ServerCompare = Rc<dyn Fn(&Rc<ServerInfo>, &Rc<ServerInfo>) -> bool>;
