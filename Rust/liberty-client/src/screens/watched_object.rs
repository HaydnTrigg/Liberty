use crate::flight::ClientObjectCast;
use crate::flight::ClientSimple;
use crate::screens::same_object;
use liberty_game::common::BaseWatcher;
use liberty_game::common::SpaceObject;
use liberty_game::common::Watcher;
use std::rc::Rc;
use std::rc::Weak;

pub struct WatchedObject {
    pub this: Weak<Self>,
    pub base: Rc<Watcher<Rc<dyn SpaceObject>>>,
}

impl WatchedObject {
    pub fn new(object: Option<&Rc<dyn ClientSimple>>) -> Rc<Self> {
        let object = object.map(|object| object.clone() as Rc<dyn SpaceObject>);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Watcher::new(object.as_ref()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(&self) -> Option<Rc<dyn ClientSimple>> {
        self.base.get().map(|object| object.require_client_simple())
    }
    pub fn set(&self, object: Option<&Rc<dyn ClientSimple>>) {
        self.base.set_t(
            object
                .map(|object| object.clone() as Rc<dyn SpaceObject>)
                .as_ref(),
        );
    }
    pub fn delete(&self) {
        self.base.delete();
    }
    pub fn equal(&self, other: &Rc<WatchedObject>) -> bool {
        same_object(self.base.get().as_ref(), other.base.get().as_ref())
    }
}
