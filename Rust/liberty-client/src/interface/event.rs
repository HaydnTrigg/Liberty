use crate::interface::KeyMap;
use crate::interface::UserCommand;
use std::any::Any;
use std::rc::Rc;

pub struct Event;

pub fn same_handler(a: &Rc<dyn EventIHandler>, b: &Rc<dyn EventIHandler>) -> bool {
    std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b))
}

pub trait EventIHandler: Any {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler>;
    fn handle(&self, event: UserCommand) -> bool;
    fn add(&self, event: UserCommand) {
        KeyMap::registry()
            .handlers
            .borrow_mut()
            .entry(event)
            .or_default()
            .push(self.event_handler_rc());
    }
    fn remove(&self, event: UserCommand) {
        let registry = KeyMap::registry();
        let mut handlers = registry.handlers.borrow_mut();
        if let Some(registered) = handlers.get_mut(&event) {
            let count = registered.len();
            let this = self.event_handler_rc();
            registered.retain(|handler| !same_handler(handler, &this));
            if registered.len() != count && registered.is_empty() {
                handlers.shift_remove(&event);
            }
        }
    }
    fn remove_all(&self) {
        let this = self.event_handler_rc();
        KeyMap::registry()
            .handlers
            .borrow_mut()
            .retain(|_, registered| {
                let count = registered.len();
                registered.retain(|handler| !same_handler(handler, &this));
                registered.len() == count || !registered.is_empty()
            });
    }
    fn remove_cancel(&self) {
        let this = self.event_handler_rc();
        KeyMap::registry()
            .cancel_stack
            .borrow_mut()
            .retain(|handler| !same_handler(handler, &this));
    }
    fn add_cancel(&self) {
        self.remove_cancel();
        KeyMap::registry()
            .cancel_stack
            .borrow_mut()
            .push(self.event_handler_rc());
    }
}

impl dyn EventIHandler {
    pub fn destruct(this_value: &Rc<dyn EventIHandler>) {
        KeyMap::remove_handler(this_value);
        this_value.remove_all();
        this_value.remove_cancel();
    }
}
