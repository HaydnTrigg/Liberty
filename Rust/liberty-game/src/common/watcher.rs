use crate::common::BaseWatcher;
use crate::common::BaseWatcherBase;
use crate::common::IWatchable;
use crate::common::LinkedSpaceObject;
use crate::common::SimpleObject;
use crate::common::SpaceObject;
use crate::common::base_watcher_gone;
use crate::common::base_watcher_set;
use crate::server::space::ServerObject;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

pub trait WatchedObject: Clone + 'static {
    fn to_watchable(&self) -> Rc<dyn IWatchable>;
}

impl<X: IWatchable> WatchedObject for Rc<X> {
    fn to_watchable(&self) -> Rc<dyn IWatchable> {
        self.clone()
    }
}

impl WatchedObject for Rc<dyn SpaceObject> {
    fn to_watchable(&self) -> Rc<dyn IWatchable> {
        self.clone()
    }
}

impl WatchedObject for Rc<dyn LinkedSpaceObject> {
    fn to_watchable(&self) -> Rc<dyn IWatchable> {
        self.clone()
    }
}

impl WatchedObject for Rc<dyn SimpleObject> {
    fn to_watchable(&self) -> Rc<dyn IWatchable> {
        self.clone()
    }
}

impl WatchedObject for Rc<dyn ServerObject> {
    fn to_watchable(&self) -> Rc<dyn IWatchable> {
        self.clone()
    }
}

#[derive(Default)]
pub struct Watcher<T> {
    pub this: Weak<Self>,
    pub base: BaseWatcherBase,
    pub phantom_t: PhantomData<T>,
    object: RefCell<Option<T>>,
}

impl<T: WatchedObject> Watcher<T> {
    pub fn new(object: Option<&T>) -> Rc<Self> {
        let watcher = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseWatcherBase::new(),
            phantom_t: PhantomData,
            object: RefCell::new(None),
        });
        watcher.set_t(object);
        watcher
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, object: Option<&T>) {
        self.set_t(object);
    }
    pub fn set_t(&self, object: Option<&T>) {
        *self.object.borrow_mut() = object.cloned();
        self.set(object.map(|object| object.to_watchable()));
    }
    pub fn get(&self) -> Option<T> {
        if self.watched().is_some() {
            self.object.borrow().clone()
        } else {
            None
        }
    }
}

impl<T: WatchedObject> BaseWatcher for Watcher<T> {
    fn base_watcher_base(&self) -> &BaseWatcherBase {
        &self.base
    }
    fn base_watcher_rc(&self) -> Rc<dyn BaseWatcher> {
        self.rc()
    }
    fn set(&self, watchable: Option<Rc<dyn IWatchable>>) {
        base_watcher_set(self, watchable.clone());
        let matches = {
            let object = self.object.borrow();
            match (object.as_ref(), watchable.as_ref()) {
                (Some(object), Some(watchable)) => {
                    std::ptr::addr_eq(Rc::as_ptr(&object.to_watchable()), Rc::as_ptr(watchable))
                }
                _ => false,
            }
        };
        if !matches {
            *self.object.borrow_mut() = None;
        }
    }
    fn gone(&self) {
        base_watcher_gone(self);
        *self.object.borrow_mut() = None;
    }
}
