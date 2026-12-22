use crate::common::GameObject;
use liberty_engine::scene::ComponentSlot;
use liberty_engine::scene::EngineInstance;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static GAME_OBJECT_SLOT_SLOT: RefCell<ComponentSlot<Rc<dyn GameObject>>> = RefCell::new(GameObjectSlot::initial_slot());
}

pub struct GameObjectSlot;

impl GameObjectSlot {
    fn initial_slot() -> ComponentSlot<Rc<dyn GameObject>> {
        ComponentSlot::new()
    }
    fn with_slot<R>(f: impl FnOnce(&RefCell<ComponentSlot<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_SLOT_SLOT.with(f)
    }
}

pub trait GameObjectSlotTrait {
    fn owner(&self) -> Option<Rc<dyn GameObject>>;
    fn set_owner(&self, value: Option<Rc<dyn GameObject>>);
}

impl GameObjectSlotTrait for Rc<EngineInstance> {
    fn owner(&self) -> Option<Rc<dyn GameObject>> {
        GameObjectSlot::with_slot(|slot| self.try_get(&slot.borrow()))
    }
    fn set_owner(&self, value: Option<Rc<dyn GameObject>>) {
        GameObjectSlot::with_slot(|slot| match value {
            Some(value) => self.set(&slot.borrow(), value),
            None => self.clear(&slot.borrow()),
        })
    }
}
