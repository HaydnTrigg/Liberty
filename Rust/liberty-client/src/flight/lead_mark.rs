use glam::Vec3;
use liberty_game::common::BaseWatcher;
use liberty_game::common::SpaceObject;
use liberty_game::common::Watcher;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LeadMark {
    pub this: Weak<Self>,
    pub object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub lead: Vec3,
    pub screen_position: Cell<Vec3>,
}

impl LeadMark {
    pub fn new(object: Option<&Rc<dyn SpaceObject>>, lead: Vec3, screen: Vec3) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Watcher::new(object),
            lead,
            screen_position: Cell::new(screen),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_object(&self) -> Rc<dyn SpaceObject> {
        self.object.get().expect("The lead mark's object is gone.")
    }
    pub fn delete(&self) {
        self.object.delete();
    }
}
