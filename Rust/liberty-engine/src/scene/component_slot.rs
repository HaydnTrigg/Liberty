use std::any::Any;
use std::marker::PhantomData;
use std::sync::OnceLock;
use std::sync::atomic::{AtomicI32, Ordering};

static COUNT: AtomicI32 = AtomicI32::new(0);

pub(crate) type SlotValues = Vec<Option<Box<dyn Any>>>;

pub struct ComponentSlot<T> {
    index: OnceLock<i32>,
    marker: PhantomData<fn() -> T>,
}

impl<T> Default for ComponentSlot<T> {
    fn default() -> Self {
        Self::new()
    }
}

impl<T> ComponentSlot<T> {
    pub const fn new() -> ComponentSlot<T> {
        ComponentSlot {
            index: OnceLock::new(),
            marker: PhantomData,
        }
    }

    fn index(&self) -> usize {
        *self
            .index
            .get_or_init(|| COUNT.fetch_add(1, Ordering::SeqCst)) as usize
    }

    pub(crate) fn clear(&self, values: &mut SlotValues) {
        let index = self.index();
        if index < values.len() {
            values[index] = None;
        }
    }
}

impl<T: Clone + 'static> ComponentSlot<T> {
    pub(crate) fn try_get(&self, values: &SlotValues) -> Option<T> {
        let index = self.index();
        if index < values.len() {
            return values[index]
                .as_ref()
                .and_then(|value| value.downcast_ref::<T>())
                .cloned();
        }
        None
    }

    pub(crate) fn set(&self, values: &mut SlotValues, value: T) {
        let index = self.index();
        if index >= values.len() {
            values.resize_with(index + 1, || None);
        }
        values[index] = Some(Box::new(value));
    }
}
