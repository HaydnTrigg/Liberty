use crate::common::GameObject;
use crate::common::PhysicsSystemIController;
use crate::common::SwitchableControllerState;
use std::any::Any;
use std::rc::Rc;

pub trait ISwitchableController: PhysicsSystemIController + Any {
    fn switchable_controller_state(&self) -> Rc<SwitchableControllerState>;
    fn enabled(&self) -> bool {
        self.switchable_controller_state().enabled.get()
    }
    fn is_controller_enabled(&self) -> bool {
        self.enabled()
    }
    fn control_object(self: &Rc<Self>, object: &Rc<dyn GameObject>)
    where
        Self: Sized,
    {
        let this_value: Rc<dyn ISwitchableController> = self.clone();
        <dyn ISwitchableController>::control_object_self(&this_value, object);
    }
    fn disable_controller(&self) {
        disable_controller_of(self);
    }
}

fn disable_controller_of<This: ISwitchableController + ?Sized>(this: &This) {
    if this.enabled() {
        this.switchable_controller_state().enabled.set(false);
        if let Some(handle) = this.handle() {
            handle.unregister();
        }
    }
}

impl dyn ISwitchableController {
    pub fn is_controller_enabled_self(this_value: &Rc<dyn ISwitchableController>) -> bool {
        this_value.enabled()
    }
    pub fn destruct(this_value: &Rc<dyn ISwitchableController>) {
        if Self::is_controller_enabled_self(this_value) {
            Self::disable_controller_self(this_value);
        }
    }
    pub fn control_object_self(
        this_value: &Rc<dyn ISwitchableController>,
        object: &Rc<dyn GameObject>,
    ) {
        if !this_value.enabled() {
            this_value.switchable_controller_state().enabled.set(true);
            let controller: Rc<dyn PhysicsSystemIController> = this_value.clone();
            <dyn PhysicsSystemIController>::register(&controller, object);
            this_value.wakeup();
        }
    }
    pub fn disable_controller_self(this_value: &Rc<dyn ISwitchableController>) {
        disable_controller_of(this_value.as_ref());
    }
}
