use std::cell::RefCell;
use std::rc::Rc;

use crate::scene::SceneEngine;

thread_local! {
    static ENGINE: RefCell<Option<Rc<SceneEngine>>> = const { RefCell::new(None) };
}

pub struct EngineHost;

impl EngineHost {
    pub fn engine() -> Rc<SceneEngine> {
        ENGINE
            .with_borrow(|engine| engine.clone())
            .unwrap_or_else(|| panic!("The engine has not been made."))
    }

    pub fn set_engine(engine: Rc<SceneEngine>) {
        ENGINE.with_borrow_mut(|slot| *slot = Some(engine));
    }
}
