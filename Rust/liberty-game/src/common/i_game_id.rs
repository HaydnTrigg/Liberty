use std::any::Any;

pub trait IGameId<TSelf: IGameId<TSelf> + 'static>: Any {
    fn value(&self) -> u32;
    fn create(value: u32) -> TSelf
    where
        Self: Sized;
}
