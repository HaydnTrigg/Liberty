use std::any::Any;

pub trait ICopyFrom<T: 'static>: Any {
    fn copy_from(&self, other: &T);
}
