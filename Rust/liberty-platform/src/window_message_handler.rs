use crate::WindowMessage;

pub type WindowMessageHandler = Box<dyn FnMut(WindowMessage, usize, isize, &mut isize) -> bool>;
