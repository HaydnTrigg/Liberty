use crate::content::mission_scripts::MissionNag;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::SystemEnterMessage;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::ops::Bound;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionNagList {
    pub this: Weak<Self>,
    pub objects: RefCell<BTreeMap<u32, Rc<dyn MissionNag>>>,
    pub quiet: Cell<bool>,
}

impl MissionNagList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objects: RefCell::new(Default::default()),
            quiet: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete_objects(&self) {
        let objects: Vec<Rc<dyn MissionNag>> = self.objects.borrow().values().cloned().collect();
        for object in &objects {
            object.delete();
        }
        self.objects.borrow_mut().clear();
    }
    pub fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        if let Some(enter) = message_as::<SystemEnterMessage>(message) {
            let objects: Vec<Rc<dyn MissionNag>> =
                self.objects.borrow().values().cloned().collect();
            for object in &objects {
                if object.mission_nag_base().client.get() == enter.client.get() {
                    object.mission_nag_base().system.set(enter.system.get());
                }
            }
        }
        if self.quiet.get() {
            return;
        }
        let mut current: Option<u32> = None;
        loop {
            let next = {
                let objects = self.objects.borrow();
                match current {
                    None => objects.keys().next().copied(),
                    Some(current) => objects
                        .range((Bound::Excluded(current), Bound::Unbounded))
                        .next()
                        .map(|(id, _)| *id),
                }
            };
            let Some(next) = next else {
                break;
            };
            current = Some(next);
            let nag = self.objects.borrow()[&next].clone();
            if nag.wants(message) {
                nag.handle_event(message);
                if nag.mission_nag_base().done.get() {
                    nag.delete();
                    self.objects.borrow_mut().remove(&next);
                }
            }
        }
    }
    pub fn add(&self, id: u32, mission_object: &Rc<dyn MissionNag>) {
        let key = id;
        let existing = self.objects.borrow().get(&key).cloned();
        if let Some(existing) = existing {
            existing.delete();
            self.objects.borrow_mut().remove(&key);
        }
        if self.objects.borrow().contains_key(&id) {
            mission_object.delete();
        } else {
            self.objects.borrow_mut().insert(id, mission_object.clone());
        }
    }
}
