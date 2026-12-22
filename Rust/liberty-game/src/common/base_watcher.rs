use crate::common::IWatchable;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct BaseWatcherBase {
    pub watched: RefCell<Option<Rc<dyn IWatchable>>>,
    pub watch_index: Cell<i32>,
}

impl BaseWatcherBase {
    pub fn new() -> Self {
        Self {
            watched: RefCell::new(Default::default()),
            watch_index: Cell::new(Default::default()),
        }
    }
}

pub trait BaseWatcher: Any {
    fn base_watcher_base(&self) -> &BaseWatcherBase;
    fn base_watcher_rc(&self) -> Rc<dyn BaseWatcher>;
    fn destruct(&self) {
        base_watcher_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn watched(&self) -> Option<Rc<dyn IWatchable>> {
        self.base_watcher_base().watched.borrow().clone()
    }
    fn set_watched(&self, value: Option<Rc<dyn IWatchable>>) {
        *self.base_watcher_base().watched.borrow_mut() = value;
    }
    fn set(&self, watchable: Option<Rc<dyn IWatchable>>) {
        base_watcher_set(self, watchable)
    }
    fn clear(&self) {
        self.set(None);
    }
    fn gone(&self) {
        base_watcher_gone(self)
    }
}

pub fn base_watcher_destruct<This: BaseWatcher + ?Sized>(this: &This) {
    this.set(None);
}

pub fn base_watcher_set<This: BaseWatcher + ?Sized>(
    this: &This,
    watchable: Option<Rc<dyn IWatchable>>,
) {
    let watched = this.watched();
    let same = match (watchable.as_ref(), watched.as_ref()) {
        (Some(watchable), Some(watched)) => Rc::ptr_eq(watchable, watched),
        (None, None) => true,
        _ => false,
    };
    if same {
        return;
    }
    if let Some(watched) = watched {
        watched.watchable_state().remove(&this.base_watcher_rc());
    }
    this.set_watched(watchable.clone());
    if let Some(watchable) = watchable {
        watchable.watchable_state().add(&this.base_watcher_rc());
    }
}

pub fn base_watcher_gone<This: BaseWatcher + ?Sized>(this: &This) {
    this.set_watched(None);
}
