use crate::common::BaseWatcher;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static WATCHABLE_STATE_GONE_COUNT: Cell<i32> = Cell::new(Default::default());
}

#[derive(Default)]
pub struct WatchableState {
    pub this: Weak<Self>,
    watchers: RefCell<Option<Vec<Weak<dyn BaseWatcher>>>>,
}

impl WatchableState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            watchers: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn gone_count() -> i32 {
        WATCHABLE_STATE_GONE_COUNT.with(Cell::get)
    }
    pub fn set_gone_count(value: i32) {
        WATCHABLE_STATE_GONE_COUNT.with(|cell| cell.set(value));
    }
    pub fn watcher_count(&self) -> i32 {
        self.watchers
            .borrow()
            .as_ref()
            .map_or(-1, |watchers| watchers.len() as i32)
    }
    pub fn add(&self, watcher: &Rc<dyn BaseWatcher>) {
        let mut watchers = self.watchers.borrow_mut();
        let watchers = watchers.get_or_insert_with(Vec::new);
        watcher
            .base_watcher_base()
            .watch_index
            .set(watchers.len() as i32);
        watchers.push(Rc::downgrade(watcher));
    }
    pub fn remove(&self, watcher: &Rc<dyn BaseWatcher>) {
        let mut watchers = self.watchers.borrow_mut();
        let Some(watchers) = watchers.as_mut() else {
            return;
        };
        let index = watcher.base_watcher_base().watch_index.get();
        let last = watchers[watchers.len() - 1].clone();
        watchers[index as usize] = last.clone();
        if let Some(last) = last.upgrade() {
            last.base_watcher_base().watch_index.set(index);
        }
        watchers.pop();
    }
    pub fn raise_gone(&self) {
        let watchers = self.watchers.borrow_mut().take();
        if let Some(watchers) = watchers {
            Self::set_gone_count(Self::gone_count().wrapping_add(1));
            for watcher in watchers.iter() {
                if let Some(watcher) = watcher.upgrade() {
                    watcher.gone();
                }
            }
        }
    }
}
