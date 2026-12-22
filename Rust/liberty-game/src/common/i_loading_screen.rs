use std::any::Any;

pub trait ILoadingScreen: Any {
    fn refresh(&self);
}
