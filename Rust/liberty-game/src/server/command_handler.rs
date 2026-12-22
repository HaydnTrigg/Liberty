use crate::server::ChatMessage;
use std::rc::Rc;

pub type CommandHandler = Rc<dyn Fn(&Rc<ChatMessage>, &[String])>;
