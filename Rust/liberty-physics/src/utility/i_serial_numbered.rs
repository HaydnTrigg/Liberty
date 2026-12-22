use std::rc::Rc;

pub trait ISerialNumbered {
    fn serial_number(&self) -> i32;
}

impl<T: ?Sized + ISerialNumbered> ISerialNumbered for Rc<T> {
    fn serial_number(&self) -> i32 {
        (**self).serial_number()
    }
}
